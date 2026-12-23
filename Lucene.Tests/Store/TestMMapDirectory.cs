using Lucene.Tests.Store;
using Lucene.Util;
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

namespace Lucene.Store;
public class TestMMapDirectory : BaseDirectoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        MMapDirectory m = new MMapDirectory(path);
        m.SetPreload(((_, _) => Random().NextBoolean()));
        return m;
    }

    public virtual void TestAceWithThreads()
    {
        int nInts = 8 * 1024 * 1024;
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testAceWithThreads")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                Random random = NonAssertingRandom(Random());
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
                            clone.ReadBytes(accum, 0, accum.Length);
                        }
                    }
                    catch (ObjectDisposedException _)
                    {
                    }
                    catch (System.Threading.ThreadInterruptedException e)
                    {
                        throw new Exception(nameof(System.Threading.ThreadInterruptedException), e);
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new Exception(nameof(IOException), e);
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
        using (Lucene.Store.Directory mmapDir = GetDirectory(CreateTempDir("testNullParamsIndexInput")))
        {
            using (Lucene.Store.IndexOutput @out = mmapDir.CreateOutput("bytes", NewIOContext(Random())))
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
        AssertEquals("madvise should be supported on Linux and Macos (64 bit)", Constants.JRE_IS_64BIT && (Constants.LINUX || Constants.MAC_OS_X), MMapDirectory.SupportsMadvise());
    }

    // RANDOM is the default (see Constants.DEFAULT_READADVICE), so test with NORMAL too
    public virtual void TestWithNormal()
    {
        int size = 8 * 1024;
        byte[] bytes = new byte[size];
        Random().NextBytes(bytes);
        using (MMapDirectory dir = new MMapDirectory(CreateTempDir("testWithRandom")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                @out.WriteBytes(bytes, 0, bytes.Length);
            }

            dir.SetReadAdvice(((_, _) => Optional<ReadAdvice>.Of(ReadAdvice.NORMAL)));
            using (IndexInput @in = dir.OpenInput("test", IOContext.DEFAULT))
            {
                byte[] readBytes = new byte[size];
                @in.ReadBytes(readBytes, 0, readBytes.Length);
                AssertArrayEquals(bytes, readBytes);
            }
        }
    }

    public virtual void TestAdviseByContextFunc()
    {
        var func = MMapDirectory.ADVISE_BY_CONTEXT;
        var flush = IOContext.Flush(new FlushInfo(1, 2));
        var merge = IOContext.Merge(new MergeInfo(1, 2, true, 4));
        var random = new DefaultIOContext(DataAccessHint.RANDOM);
        var sequential = new DefaultIOContext(DataAccessHint.SEQUENTIAL);
        AssertEquals(ReadAdvice.SEQUENTIAL, func.Apply("a", merge).Get());
        AssertEquals(ReadAdvice.SEQUENTIAL, func.Apply("b", flush).Get());
        AssertEquals(ReadAdvice.SEQUENTIAL, func.Apply("c", sequential).Get());
        AssertEquals(ReadAdvice.RANDOM, func.Apply("d", random).Get());
        // hint types other than DataAccessHint
        IList<object> hints = new List<object>();
        hints.AddAll(Enum.GetValues<FileDataHint>().Cast<object>());
        hints.AddAll(Enum.GetValues<FileTypeHint>().Cast<object>());
        hints.AddAll(Enum.GetValues<PreloadHint>().Cast<object>());
        hints.AddAll(Enum.GetValues<ReadOnceHint>().Cast<object>());
        hints.AddAll(Enum.GetValues<NoReuseHint>().Cast<object>());
        foreach (var hint in hints)
        {
            var context = new DefaultIOContext(hint);
            AssertEquals(Constants.DEFAULT_READADVICE, func.Apply("e", context).Get());
        }

        var l1 = ListUtils.Of(flush, merge, random, sequential, IOContext.DEFAULT, IOContext.READONCE);
        var l2 = hints.Stream().Map<IOContext>((h) => new DefaultIOContext(h));
        TestWithAdviseByContext(Stream<IOContext>.Concat(l1.Stream(), l2).ToList());
    }

    // trivially exercises MMapDirectory.ADVISE_BY_CONTEXT with different contexts
    internal virtual void TestWithAdviseByContext(IList<Lucene.Store.IOContext> contexts)
    {
        int size = 8 * 1024;
        byte[] bytes = new byte[size];
        Random().NextBytes(bytes);
        using (MMapDirectory dir = new MMapDirectory(CreateTempDir("testWithAdviseByContext")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                @out.WriteBytes(bytes, 0, bytes.Length);
            }

            dir.SetReadAdvice(MMapDirectory.ADVISE_BY_CONTEXT);
            foreach (var context in contexts)
            {
                using (IndexInput @in = dir.OpenInput("test", context))
                {
                    byte[] readBytes = new byte[size];
                    @in.ReadBytes(readBytes, 0, readBytes.Length);
                    AssertArrayEquals(bytes, readBytes);
                }
            }
        }
    }

    /// <summary>
    /// Only random and sequential reads get inputs of their own.
    /// </summary>
    public virtual void TestIsEfficientFor()
    {
        var random = new DefaultIOContext(DataAccessHint.RANDOM);
        var sequential = new DefaultIOContext(DataAccessHint.SEQUENTIAL);
        // larger than a page, so that slices get advised
        int size = 1 << 17;
        using (MMapDirectory dir = new MMapDirectory(CreateTempDir("testIsEfficientFor")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                @out.WriteBytes(new byte[size], 0, size);
            }

            using (IndexInput @in = dir.OpenInput("test", random))
            {
                AssertTrue("one advice for every context", @in.IsEfficientFor(sequential));
            }

            dir.SetReadAdvice(MMapDirectory.ADVISE_BY_CONTEXT);
            bool advises = MMapDirectory.SupportsMadvise();
            using (IndexInput @in = dir.OpenInput("test", random))
            {
                AssertTrue(@in.IsEfficientFor(random));
                AssertTrue("normal reads share a random input", @in.IsEfficientFor(IOContext.DEFAULT));
                AssertEquals(advises == false, @in.IsEfficientFor(sequential));
                AssertEquals("a clone reads the same pages", advises == false, @in.Clone().IsEfficientFor(sequential));
                AssertEquals("a slice reads the same pages", advises == false, @in.Slice("slice", 0, size).IsEfficientFor(sequential));
                dir.SetReadAdvice((_, _) => Optional<ReadAdvice>.Of(ReadAdvice.NORMAL));
                AssertEquals("an input keeps the function it was opened with", advises == false, @in.IsEfficientFor(sequential));
                dir.SetReadAdvice(MMapDirectory.ADVISE_BY_CONTEXT);

                IndexInput advised = @in.Slice("advised", 0, size, sequential);
                AssertTrue(advised.IsEfficientFor(sequential));
                AssertEquals(advises == false, advised.IsEfficientFor(random));
                AssertTrue("too small to be advised", @in.Slice("small", 0, 1, sequential).IsEfficientFor(random));
            }

            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("small", IOContext.DEFAULT))
            {
                @out.WriteByte((byte)0);
            }

            using (IndexInput @in = dir.OpenInput("small", random))
            {
                AssertTrue("a file within a page is not opened again", @in.IsEfficientFor(sequential));
            }

            dir.SetPreload((_, _) => true);
            using (IndexInput @in = dir.OpenInput("test", random))
            {
                AssertTrue("preloaded pages are resident", @in.IsEfficientFor(sequential));
            }
        }
    }

    public virtual void TestPreload()
    {
        AssumeTrue("madvise for preloading only works on linux/mac", MMapDirectory.SupportsMadvise());
        int size = 8 * 1024;
        byte[] bytes = new byte[size];
        Random().NextBytes(bytes);
        using (MMapDirectory dir = new MMapDirectory(CreateTempDir("testPreload")))
        {
            dir.SetPreload(MMapDirectory.PRELOAD_HINT);
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT.WithHints(PreloadHint.INSTANCE)))
            {
                @out.WriteBytes(bytes, 0, bytes.Length);
            }

            using (IndexInput @in = dir.OpenInput("test", IOContext.DEFAULT.WithHints(PreloadHint.INSTANCE)))
            {
                // the data should be loaded in memory
                AssertTrue(@in.IsLoaded().OrElse(false));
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
        using (Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("testConfined")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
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
                Func<object> task1 = (() => @in.Slice("test", 0, @in.Length()));
                var x = ExpectThrows<Exception>(ISE, (() => GetAndUnwrap(executor.Submit(task1))));
                AssertTrue(x.GetMessage().Contains("confined"));
                int offset = Random().NextInt((int)(@in.Length()));
                int length = (int)(@in.Length()) - offset;
                Func<object> task2 = (() => @in.Slice("test", offset, length));
                x = ExpectThrows<Exception>(ISE, (() => GetAndUnwrap(executor.Submit(task2))));
                AssertTrue(x.GetMessage().Contains("confined"));
                // slice.slice
                var slice = @in.Slice("test", 0, @in.Length());
                Func<object> task3 = (() => slice.Slice("test", 0, @in.Length()));
                x = ExpectThrows<Exception>(ISE, (() => GetAndUnwrap(executor.Submit(task3))));
                AssertTrue(x.GetMessage().Contains("confined"));
                // slice.clone
                x = ExpectThrows<Exception>(ISE, (() => GetAndUnwrap(executor.Submit(()=>slice.Clone()))));
                AssertTrue(x.GetMessage().Contains("confined"));
            }
        }
    }

    internal static readonly Type ISE = typeof(InvalidOperationException);
    internal static T GetAndUnwrap<T>(Future<T> future)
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
        var exts = ListUtils.Of(".si", ".cfs", ".cfe", ".dvd", ".dvm", ".nvd", ".nvm", ".fdt", ".vec", ".vex", ".vemf");
        var names = IntStream.Range(0, 50).MapToObj(((i) => "_" + i + randomGenerationOrNone.Get())).FlatMap(((s) => exts.Stream().Map(((ext) => s + ext)))).Collect(Collectors.ToList<string>());
        // Second, create a number of non-segment file names
        IntStream.Range(0, 50).MapToObj(((i) => "foo" + i)).ForEach(names.Add);
        Collections.Shuffle(names, Random());
        int size = 6;
        byte[] bytes = new byte[size];
        Random().NextBytes(bytes);
        using (var dir = new MMapDirectory(CreateTempDir("testArenas")))
        {
            foreach (var name in names)
            {
                using (Lucene.Store.IndexOutput @out = dir.CreateOutput(name, IOContext.DEFAULT))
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
                var tasks = nameLists.Stream().Map(((l) => new Func<DummyVoid>(new IndicesOpenTask(l, dir).Call))).ToList();
                var futures = tasks.Stream().Map(t=>executor.Submit(t)).ToList();
                foreach (var future in futures)
                {
                    future.Get();
                }
            }

            AssertEquals(0, dir.arenas.Count);
        }
    }

    internal class IndicesOpenTask /*: Callable<DummyVoid>*/
    {
        internal readonly IList<string> names;
        internal readonly Lucene.Store.Directory dir;
        internal IndicesOpenTask(IList<string> names, Lucene.Store.Directory dir)
        {
            this.names = names;
            this.dir = dir;
        }

        public virtual DummyVoid Call()
        {
            IList<IndexInput> closeables = new List<IndexInput>();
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

        private readonly TestMMapDirectory pclass;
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
                using (Lucene.Store.IndexOutput @out = dir.CreateOutput(name, IOContext.DEFAULT))
                {
                    @out.WriteBytes(bytes, 0, bytes.Length);
                }
            }

            IList<IndexInput> closeables = new List<IndexInput>();
            foreach (var name in names)
            {
                closeables.Add(dir.OpenInput(name, IOContext.DEFAULT));
            }

            foreach (IndexInput closeable in closeables)
            {
                closeable.Dispose();
            }

            AssertEquals(0, dir.arenas.Count);
        }
    }

    // When the permits of a group's arena are exhausted, a newer arena replaces it in the arenas map
    // while the older one is still alive. Closing the older arena must not evict the newer one.
    public virtual void TestArenasOldArenaCloseKeepsNewerArena()
    {
        string name = "_1.dat";
        byte[] bytes = new byte[4];
        Random().NextBytes(bytes);

        using (var dir = new MMapDirectory(CreateTempDir("testArenasOldArenaCloseKeepsNewerArena")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(name, IOContext.DEFAULT))
            {
                @out.WriteBytes(bytes, 0, bytes.Length);
            }

            string key = MMapDirectory.GROUP_BY_SEGMENT.Apply(name).OrElseThrow();

            // Open the same file until the permits of the first arena are exhausted, and the arenas map
            // holds a newer arena for the group. The number of permits is at most MAX_PERMITS, so the
            // loop is bounded by one more open than that.
            IList<IndexInput> oldInputs = new List<IndexInput>();
            oldInputs.Add(dir.OpenInput(name, IOContext.DEFAULT));
            RefCountedSharedArena oldArena = dir.arenas.GetValueOrDefault(key);
            AssertNotNull(oldArena);

            IndexInput newInput = null;
            for (int i = 0; i <= RefCountedSharedArena.MAX_PERMITS && newInput == null; i++)
            {
                IndexInput @in = dir.OpenInput(name, IOContext.DEFAULT);
                if (dir.arenas.GetValueOrDefault(key) == oldArena)
                {
                    oldInputs.Add(@in);
                }
                else
                {
                    newInput = @in;
                }
            }

            AssertNotNull("permits were never exhausted", newInput);
            RefCountedSharedArena newArena = dir.arenas.GetValueOrDefault(key);
            AssertNotNull(newArena);
            AssertNotSame(oldArena, newArena);

            // Closing all inputs of the old arena closes it, but the newer arena is still live
            foreach (IndexInput @in in oldInputs)
            {
                @in.Dispose();
            }

            AssertSame("old arena's close evicted the newer arena", newArena, dir.arenas.GetValueOrDefault(key));

            // Further opens of the group still share the newer arena
            IndexInput another = dir.OpenInput(name, IOContext.DEFAULT);
            AssertSame(newArena, dir.arenas.GetValueOrDefault(key));
            AssertEquals(1, dir.arenas.Count);
            another.Dispose();

            newInput.Dispose();
            AssertEquals(0, dir.arenas.Count);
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

    // slice(String, long, long, IOContext) must apply the same bounds checks as the overload without
    // a context.
    public virtual void TestSliceWithContextBoundsCheck()
    {
        using (Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("testSliceWithContextBoundsCheck")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                @out.WriteBytes(new byte[64], 0, 64);
            }

            using (var @in = dir.OpenInput("test", IOContext.DEFAULT))
            {
                ExpectThrows<ArgumentException>(typeof(ArgumentException), () => @in.Slice("s", 1, @in.Length(), IOContext.DEFAULT));
                ExpectThrows<ArgumentException>(typeof(ArgumentException), () => @in.Slice("s", -1, 1, IOContext.DEFAULT));
                ExpectThrows<ArgumentException>(typeof(ArgumentException), () => @in.Slice("s", 0, @in.Length() + 1, IOContext.DEFAULT));
                @in.Slice("s", 0, @in.Length(), IOContext.DEFAULT).Dispose();
            }
        }
    }

    // A new file starts at N - 1: the first call probes, a hit switches to sampling, and a
    // miss makes the file earn N hits again.
    public virtual void TestFirstProbeDecides()
    {
        PrefetchBackoff warm = new PrefetchBackoff();
        AssertTrue(warm.ShouldProbe(1));
        warm.OnHit();
        int probes = 0;
        for (int i = 0; i < PrefetchBackoff.SKIP * 4; i++)
        {
            if (warm.ShouldProbe(i + 1))
            {
                probes++;
            }
        }

        AssertEquals(4, probes);

        PrefetchBackoff cold = new PrefetchBackoff();
        AssertTrue(cold.ShouldProbe(1));
        cold.OnMiss();
        for (int i = 0; i < PrefetchBackoff.N; i++)
        {
            AssertTrue("call " + i, cold.ShouldProbe(i + 1));
            cold.OnHit();
        }

        AssertFalse(cold.ShouldProbe(1));
    }

    // Inputs start at well-spread phases, so among these SKIP clones of a warm input exactly one
    // samples on its first prefetch call.
    public virtual void TestClonesSampleAtDifferentOffsets()
    {
        using (MMapDirectory dir = new MMapDirectory(CreateTempDir("testClonesSampleAtDifferentOffsets")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                @out.WriteBytes(new byte[64], 0, 64);
            }

            using (var @in = (MemorySegmentIndexInput)dir.OpenInput("test", IOContext.DEFAULT))
            {
                @in.backoff.OnHit(); // the first probe hit, so the file is sampling
                int firstCallProbes = 0;
                for (int i = 0; i < PrefetchBackoff.SKIP; i++)
                {
                    MemorySegmentIndexInput clone = @in.Clone();
                    if (clone.backoff.ShouldProbe(++clone.prefetchCalls))
                    {
                        firstCallProbes++;
                    }
                }

                AssertEquals(1, firstCallProbes);
            }
        }
    }

    public virtual void TestPrefetchWithSingleSegment()
    {
        TestPrefetchWithSegments(64 * 1024);
    }

    public virtual void TestPrefetchWithMultiSegment()
    {
        TestPrefetchWithSegments(16 * 1024);
    }

    internal static readonly Type IOOBE = typeof(IndexOutOfRangeException);
    // does not verify that the actual segment is prefetched, but rather exercises the code and bounds
    internal virtual void TestPrefetchWithSegments(int maxChunkSize)
    {
        byte[] bytes = new byte[(maxChunkSize * 2) + 1];
        using (Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("testPrefetchWithSegments"), maxChunkSize))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                @out.WriteBytes(bytes, 0, bytes.Length);
            }

            using (var @in = dir.OpenInput("test", IOContext.READONCE))
            {
                @in.Prefetch(0, @in.Length());
                ExpectThrows(IOOBE, (() => @in.Prefetch(1, @in.Length())));
                ExpectThrows(IOOBE, (() => @in.Prefetch(@in.Length(), 1)));
                var slice1 = @in.Slice("slice-1", 1, @in.Length() - 1);
                slice1.Prefetch(0, slice1.Length());
                ExpectThrows(IOOBE, (() => slice1.Prefetch(1, slice1.Length())));
                ExpectThrows(IOOBE, (() => slice1.Prefetch(slice1.Length(), 1)));
                // we sliced off all but one byte from the first complete memory segment
                var slice2 = @in.Slice("slice-2", maxChunkSize - 1, @in.Length() - maxChunkSize + 1);
                slice2.Prefetch(0, slice2.Length());
                ExpectThrows(IOOBE, (() => slice2.Prefetch(1, slice2.Length())));
                ExpectThrows(IOOBE, (() => slice2.Prefetch(slice2.Length(), 1)));
            }
        }
    }
}
