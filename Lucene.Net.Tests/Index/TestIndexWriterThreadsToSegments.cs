using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Index;
[LuceneTestCase.SuppressCodecs("SimpleText", "Direct")]
public class TestIndexWriterThreadsToSegments : LuceneTestCase
{
    // LUCENE-5644: for first segment, two threads each indexed one doc (likely concurrently), but for
    // second segment, each thread indexed the
    // doc NOT at the same time, and should have shared the same thread state / segment
    public virtual void TestSegmentCountOnFlushBasic()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        CountDownLatch startingGun = new CountDownLatch(1);
        CountDownLatch startDone = new CountDownLatch(2);
        CountDownLatch middleGun = new CountDownLatch(1);
        CountDownLatch finalGun = new CountDownLatch(1);
        ThreadWrapper[] threads = new ThreadWrapper[2];
        for (int i = 0; i < threads.Length; i++)
        {
            int threadID = i;
            threads[i] = new AnonymousThreadWrapper(startingGun, w, startDone, middleGun, threadID, finalGun);
            threads[i].Start();
        }

        startingGun.CountDown();
        startDone.Await();
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(2, r.NumDocs());
        int numSegments = r.Leaves().Count;
        // 1 segment if the threads ran sequentially, else 2:
        AssertTrue(numSegments <= 2);
        r.Dispose();
        middleGun.CountDown();
        threads[0].Join();
        finalGun.CountDown();
        threads[1].Join();
        r = DirectoryReader.Open(w);
        AssertEquals(4, r.NumDocs());
        // Both threads should have shared a single thread state since they did not try to index
        // concurrently:
        AssertEquals(1 + numSegments, r.Leaves().Count);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                startingGun.Await();
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewTextField("field", "here is some text", Field.Store.NO));
                w.AddDocument(doc);
                startDone.CountDown();
                middleGun.Await();
                if (threadID == 0)
                {
                    w.AddDocument(doc);
                }
                else
                {
                    finalGun.Await();
                    w.AddDocument(doc);
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly Org.Apache.Lucene.Index.IndexWriter w;
        private readonly CountDownLatch startDone;
        private readonly CountDownLatch middleGun;
        private readonly int threadID;
        private readonly CountDownLatch finalGun;
        public AnonymousThreadWrapper(CountDownLatch startingGun, Org.Apache.Lucene.Index.IndexWriter w, CountDownLatch startDone, CountDownLatch middleGun, int threadID, CountDownLatch finalGun)
        {
            this.startingGun = startingGun;
            this.w = w;
            this.startDone = startDone;
            this.middleGun = middleGun;
            this.threadID = threadID;
            this.finalGun = finalGun;
        }
    }

    /// <summary>
    /// Maximum number of simultaneous threads to use for each iteration.
    /// </summary>
    private static readonly int MAX_THREADS_AT_ONCE = 10;
    internal class CheckSegmentCount : Runnable, IDisposable
    {
        private readonly AtomicInt32 maxThreadCountPerIter;
        private readonly AtomicInt32 indexingCount;
        private Org.Apache.Lucene.Index.DirectoryReader r;
        public CheckSegmentCount(Org.Apache.Lucene.Index.IndexWriter w, AtomicInt32 maxThreadCountPerIter, AtomicInt32 indexingCount)
        {
            this.maxThreadCountPerIter = maxThreadCountPerIter;
            this.indexingCount = indexingCount;
            r = DirectoryReader.Open(w);
            AssertEquals(0, r.Leaves().Count);
            SetNextIterThreadCount();
        }

        public virtual void Run()
        {
            try
            {
                int oldSegmentCount = r.Leaves().Count;
                Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
                AssertNotNull(r2);
                r.Dispose();
                r = r2;
                int maxExpectedSegments = oldSegmentCount + maxThreadCountPerIter.Get();
                if (VERBOSE)
                {
                    System.@out.Println("TEST: iter done; now verify oldSegCount=" + oldSegmentCount + " newSegCount=" + r2.Leaves().Count + " maxExpected=" + maxExpectedSegments);
                }

                // NOTE: it won't necessarily be ==, in case some threads were strangely scheduled and never
                // conflicted with one another (should be uncommon...?):
                AssertTrue(r.Leaves().Count <= maxExpectedSegments);
                SetNextIterThreadCount();
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private void SetNextIterThreadCount()
        {
            indexingCount.Set(0);
            maxThreadCountPerIter.Set(TestUtil.NextInt(Random(), 1, MAX_THREADS_AT_ONCE));
            if (VERBOSE)
            {
                System.@out.Println("TEST: iter set maxThreadCount=" + maxThreadCountPerIter.Get());
            }
        }

        public virtual void Dispose()
        {
            r.Dispose();
            r = null;
        }
    }

    // LUCENE-5644: index docs w/ multiple threads but in between flushes we limit how many threads
    // can index concurrently in the next
    // iteration, and then verify that no more segments were flushed than number of threads:
    public virtual void TestSegmentCountOnFlushRandom()
    {
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir());
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        // Never trigger flushes (so we only flush on getReader):
        iwc.SetMaxBufferedDocs(100000000);
        iwc.SetRAMBufferSizeMB(-1);
        // Never trigger merges (so we can simplistically count flushed segments):
        iwc.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        // How many threads are indexing in the current cycle:
        AtomicInt32 indexingCount = new AtomicInt32();
        // How many threads we will use on each cycle:
        AtomicInt32 maxThreadCount = new AtomicInt32();
        CheckSegmentCount checker = new CheckSegmentCount(w, maxThreadCount, indexingCount);
        // We spin up 10 threads up front, but then in between flushes we limit how many can run on each
        // iteration
        int ITERS = TEST_NIGHTLY ? 300 : 10;
        ThreadWrapper[] threads = new ThreadWrapper[MAX_THREADS_AT_ONCE];
        // We use this to stop all threads once they've indexed their docs in the current iter, and pull
        // a new NRT reader, and verify the
        // segment count:
        CyclicBarrier barrier = new CyclicBarrier(MAX_THREADS_AT_ONCE, checker);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper1(ITERS, indexingCount, maxThreadCount, w, barrier);
            threads[i].Start();
        }

        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        IOUtils.Dispose(checker, w, dir);
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                for (int iter = 0; iter < ITERS; iter++)
                {
                    if (indexingCount.IncrementAndGet() <= maxThreadCount.Get())
                    {
                        if (VERBOSE)
                        {
                            System.@out.Println("TEST: " + Thread.CurrentThread().GetName() + ": do index");
                        }

                        // We get to index on this cycle:
                        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                        doc.Add(new TextField("field", "here is some text that is a bit longer than normal trivial text", Field.Store.NO));
                        for (int j = 0; j < 200; j++)
                        {
                            w.AddDocument(doc);
                        }
                    }
                    else
                    {
                        // We lose: no indexing for us on this cycle
                        if (VERBOSE)
                        {
                            System.@out.Println("TEST: " + Thread.CurrentThread().GetName() + ": don't index");
                        }
                    }

                    barrier.Await();
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly // We spin up 10 threads up front, but then in between flushes we limit how many can run on each
        // iteration
        int ITERS;
        private readonly // How many threads are indexing in the current cycle:
        AtomicInt32 indexingCount;
        private readonly // How many threads we will use on each cycle:
        AtomicInt32 maxThreadCount;
        private readonly Org.Apache.Lucene.Index.IndexWriter w;
        private readonly // We use this to stop all threads once they've indexed their docs in the current iter, and pull
        // a new NRT reader, and verify the
        // segment count:
        CyclicBarrier barrier;
        public AnonymousThreadWrapper1(// We spin up 10 threads up front, but then in between flushes we limit how many can run on each
        // iteration
        int ITERS, // How many threads are indexing in the current cycle:
        AtomicInt32 indexingCount, // How many threads we will use on each cycle:
        AtomicInt32 maxThreadCount, Org.Apache.Lucene.Index.IndexWriter w, // We use this to stop all threads once they've indexed their docs in the current iter, and pull
        // a new NRT reader, and verify the
        // segment count:
        CyclicBarrier barrier)
        {
            this.ITERS = ITERS;
            this.indexingCount = indexingCount;
            this.maxThreadCount = maxThreadCount;
            this.w = w;
            this.barrier = barrier;
        }
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestManyThreadsClose()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Random r = Random();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(r, new MockAnalyzer(r));
        iwc.SetCommitOnClose(false);
        RandomIndexWriter w = new RandomIndexWriter(r, dir, iwc);
        TestUtil.ReduceOpenFiles(w.w);
        w.SetDoRandomForceMerge(false);
        ThreadWrapper[] threads = new ThreadWrapper[TestUtil.NextInt(Random(), 4, 30)];
        CountDownLatch startingGun = new CountDownLatch(1);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper2(startingGun, w);
            threads[i].Start();
        }

        startingGun.CountDown();
        Thread.Sleep(100);
        try
        {
            w.Dispose();
        }
        catch (InvalidOperationException ise)
        {
        }

        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper2 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                startingGun.Await();
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new TextField("field", "here is some text that is a bit longer than normal trivial text", Field.Store.NO));
                for (int j = 0; j < 1000; j++)
                {
                    w.AddDocument(doc);
                }
            }
            catch (ObjectDisposedException ace)
            {
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly RandomIndexWriter w;
        public AnonymousThreadWrapper2(CountDownLatch startingGun, RandomIndexWriter w)
        {
            this.startingGun = startingGun;
            this.w = w;
        }
    }

    // TODO: can we make this test more efficient so it doesn't need to be nightly?
    public virtual void TestDocsStuckInRAMForever()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetRAMBufferSizeMB(0.2);
        Codec codec = TestUtil.GetDefaultCodec();
        iwc.SetCodec(codec);
        iwc.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        CountDownLatch startingGun = new CountDownLatch(1);
        ThreadWrapper[] threads = new ThreadWrapper[2];
        for (int i = 0; i < threads.Length; i++)
        {
            int threadID = i;
            threads[i] = new AnonymousThreadWrapper3(startingGun, threadID, w);
            threads[i].Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        HashSet<string> segSeen = new HashSet();
        int thread0Count = 0;
        int thread1Count = 0;
        // At this point the writer should have 2 thread states w/ docs; now we index with only 1 thread
        // until we see all 1000 thread0 & thread1
        // docs flushed.  If the writer incorrectly holds onto previously indexed docs forever then this
        // will run forever:
        long counter = 0;
        long checkAt = 100;
        while (thread0Count < 1000 || thread1Count < 1000)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("field", "threadIDmain", Field.Store.NO));
            w.AddDocument(doc);
            if (counter++ == checkAt)
            {
                foreach (string fileName in dir.ListAll())
                {
                    if (fileName.EndsWith(".si"))
                    {
                        string segName = IndexFileNames.ParseSegmentName(fileName);
                        if (segSeen.Contains(segName) == false)
                        {
                            segSeen.Add(segName);
                            byte[] id = ReadSegmentInfoID(dir, fileName);
                            Org.Apache.Lucene.Index.SegmentInfo si = TestUtil.GetDefaultCodec().SegmentInfoFormat().Read(dir, segName, id, IOContext.DEFAULT);
                            si.SetCodec(codec);
                            SegmentCommitInfo sci = new SegmentCommitInfo(si, 0, 0, -1, -1, -1, StringHelper.RandomId());
                            SegmentReader sr = new SegmentReader(sci, Version.LATEST.major, IOContext.DEFAULT);
                            try
                            {
                                thread0Count += sr.DocFreq(new Term("field", "threadID0"));
                                thread1Count += sr.DocFreq(new Term("field", "threadID1"));
                            }
                            finally
                            {
                                sr.Dispose();
                            }
                        }
                    }
                }

                checkAt = (long)((checkAt * 1.25));
                counter = 0;
            }
        }

        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper3 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                startingGun.Await();
                for (int j = 0; j < 1000; j++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(NewStringField("field", "threadID" + threadID, Field.Store.NO));
                    w.AddDocument(doc);
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly int threadID;
        private readonly Org.Apache.Lucene.Index.IndexWriter w;
        public AnonymousThreadWrapper3(CountDownLatch startingGun, int threadID, Org.Apache.Lucene.Index.IndexWriter w)
        {
            this.startingGun = startingGun;
            this.threadID = threadID;
            this.w = w;
        }
    }

    // TODO: remove this hack and fix this test to be better?
    // the whole thing relies on default codec too...
    internal virtual byte[] ReadSegmentInfoID(Org.Apache.Lucene.Store.Directory dir, string file)
    {
        using (IndexInput @in = dir.OpenInput(file, IOContext.DEFAULT))
        {
            // magic
            @in.ReadInt();
            // codec name
            @in.ReadString();
            // version
            @in.ReadInt();
            byte[] id = new byte[StringHelper.ID_LENGTH];
            @in.ReadBytes(id, 0, id.Length);
            return id;
        }
    }
}