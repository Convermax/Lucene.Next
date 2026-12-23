using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene.Tests.Store;
public abstract class BaseLockFactoryTestCase : LuceneTestCase
{
    /// <summary>
    /// Subclass returns the Directory to be tested; if it's an FS-based directory it should point to
    /// the specified path, else it can ignore it.
    /// </summary>
    protected abstract Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path);
    /// <summary>
    /// Test obtaining and releasing locks, checking validity
    /// </summary>
    public virtual void TestBasics()
    {
        System.IO.FileSystemInfo tempPath = CreateTempDir();
        Lucene.Store.Directory dir = GetDirectory(tempPath);
        Lucene.Store.Lock l = dir.ObtainLock("commit");
        // shouldn't be able to get the lock twice
        ExpectThrows<LockObtainFailedException>(typeof(LockObtainFailedException), (() =>
        {
            dir.ObtainLock("commit");
        }));
        l.Dispose();
        // Make sure we can obtain first one again:
        l = dir.ObtainLock("commit");
        l.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test closing locks twice
    /// </summary>
    public virtual void TestDoubleClose()
    {
        System.IO.FileSystemInfo tempPath = CreateTempDir();
        Lucene.Store.Directory dir = GetDirectory(tempPath);
        Lucene.Store.Lock l = dir.ObtainLock("commit");
        l.Dispose();
        // close again, should be no exception
        l.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test ensureValid returns true after acquire
    /// </summary>
    public virtual void TestValidAfterAcquire()
    {
        System.IO.FileSystemInfo tempPath = CreateTempDir();
        Lucene.Store.Directory dir = GetDirectory(tempPath);
        Lucene.Store.Lock l = dir.ObtainLock("commit");
        // no exception
        l.EnsureValid();
        l.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test ensureValid throws exception after close
    /// </summary>
    public virtual void TestInvalidAfterClose()
    {
        System.IO.FileSystemInfo tempPath = CreateTempDir();
        Lucene.Store.Directory dir = GetDirectory(tempPath);
        Lucene.Store.Lock l = dir.ObtainLock("commit");
        l.Dispose();
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            l.EnsureValid();
        }));
        dir.Dispose();
    }

    public virtual void TestObtainConcurrently()
    {
        System.IO.FileSystemInfo tempPath = CreateTempDir();
        Lucene.Store.Directory directory = GetDirectory(tempPath);
        AtomicBoolean running = new AtomicBoolean(true);
        AtomicInt32 atomicCounter = new AtomicInt32(0);
        System.Threading.Lock assertingLock = new System.Threading.Lock();
        int numThreads = 2 + Random().NextInt(10);
        int runs = AtLeast(1000);
        CyclicBarrier barrier = new CyclicBarrier(numThreads);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper(barrier, running, directory, assertingLock, atomicCounter, runs);
            threads[i].Start();
        }

        for (int i = 0; i < threads.Length; i++)
        {
            threads[i].Join();
        }

        directory.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                barrier.Await();
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }

            while (running.Get())
            {
                try
                {
                    using (Lucene.Store.Lock @lock = directory.ObtainLock("foo.lock"))
                    {
                        //AssertFalse(assertingLock.IsLocked());
                        if (assertingLock.TryLock())
                        {
                            assertingLock.Unlock();
                        }
                        else
                        {
                            Fail();
                        }

                        // stupid compiler
                        if (Asserts.Enabled && !(@lock != null))
                            throw new InvalidOperationException("@lock!=null");
                    }
                }
                catch (System.IO.IOException _)
                {
                }

                if (atomicCounter.IncrementAndGet() > runs)
                {
                    running.Set(false);
                }
            }
        }

        private readonly CyclicBarrier barrier;
        private readonly AtomicBoolean running;
        private readonly Lucene.Store.Directory directory;
        private readonly System.Threading.Lock assertingLock;
        private readonly AtomicInt32 atomicCounter;
        private readonly int runs;
        public AnonymousThreadWrapper(CyclicBarrier barrier, AtomicBoolean running, Lucene.Store.Directory directory, System.Threading.Lock assertingLock, AtomicInt32 atomicCounter, int runs)
        {
            this.barrier = barrier;
            this.running = running;
            this.directory = directory;
            this.assertingLock = assertingLock;
            this.atomicCounter = atomicCounter;
            this.runs = runs;
        }
    }

    // Verify: do stress test, by opening IndexReaders and
    // IndexWriters over & over in 2 threads and making sure
    // no unexpected exceptions are raised:
    public virtual void TestStressLocks()
    {
        System.IO.FileSystemInfo tempPath = CreateTempDir();
        AssumeFalse("cannot handle buggy Files.delete", TestUtil.HasWindowsFS(tempPath));
        Lucene.Store.Directory dir = GetDirectory(tempPath);
        // First create a 1 doc index:
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE));
        AddDoc(w);
        w.Dispose();
        int numIterations = AtLeast(20);
        WriterThread writer = new WriterThread(this, numIterations, dir);
        SearcherThread searcher = new SearcherThread(numIterations, dir);
        writer.Start();
        searcher.Start();
        writer.Join();
        searcher.Join();
        AssertTrue("IndexWriter hit unexpected exceptions", !writer.hitException);
        AssertTrue("IndexSearcher hit unexpected exceptions", !searcher.hitException);
        dir.Dispose();
    }

    private void AddDoc(Lucene.Index.IndexWriter writer)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        writer.AddDocument(doc);
    }

    private class WriterThread : ThreadWrapper
    {
        private Lucene.Store.Directory dir;
        private int numIteration;
        public bool hitException = false;
        public WriterThread(BaseLockFactoryTestCase pclass, int numIteration, Lucene.Store.Directory dir)
        {
            this.pclass = pclass;
            this.numIteration = numIteration;
            this.dir = dir;
        }

        private string ToString(System.IO.MemoryStream baos)
        {
            try
            {
                return baos.ToString(Encoding.UTF8);
            }
            catch (UnsupportedEncodingException uee)
            {
                // shouldn't happen
                throw new Exception(nameof(UnsupportedEncodingException), uee);
            }
        }

        public override void Run()
        {
            Lucene.Index.IndexWriter writer = null;
            System.IO.MemoryStream baos = new System.IO.MemoryStream();
            for (int i = 0; i < this.numIteration; i++)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: WriterThread iter=" + i);
                }

                Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
                // We only print the IW infoStream output on exc, below:
                System.IO.StreamWriter printStream;
                try
                {
                    printStream = new System.IO.StreamWriter(baos,Encoding.UTF8);
                    printStream.AutoFlush = true;
                }
                catch (UnsupportedEncodingException uee)
                {
                    // shouldn't happen
                    throw new Exception(nameof(UnsupportedEncodingException), uee);
                }

                iwc.SetInfoStream(new PrintStreamInfoStream(printStream));
                printStream.Println("\nTEST: WriterThread iter=" + i);
                iwc.SetOpenMode(OpenMode.APPEND);
                try
                {
                    writer = new Lucene.Index.IndexWriter(dir, iwc);
                }
                catch (Exception t)
                {
                    if (Constants.WINDOWS && t is AccessDeniedException)
                    {
                        // LUCENE-6684: suppress this: on Windows, a file in the curious "pending delete" state
                        // can
                        // cause this exc on IW init, where one thread/process deleted an old
                        // segments_N, but the delete hasn't finished yet because other threads/processes
                        // still have it open
                        printStream.Println("TEST: AccessDeniedException on init writer");
                        t.PrintStackTrace(printStream);
                    }
                    else
                    {
                        hitException = true;
                        DummySystem.@out.Println("Stress Test Index Writer: creation hit unexpected exception: " + t.ToString());
                        t.PrintStackTrace(DummySystem.@out);
                        DummySystem.@out.Println(ToString(baos));
                    }

                    break;
                }

                try
                {
                    this.pclass.AddDoc(writer);
                }
                catch (Exception t)
                {
                    hitException = true;
                    DummySystem.@out.Println("Stress Test Index Writer: addDoc hit unexpected exception: " + t.ToString());
                    t.PrintStackTrace(DummySystem.@out);
                    DummySystem.@out.Println(ToString(baos));
                    break;
                }

                try
                {
                    writer.Dispose();
                }
                catch (Exception t)
                {
                    hitException = true;
                    DummySystem.@out.Println("Stress Test Index Writer: close hit unexpected exception: " + t.ToString());
                    t.PrintStackTrace(DummySystem.@out);
                    DummySystem.@out.Println(ToString(baos));
                    break;
                }
            }
        }

        private readonly BaseLockFactoryTestCase pclass;
    }

    private class SearcherThread : ThreadWrapper
    {
        private Lucene.Store.Directory dir;
        private int numIteration;
        public bool hitException = false;
        public SearcherThread(int numIteration, Lucene.Store.Directory dir)
        {
            this.numIteration = numIteration;
            this.dir = dir;
        }

        public override void Run()
        {
            IndexReader reader = null;
            IndexSearcher searcher = null;
            Query query = new TermQuery(new Term("content", "aaa"));
            for (int i = 0; i < this.numIteration; i++)
            {
                try
                {
                    reader = DirectoryReader.Open(dir);
                    searcher = NewSearcher(reader);
                }
                catch (Exception e)
                {
                    hitException = true;
                    DummySystem.@out.Println("Stress Test Index Searcher: create hit unexpected exception: " + e.ToString());
                    e.PrintStackTrace(DummySystem.@out);
                    break;
                }

                try
                {
                    searcher.Search(query, 1000);
                }
                catch (System.IO.IOException e)
                {
                    hitException = true;
                    DummySystem.@out.Println("Stress Test Index Searcher: search hit unexpected exception: " + e.ToString());
                    e.PrintStackTrace(DummySystem.@out);
                    break;
                }

                // System.out.println(hits.length() + " total results");
                try
                {
                    reader.Dispose();
                }
                catch (System.IO.IOException e)
                {
                    hitException = true;
                    DummySystem.@out.Println("Stress Test Index Searcher: close hit unexpected exception: " + e.ToString());
                    e.PrintStackTrace(DummySystem.@out);
                    break;
                }
            }
        }
    }
}