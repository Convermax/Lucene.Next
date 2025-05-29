using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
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
[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestIndexWriterWithThreads : LuceneTestCase
{
    // Used by test cases below
    private class IndexerThread : ThreadWrapper
    {
        private readonly CyclicBarrier syncStart;
        internal Exception error;
        internal Org.Apache.Lucene.Index.IndexWriter writer;
        internal bool noErrors;
        internal volatile int addCount;
        public IndexerThread(Org.Apache.Lucene.Index.IndexWriter writer, bool noErrors, CyclicBarrier syncStart)
        {
            this.writer = writer;
            this.noErrors = noErrors;
            this.syncStart = syncStart;
        }

        [SuppressForbidden(reason: "Thread sleep")]
        public virtual void Run()
        {
            try
            {
                syncStart.Await();
            }
            catch (BrokenBarrierException e)
            {
                error = e;
                throw new Exception(e);
            }
            catch (InterruptedException e)
            {
                error = e;
                throw new Exception(e);
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            FieldType customType = new FieldType(TextField.TYPE_STORED);
            customType.SetStoreTermVectors(true);
            customType.SetStoreTermVectorPositions(true);
            customType.SetStoreTermVectorOffsets(true);
            doc.Add(NewField("field", "aaa bbb ccc ddd eee fff ggg hhh iii jjj", customType));
            doc.Add(new NumericDocValuesField("dv", 5));
            int idUpto = 0;
            int fullCount = 0;
            do
            {
                try
                {
                    writer.UpdateDocument(new Term("id", "" + (idUpto++)), doc);
                    addCount++;
                }
                catch (System.IO.IOException ioe)
                {
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: expected exc:");
                        ioe.PrintStackTrace(System.@out);
                    }

                    // System.out.println(Thread.currentThread().getName() + ": hit exc");
                    // ioe.printStackTrace(System.out);
                    if (ioe.GetMessage().StartsWith("fake disk full at") || ioe.GetMessage().Equals("now failing on purpose"))
                    {
                        try
                        {
                            Thread.Sleep(1);
                        }
                        catch (InterruptedException ie)
                        {
                            throw new ThreadInterruptedException(ie);
                        }

                        if (fullCount++ >= 5)
                            break;
                    }
                    else
                    {
                        if (noErrors)
                        {
                            System.@out.Println(Thread.CurrentThread().GetName() + ": ERROR: unexpected IOException:");
                            ioe.PrintStackTrace(System.@out);
                            error = ioe;
                        }

                        break;
                    }
                }
                catch (InvalidOperationException ise)
                {
                    // OK: abort closes the writer
                    break;
                }
                catch (Exception t)
                {
                    if (noErrors)
                    {
                        System.@out.Println(Thread.CurrentThread().GetName() + ": ERROR: unexpected Throwable:");
                        t.PrintStackTrace(System.@out);
                        error = t;
                    }

                    break;
                }
            }
            while (true);
        }
    }

    // LUCENE-1130: make sure immediate disk full on creating
    // an IndexWriter (hit during DWPT#updateDocuments()), with
    // multiple threads, is OK:
    public virtual void TestImmediateDiskFullWithThreads()
    {
        int NUM_THREADS = 3;
        int numIterations = TEST_NIGHTLY ? 10 : 1;
        for (int iter = 0; iter < numIterations; iter++)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter=" + iter);
            }

            MockDirectoryWrapper dir = NewMockDirectory();
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(4)).SetCommitOnClose(false));
            ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
            dir.SetMaxSizeInBytes(4 * 1024 + 20 * iter);
            CyclicBarrier syncStart = new CyclicBarrier(NUM_THREADS + 1);
            IndexerThread[] threads = new IndexerThread[NUM_THREADS];
            for (int i = 0; i < NUM_THREADS; i++)
            {
                threads[i] = new IndexerThread(writer, true, syncStart);
                threads[i].Start();
            }

            syncStart.Await();
            for (int i = 0; i < NUM_THREADS; i++)
            {
                // Without fix for LUCENE-1130: one of the
                // threads will hang
                threads[i].Join();
                AssertTrue("hit unexpected Throwable", threads[i].error == null);
            }

            // Make sure once disk space is avail again, we can
            // cleanly close:
            dir.SetMaxSizeInBytes(0);
            try
            {
                writer.Commit();
            }
            catch (ObjectDisposedException ace)
            {
                // OK: abort closes the writer
                AssertTrue(writer.IsDeleterClosed());
            }
            finally
            {
                writer.Dispose();
            }

            dir.Dispose();
        }
    }

    // LUCENE-1130: make sure we can close() even while
    // threads are trying to add documents.  Strictly
    // speaking, this isn't valid us of Lucene's APIs, but we
    // still want to be robust to this case:
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestCloseWithThreads()
    {
        int NUM_THREADS = 3;
        int numIterations = TEST_NIGHTLY ? 7 : 3;
        for (int iter = 0; iter < numIterations; iter++)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter=" + iter);
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(4)).SetCommitOnClose(false));
            ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
            CyclicBarrier syncStart = new CyclicBarrier(NUM_THREADS + 1);
            IndexerThread[] threads = new IndexerThread[NUM_THREADS];
            for (int i = 0; i < NUM_THREADS; i++)
            {
                threads[i] = new IndexerThread(writer, false, syncStart);
                threads[i].Start();
            }

            syncStart.Await();
            bool done = false;
            while (!done)
            {
                Thread.Sleep(100);
                for (int i = 0; i < NUM_THREADS; i++)
                    // only stop when at least one thread has added a doc
                    if (threads[i].addCount > 0)
                    {
                        done = true;
                        break;
                    }
                    else if (!threads[i].IsAlive())
                    {
                        Fail("thread failed before indexing a single document");
                    }
            }

            if (VERBOSE)
            {
                System.@out.Println("\nTEST: now close");
            }

            try
            {
                writer.Commit();
            }
            finally
            {
                writer.Dispose();
            }

            // Make sure threads that are adding docs are not hung:
            for (int i = 0; i < NUM_THREADS; i++)
            {
                // Without fix for LUCENE-1130: one of the
                // threads will hang
                threads[i].Join();
                // [DW] this is unreachable once join() returns a thread cannot be alive.
                if (threads[i].IsAlive())
                    Fail("thread seems to be hung");
            }

            // Quick test to make sure index is not corrupt:
            IndexReader reader = DirectoryReader.Open(dir);
            PostingsEnum tdocs = TestUtil.Docs(Random(), reader, "field", new BytesRef("aaa"), null, 0);
            int count = 0;
            while (tdocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                count++;
            }

            AssertTrue(count > 0);
            reader.Dispose();
            dir.Dispose();
        }
    }

    // Runs test, with multiple threads, using the specific
    // failure to trigger an IOException
    public virtual void _testMultipleThreadsFailure(MockDirectoryWrapper.Failure failure)
    {
        int NUM_THREADS = 3;
        for (int iter = 0; iter < 2; iter++)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: iter=" + iter);
            }

            MockDirectoryWrapper dir = NewMockDirectory();
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(4)).SetCommitOnClose(false));
            ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
            CyclicBarrier syncStart = new CyclicBarrier(NUM_THREADS + 1);
            IndexerThread[] threads = new IndexerThread[NUM_THREADS];
            for (int i = 0; i < NUM_THREADS; i++)
            {
                threads[i] = new IndexerThread(writer, true, syncStart);
                threads[i].Start();
            }

            syncStart.Await();
            dir.FailOn(failure);
            failure.SetDoFail();
            for (int i = 0; i < NUM_THREADS; i++)
            {
                threads[i].Join();
                AssertTrue("hit unexpected Throwable", threads[i].error == null);
            }

            bool success = false;
            try
            {
                writer.Commit();
                writer.Dispose();
                success = true;
            }
            catch (ObjectDisposedException ace)
            {
                // OK: abort closes the writer
                AssertTrue(writer.IsDeleterClosed());
            }
            catch (System.IO.IOException ioe)
            {
                writer.Rollback();
                failure.ClearDoFail();
            }

            if (VERBOSE)
            {
                System.@out.Println("TEST: success=" + success);
            }

            if (success)
            {
                IndexReader reader = DirectoryReader.Open(dir);
                Bits delDocs = MultiBits.GetLiveDocs(reader);
                StoredFields storedFields = reader.StoredFields();
                TermVectors termVectors = reader.TermVectors();
                for (int j = 0; j < reader.MaxDoc(); j++)
                {
                    if (delDocs == null || !delDocs[j])
                    {
                        storedFields.Document(j);
                        termVectors[j];
                    }
                }

                reader.Dispose();
            }

            dir.Dispose();
        }
    }

    // Runs test, with one thread, using the specific failure
    // to trigger an IOException
    public virtual void _testSingleThreadFailure(MockDirectoryWrapper.Failure failure)
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergeScheduler(new ConcurrentMergeScheduler()).SetCommitOnClose(false);
        if (iwc.GetMergeScheduler() is ConcurrentMergeScheduler)
        {
            iwc.SetMergeScheduler(new AnonymousSuppressingConcurrentMergeScheduler());
        }

        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        doc.Add(NewField("field", "aaa bbb ccc ddd eee fff ggg hhh iii jjj", customType));
        for (int i = 0; i < 6; i++)
            writer.AddDocument(doc);
        dir.FailOn(failure);
        failure.SetDoFail();
        ExpectThrows(typeof(System.IO.IOException), (() =>
        {
            writer.AddDocument(doc);
            writer.AddDocument(doc);
            writer.Commit();
        }));
        failure.ClearDoFail();
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            writer.AddDocument(doc);
            writer.Commit();
            writer.Dispose();
        }));
        AssertTrue(writer.IsDeleterClosed());
        dir.Dispose();
    }

    private sealed class AnonymousSuppressingConcurrentMergeScheduler : SuppressingConcurrentMergeScheduler
    {
        protected override bool IsOK(Exception th)
        {
            return th is ObjectDisposedException || (th is InvalidOperationException && th.GetMessage().Contains("this writer hit an unrecoverable error"));
        }
    }

    // Throws IOException during FieldsWriter.flushDocument and during DocumentsWriter.abort
    private class FailOnlyOnAbortOrFlush : MockDirectoryWrapper.Failure
    {
        private bool onlyOnce;
        public FailOnlyOnAbortOrFlush(bool onlyOnce)
        {
            this.onlyOnce = onlyOnce;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            // Since we throw exc during abort, eg when IW is
            // attempting to delete files, we will leave
            // leftovers:
            dir.SetAssertNoUnrefencedFilesOnClose(false);
            if (doFail)
            {
                if (CallStackContainsAnyOf("abort", "finishDocument") && false == CallStackContainsAnyOf("merge", "close"))
                {
                    if (onlyOnce)
                    {
                        doFail = false;
                    }

                    // System.out.println(Thread.currentThread().getName() + ": now fail");
                    // new Throwable().printStackTrace(System.out);
                    throw new System.IO.IOException("now failing on purpose");
                }
            }
        }
    }

    // LUCENE-1130: make sure initial IOException, and then 2nd
    // IOException during rollback(), is OK:
    public virtual void TestIOExceptionDuringAbort()
    {
        _testSingleThreadFailure(new FailOnlyOnAbortOrFlush(false));
    }

    // LUCENE-1130: make sure initial IOException, and then 2nd
    // IOException during rollback(), is OK:
    public virtual void TestIOExceptionDuringAbortOnlyOnce()
    {
        _testSingleThreadFailure(new FailOnlyOnAbortOrFlush(true));
    }

    // LUCENE-1130: make sure initial IOException, and then 2nd
    // IOException during rollback(), with multiple threads, is OK:
    public virtual void TestIOExceptionDuringAbortWithThreads()
    {
        _testMultipleThreadsFailure(new FailOnlyOnAbortOrFlush(false));
    }

    // LUCENE-1130: make sure initial IOException, and then 2nd
    // IOException during rollback(), with multiple threads, is OK:
    public virtual void TestIOExceptionDuringAbortWithThreadsOnlyOnce()
    {
        _testMultipleThreadsFailure(new FailOnlyOnAbortOrFlush(true));
    }

    // Throws IOException during DocumentsWriter.writeSegment
    private class FailOnlyInWriteSegment : MockDirectoryWrapper.Failure
    {
        private bool onlyOnce;
        public FailOnlyInWriteSegment(bool onlyOnce)
        {
            this.onlyOnce = onlyOnce;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail)
            {
                if (CallStackContains(typeof(IndexingChain), "flush"))
                {
                    if (onlyOnce)
                        doFail = false;
                    // System.out.println(Thread.currentThread().getName() + ": NOW FAIL: onlyOnce=" +
                    // onlyOnce);
                    // new Throwable().printStackTrace(System.out);
                    throw new System.IO.IOException("now failing on purpose");
                }
            }
        }
    }

    // LUCENE-1130: test IOException in writeSegment
    public virtual void TestIOExceptionDuringWriteSegment()
    {
        _testSingleThreadFailure(new FailOnlyInWriteSegment(false));
    }

    // LUCENE-1130: test IOException in writeSegment
    public virtual void TestIOExceptionDuringWriteSegmentOnlyOnce()
    {
        _testSingleThreadFailure(new FailOnlyInWriteSegment(true));
    }

    // LUCENE-1130: test IOException in writeSegment, with threads
    public virtual void TestIOExceptionDuringWriteSegmentWithThreads()
    {
        _testMultipleThreadsFailure(new FailOnlyInWriteSegment(false));
    }

    // LUCENE-1130: test IOException in writeSegment, with threads
    public virtual void TestIOExceptionDuringWriteSegmentWithThreadsOnlyOnce()
    {
        _testMultipleThreadsFailure(new FailOnlyInWriteSegment(true));
    }

    //  LUCENE-3365: Test adding two documents with the same field from two different IndexWriters
    //  that we attempt to open at the same time.  As long as the first IndexWriter completes
    //  and closes before the second IndexWriter time's out trying to get the Lock,
    //  we should see both documents
    public virtual void TestOpenTwoIndexWritersOnDifferentThreads()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            CyclicBarrier syncStart = new CyclicBarrier(2);
            DelayedIndexAndCloseRunnable thread1 = new DelayedIndexAndCloseRunnable(dir, syncStart);
            DelayedIndexAndCloseRunnable thread2 = new DelayedIndexAndCloseRunnable(dir, syncStart);
            thread1.Start();
            thread2.Start();
            thread1.Join();
            thread2.Join();
            if (thread1.failure is LockObtainFailedException || thread2.failure is LockObtainFailedException)
            {
                // We only care about the situation when the two writers succeeded.
                return;
            }

            AssertFalse("Failed due to: " + thread1.failure, thread1.failed);
            AssertFalse("Failed due to: " + thread2.failure, thread2.failed);
            // now verify that we have two documents in the index
            IndexReader reader = DirectoryReader.Open(dir);
            AssertEquals("IndexReader should have one document per thread running", 2, reader.NumDocs());
            reader.Dispose();
        }
    }

    internal class DelayedIndexAndCloseRunnable : ThreadWrapper
    {
        private readonly Org.Apache.Lucene.Store.Directory dir;
        internal bool failed = false;
        internal Exception failure = null;
        private CyclicBarrier syncStart;
        public DelayedIndexAndCloseRunnable(Org.Apache.Lucene.Store.Directory dir, CyclicBarrier syncStart)
        {
            this.dir = dir;
            this.syncStart = syncStart;
        }

        public virtual void Run()
        {
            try
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                Org.Apache.Lucene.Document.Field field = NewTextField("field", "testData", Field.Store.YES);
                doc.Add(field);
                syncStart.Await();
                Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
                writer.AddDocument(doc);
                writer.Dispose();
            }
            catch (Exception e)
            {
                failed = true;
                failure = e;
            }
        }
    }

    // LUCENE-4147
    public virtual void TestRollbackAndCommitWithThreads()
    {
        BaseDirectoryWrapper d = NewDirectory();
        int threadCount = TestUtil.NextInt(Random(), 2, 6);
        AtomicReference<Org.Apache.Lucene.Index.IndexWriter> writerRef = new AtomicReference();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        writerRef.Set(new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(analyzer)));
        // Make initial commit so the test doesn't trip "corrupt first commit" when virus checker
        // refuses to delete partial segments_N file:
        writerRef.Get().Commit();
        LineFileDocs docs = new LineFileDocs(Random());
        ThreadWrapper[] threads = new ThreadWrapper[threadCount];
        int iters = AtLeast(100);
        AtomicBoolean failed = new AtomicBoolean();
        Org.Apache.Lucene.Store.Lock rollbackLock = new ReentrantLock();
        Org.Apache.Lucene.Store.Lock commitLock = new ReentrantLock();
        for (int threadID = 0; threadID < threadCount; threadID++)
        {
            threads[threadID] = new AnonymousThreadWrapper(iters, failed, rollbackLock, writerRef, d, commitLock, docs);
            threads[threadID].Start();
        }

        for (int threadID = 0; threadID < threadCount; threadID++)
        {
            threads[threadID].Join();
        }

        AssertTrue(!failed.Get());
        writerRef.Get().Dispose();
        d.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            for (int iter = 0; iter < iters && !failed.Get(); iter++)
            {
                // final int x = random().nextInt(5);
                int x = Random().NextInt(3);
                try
                {
                    switch (x)
                    {
                        case 0:
                            rollbackLock.Lock();
                            if (VERBOSE)
                            {
                                System.@out.Println("\nTEST: " + Thread.CurrentThread().GetName() + ": now rollback");
                            }

                            try
                            {
                                writerRef.Get().Rollback();
                                if (VERBOSE)
                                {
                                    System.@out.Println("TEST: " + Thread.CurrentThread().GetName() + ": rollback done; now open new writer");
                                }

                                writerRef.Set(new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random()))));
                            }
                            finally
                            {
                                rollbackLock.Unlock();
                            }

                            break;
                        case 1:
                            commitLock.Lock();
                            if (VERBOSE)
                            {
                                System.@out.Println("\nTEST: " + Thread.CurrentThread().GetName() + ": now commit");
                            }

                            try
                            {
                                if (Random().NextBoolean())
                                {
                                    writerRef.Get().PrepareCommit();
                                }

                                writerRef.Get().Commit();
                            }
                            catch (ObjectDisposedException ace)
                            {
                            }
                            catch (NullReferenceException ace)
                            {
                            }
                            finally
                            {
                                commitLock.Unlock();
                            }

                            break;
                        case 2:
                            if (VERBOSE)
                            {
                                System.@out.Println("\nTEST: " + Thread.CurrentThread().GetName() + ": now add");
                            }

                            try
                            {
                                writerRef.Get().AddDocument(docs.NextDoc());
                            }
                            catch (ObjectDisposedException ace)
                            {
                            }
                            catch (NullReferenceException ace)
                            {
                            }
                            catch (InvalidOperationException ace)
                            {
                            }

                            break;
                    }
                }
                catch (Exception t)
                {
                    failed.Set(true);
                    throw new Exception(t);
                }
            }
        }

        private readonly int iters;
        private readonly AtomicBoolean failed;
        private readonly Org.Apache.Lucene.Store.Lock rollbackLock;
        private readonly AtomicReference<Org.Apache.Lucene.Index.IndexWriter> writerRef;
        private readonly BaseDirectoryWrapper d;
        private readonly Org.Apache.Lucene.Store.Lock commitLock;
        private readonly LineFileDocs docs;
        public AnonymousThreadWrapper(int iters, AtomicBoolean failed, Org.Apache.Lucene.Store.Lock rollbackLock, AtomicReference<Org.Apache.Lucene.Index.IndexWriter> writerRef, BaseDirectoryWrapper d, Org.Apache.Lucene.Store.Lock commitLock, LineFileDocs docs)
        {
            this.iters = iters;
            this.failed = failed;
            this.rollbackLock = rollbackLock;
            this.writerRef = writerRef;
            this.d = d;
            this.commitLock = commitLock;
            this.docs = docs;
        }
    }

    public virtual void TestUpdateSingleDocWithThreads()
    {
        StressUpdateSingleDocWithThreads(false, Rarely());
    }

    public virtual void TestSoftUpdateSingleDocWithThreads()
    {
        StressUpdateSingleDocWithThreads(true, Rarely());
    }

    public virtual void StressUpdateSingleDocWithThreads(bool useSoftDeletes, bool forceMerge)
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMaxBufferedDocs(-1).SetRAMBufferSizeMB(0.00001), useSoftDeletes))
        {
            int numThreads = TEST_NIGHTLY ? 3 + Random().NextInt(3) : 3;
            ThreadWrapper[] threads = new ThreadWrapper[numThreads];
            AtomicInt32 done = new AtomicInt32(0);
            CyclicBarrier barrier = new CyclicBarrier(threads.Length + 1);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "1", Field.Store.NO));
            writer.UpdateDocument(new Term("id", "1"), doc);
            int itersPerThread = 100 + Random().NextInt(2000);
            for (int i = 0; i < threads.Length; i++)
            {
                threads[i] = new ThreadWrapper((() =>
                {
                    try
                    {
                        barrier.Await();
                        for (int iters = 0; iters < itersPerThread; iters++)
                        {
                            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                            d.Add(new StringField("id", "1", Field.Store.NO));
                            writer.UpdateDocument(new Term("id", "1"), d);
                        }
                    }
                    catch (Exception e)
                    {
                        throw new InvalidOperationException(e);
                    }
                    finally
                    {
                        done.IncrementAndGet();
                    }
                }));
                threads[i].Start();
            }

            Org.Apache.Lucene.Index.DirectoryReader open = DirectoryReader.Open(writer.w);
            AssertEquals(open.NumDocs(), 1);
            barrier.Await();
            try
            {
                do
                {
                    if (forceMerge && Random().NextBoolean())
                    {
                        writer.ForceMerge(1);
                    }

                    Org.Apache.Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(open);
                    if (newReader != null)
                    {
                        open.Dispose();
                        open = newReader;
                    }

                    AssertEquals(open.NumDocs(), 1);
                }
                while (done.Get() < threads.Length);
            }
            finally
            {
                open.Dispose();
                for (int i = 0; i < threads.Length; i++)
                {
                    threads[i].Join();
                }
            }
        }
    }
}