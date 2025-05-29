using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Store;
public class TestMMapDirectory : BaseDirectoryTestCase
{
    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        MMapDirectory m = new MMapDirectory(path);
        m.SetPreload(((file, context) => Random().NextBoolean()));
        return m;
    }

    public virtual void TestAceWithThreads()
    {
        int nInts = 8 * 1024 * 1024;
        using (Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testAceWithThreads")))
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                Random random = Random();
                for (int i = 0; i < nInts; i++)
                {
                    @out.WriteInt(random.NextInt());
                }
            }

            int iters = RANDOM_MULTIPLIER * (TEST_NIGHTLY ? 50 : 10);
            for (int iter = 0; iter < iters; iter++)
            {
                IndexInput @in = dir.OpenInput("test", IOContext.DEFAULT);
                IndexInput clone = @in.Clone();
                byte[] accum = new byte[nInts * sizeof(int)];
                CountDownLatch shotgun = new CountDownLatch(1);
                ThreadWrapper t1 = new ThreadWrapper((() =>
                {
                    try
                    {
                        shotgun.Await();
                        for (int i = 0; i < 10; i++)
                        {
                            clone.Seek(0);
                            clone.ReadBytes(accum, 0, accum.length);
                        }
                    }
                    catch (ObjectDisposedException ok)
                    {
                    }
                    catch (InterruptedException e)
                    {
                        throw new Exception(e);
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new Exception(e);
                    }
                }));
                t1.Start();
                shotgun.CountDown();
                // this triggers "bad behaviour": closing input while other threads are running
                @in.Dispose();
                t1.Join();
            }
        }
    }

    public virtual void TestNullParamsIndexInput()
    {
        using (Org.Apache.Lucene.Store.Directory mmapDir = GetDirectory(CreateTempDir("testNullParamsIndexInput")))
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = mmapDir.CreateOutput("bytes", NewIOContext(Random())))
            {
                @out.AlignFilePointer(16);
            }

            using (IndexInput @in = mmapDir.OpenInput("bytes", IOContext.DEFAULT))
            {
                AssertThrows(typeof(NullReferenceException), (() => @in.ReadBytes(null, 0, 1)));
                AssertThrows(typeof(NullReferenceException), (() => @in.ReadFloats(null, 0, 1)));
                AssertThrows(typeof(NullReferenceException), (() => @in.ReadLongs(null, 0, 1)));
            }
        }
    }

    public virtual void TestMadviseAvail()
    {
        AssertEquals("madvise should be supported on Linux and Macos", Constants.LINUX || Constants.MAC_OS_X, MMapDirectory.SupportsMadvise());
    }

    // Opens the input with ReadAdvice.NORMAL to ensure basic code path coverage.
    public virtual void TestWithNormal()
    {
        int size = 8 * 1024;
        byte[] bytes = new byte[size];
        Random().NextBytes(bytes);
        using (Org.Apache.Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("testWithRandom")))
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                @out.WriteBytes(bytes, 0, bytes.Length);
            }

            using (IndexInput @in = dir.OpenInput("test", IOContext.DEFAULT.WithReadAdvice(ReadAdvice.NORMAL)))
            {
                byte[] readBytes = new byte[size];
                @in.ReadBytes(readBytes, 0, readBytes.Length);
                AssertArrayEquals(bytes, readBytes);
            }
        }
    }

    // Opens the input with ReadAdvice.READONCE to ensure slice and clone are appropriately confined
    public virtual void TestConfined()
    {
        int size = 16;
        byte[] bytes = new byte[size];
        Random().NextBytes(bytes);
        using (Org.Apache.Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("testConfined")))
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                @out.WriteBytes(bytes, 0, bytes.Length);
            }

            using (var @in = dir.OpenInput("test", IOContext.READONCE))
            using (var executor = Executors.NewFixedThreadPool(1, new NamedThreadFactory("testConfined")))
            {
                // ensure accessible
                AssertEquals(16L, @in.Slice("test", 0, @in.Length()).Length());
                AssertEquals(15L, @in.Slice("test", 1, @in.Length() - 1).Length());
                // ensure not accessible
                Callable<object> task1 = (() => @in.Slice("test", 0, @in.Length()));
                var x = ExpectThrows(ISE, (() => GetAndUnwrap(executor.Submit(task1))));
                AssertTrue(x.GetMessage().Contains("confined"));
                int offset = Random().NextInt((int)(@in.Length()));
                int length = (int)(@in.Length()) - offset;
                Callable<object> task2 = (() => @in.Slice("test", offset, length));
                x = ExpectThrows(ISE, (() => GetAndUnwrap(executor.Submit(task2))));
                AssertTrue(x.GetMessage().Contains("confined"));
                // slice.slice
                var slice = @in.Slice("test", 0, @in.Length());
                Callable<object> task3 = (() => slice.Slice("test", 0, @in.Length()));
                x = ExpectThrows(ISE, (() => GetAndUnwrap(executor.Submit(task3))));
                AssertTrue(x.GetMessage().Contains("confined"));
                // slice.clone
                x = ExpectThrows(ISE, (() => GetAndUnwrap(executor.Submit(slice.Clone()))));
                AssertTrue(x.GetMessage().Contains("confined"));
            }
        }
    }

    internal static readonly Type ISE = typeof(InvalidOperationException);
    internal static object GetAndUnwrap(Future<object> future)
    {
        try
        {
            return future.Get();
        }
        catch (ExecutionException ee)
        {
            throw ee.GetCause();
        }
    }

    public virtual void TestArenas()
    {
        Func<string> randomGenerationOrNone = (() => Random().NextBoolean() ? "_" + Random().NextInt(5) : "");
        // First, create a number of segment specific file name lists to test with
        var exts = List.Of(".si", ".cfs", ".cfe", ".dvd", ".dvm", ".nvd", ".nvm", ".fdt", ".vec", ".vex", ".vemf");
        var names = IntStream.Range(0, 50).MapToObj(((i) => "_" + i + randomGenerationOrNone.Get())).FlatMap(((s) => exts.Stream().Map(((ext) => s + ext)))).Collect(ToList());
        // Second, create a number of non-segment file names
        IntStream.Range(0, 50).MapToObj(((i) => "foo" + i)).ForEach(names.Add());
        Collections.Shuffle(names, Random());
        int size = 6;
        byte[] bytes = new byte[size];
        Random().NextBytes(bytes);
        using (var dir = new MMapDirectory(CreateTempDir("testArenas")))
        {
            foreach (var name in names)
            {
                using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(name, IOContext.DEFAULT))
                {
                    @out.WriteBytes(bytes, 0, bytes.Length);
                }
            }

            int nThreads = 10;
            int perListSize = (names.Count() + nThreads) / nThreads;
            IList<IList<string>> nameLists = IntStream.Range(0, nThreads).MapToObj(((i) => names.SubList(perListSize * i, Math.Min(perListSize * i + perListSize, names.Count)))).ToList();
            var threadFactory = new NamedThreadFactory("testArenas");
            using (var executor = Executors.NewFixedThreadPool(nThreads, threadFactory))
            {
                var tasks = nameLists.Stream().Map(((l) => new IndicesOpenTask(l, dir))).ToList();
                var futures = tasks.Stream().Map(executor.Submit()).ToList();
                foreach (var future in futures)
                {
                    future.Get();
                }
            }

            if (!(dir.attachment is ConcurrentDictionary<object, object> map))
            {
                throw new InvalidOperationException("unexpected attachment: " + dir.attachment);
            }

            AssertEquals(0, map.Count);
        }
    }

    internal class IndicesOpenTask : Callable<DummyVoid>
    {
        internal readonly IList<string> names;
        internal readonly Org.Apache.Lucene.Store.Directory dir;
        internal IndicesOpenTask(IList<string> names, Org.Apache.Lucene.Store.Directory dir)
        {
            this.names = names;
            this.dir = dir;
        }

        public virtual DummyVoid Call()
        {
            IList<IndexInput> closeables = new List();
            foreach (var name in names)
            {
                closeables.Add(dir.OpenInput(name, IOContext.DEFAULT));
            }

            foreach (IndexInput closeable in closeables)
            {
                closeable.Dispose();
            }

            return null;
        }
    }

    // Opens more files in the same group than the ref counting limit.
    public virtual void TestArenasManySegmentFiles()
    {
        var names = IntStream.Range(0, 1024).MapToObj(((i) => "_001.ext" + i)).ToList();
        int size = 4;
        byte[] bytes = new byte[size];
        Random().NextBytes(bytes);
        using (var dir = new MMapDirectory(CreateTempDir("testArenasManySegmentFiles")))
        {
            foreach (var name in names)
            {
                using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(name, IOContext.DEFAULT))
                {
                    @out.WriteBytes(bytes, 0, bytes.Length);
                }
            }

            IList<IndexInput> closeables = new List();
            foreach (var name in names)
            {
                closeables.Add(dir.OpenInput(name, IOContext.DEFAULT));
            }

            foreach (IndexInput closeable in closeables)
            {
                closeable.Dispose();
            }

            if (!(dir.attachment is ConcurrentDictionary<object, object> map))
            {
                throw new InvalidOperationException("unexpected attachment: " + dir.attachment);
            }

            AssertEquals(0, map.Count);
        }
    }

    public virtual void TestGroupBySegmentFunc()
    {
        var func = MMapDirectory.GROUP_BY_SEGMENT;
        AssertEquals("0", func.Apply("_0.doc").OrElseThrow());
        AssertEquals("51", func.Apply("_51.si").OrElseThrow());
        AssertEquals("51-g", func.Apply("_51_1.si").OrElseThrow());
        AssertEquals("51-g", func.Apply("_51_1_gg_ff.si").OrElseThrow());
        AssertEquals("51-g", func.Apply("_51_2_gg_ff.si").OrElseThrow());
        AssertEquals("51-g", func.Apply("_51_3_gg_ff.si").OrElseThrow());
        AssertEquals("5987654321", func.Apply("_5987654321.si").OrElseThrow());
        AssertEquals("f", func.Apply("_f.si").OrElseThrow());
        AssertEquals("ff", func.Apply("_ff.si").OrElseThrow());
        AssertEquals("51a", func.Apply("_51a.si").OrElseThrow());
        AssertEquals("f51a", func.Apply("_f51a.si").OrElseThrow());
        AssertEquals("segment", func.Apply("_segment.si").OrElseThrow());
        // old style
        AssertEquals("5", func.Apply("_5_Lucene90FieldsIndex-doc_ids_0.tmp").OrElseThrow());
        AssertFalse(func.Apply("").IsPresent());
        AssertFalse(func.Apply("_").IsPresent());
        AssertFalse(func.Apply("_.si").IsPresent());
        AssertFalse(func.Apply("foo").IsPresent());
        AssertFalse(func.Apply("_foo").IsPresent());
        AssertFalse(func.Apply("__foo").IsPresent());
        AssertFalse(func.Apply("_segment").IsPresent());
        AssertFalse(func.Apply("segment.si").IsPresent());
    }

    public virtual void TestNoGroupingFunc()
    {
        var func = MMapDirectory.NO_GROUPING;
        AssertFalse(func.Apply("_0.doc").IsPresent());
        AssertFalse(func.Apply("_0.si").IsPresent());
        AssertFalse(func.Apply("_54.si").IsPresent());
        AssertFalse(func.Apply("_ff.si").IsPresent());
        AssertFalse(func.Apply("_.si").IsPresent());
        AssertFalse(func.Apply("foo").IsPresent());
        AssertFalse(func.Apply("_foo").IsPresent());
        AssertFalse(func.Apply("__foo").IsPresent());
        AssertFalse(func.Apply("_segment").IsPresent());
        AssertFalse(func.Apply("_segment.si").IsPresent());
        AssertFalse(func.Apply("segment.si").IsPresent());
        AssertFalse(func.Apply("_51a.si").IsPresent());
    }
}
