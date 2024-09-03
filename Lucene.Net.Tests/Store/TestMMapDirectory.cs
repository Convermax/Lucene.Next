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
                AssertEquals(16, @in.Slice("test", 0, @in.Length()).Length());
                AssertEquals(15, @in.Slice("test", 1, @in.Length() - 1).Length());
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
}