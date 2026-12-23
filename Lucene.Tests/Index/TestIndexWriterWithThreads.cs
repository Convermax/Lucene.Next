using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Mockfile;
using Lucene.Tests.Store;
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

namespace Lucene.Index;
[LuceneTestCase.SuppressCodecs("SimpleText")]
[HandleLimitFS.MaxOpenHandlesAttribute(limit: HandleLimitFS.MaxOpenHandlesAttribute.MAX_OPEN_FILES * 4)]
public class TestIndexWriterWithThreads : LuceneTestCase
{
    // Used by test cases below
    private class IndexerThread : ThreadWrapper
    {
        private readonly CyclicBarrier syncStart;
        internal Exception error;
        internal Lucene.Index.IndexWriter writer;
        internal bool noErrors;
        internal volatile int addCount;
        public IndexerThread(Lucene.Index.IndexWriter writer, bool noErrors, CyclicBarrier syncStart)
        {
            this.writer = writer;
            this.noErrors = noErrors;
            this.syncStart = syncStart;
        }

        public override void Run()
        {
            try
            {
                syncStart.Await();
            }
            catch (BrokenBarrierException e)
            {
                error = e;
                throw new Exception(nameof(BrokenBarrierException), e);
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                error = e;
                throw new Exception(nameof(System.Threading.ThreadInterruptedException), e);
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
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
                        DummySystem.@out.Println("TEST: expected exc:");
                        ioe.PrintStackTrace(DummySystem.@out);
                    }

                    if (ioe.GetMessage().StartsWith("fake disk full at") || ioe.GetMessage().Equals("now failing on purpose"))
                    {
                        if (ThreadWrapper.Create(Thread.CurrentThread).IsInterrupted)
                        {
                            throw new Lucene.Util.ThreadInterruptedException(new System.Threading.ThreadInterruptedException());
                        }

                        if (fullCount++ >= 5)
                            break;
                    }
                    else
                    {
                        if (noErrors)
                        {
                            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": ERROR: unexpected IOException:");
                            ioe.PrintStackTrace(DummySystem.@out);
                            error = ioe;
                        }

                        break;
                    }
                }
                catch (InvalidOperationException _)
                {
                    // OK: abort closes the writer
                    break;
                }
                catch (Exception t)
                {
                    if (noErrors)
                    {
                        DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": ERROR: unexpected Throwable:");
                        t.PrintStackTrace(DummySystem.@out);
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
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            MockDirectoryWrapper dir = NewMockDirectory();
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(4)).SetCommitOnClose(false));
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
            catch (ObjectDisposedException _)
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
    public virtual void TestCloseWithThreads()
    {
        int NUM_THREADS = 3;
        int numIterations = TEST_NIGHTLY ? 7 : 3;
        for (int iter = 0; iter < numIterations; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            using (Lucene.Store.Directory dir = NewDirectory())
            {
                IndexerThread[] threads = new IndexerThread[NUM_THREADS];
                using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(4)).SetCommitOnClose(false)))
                {
                    ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
                    CyclicBarrier syncStart = new CyclicBarrier(NUM_THREADS + 1);
                    for (int i = 0; i < NUM_THREADS; i++)
                    {
                        threads[i] = new IndexerThread(writer, false, syncStart);
                        threads[i].Start();
                    }

                    syncStart.Await();
                    // wait for at least this many documents to be added, then resume.
                    int minDocsAdded = RandomizedTest.RandomIntBetween(1, 50);
                    while (true)
                    {
                        // intentional, spin loop instead of wall-clock wait.
                        Thread.Yield();
                        int docsAdded = 0;
                        for (int i = 0; i < NUM_THREADS; i++)
                        {
                            docsAdded += threads[i].addCount;
                            if (!threads[i].IsAlive())
                            {
                                Fail("thread failed before indexing a single document: " + threads[i]);
                            }
                        }

                        if (docsAdded > minDocsAdded)
                        {
                            break;
                        }
                    }

                    // now commit and then close the index writer, while background threads still keep
                    // adding documents.
                    writer.Commit();
                }

                // Make sure threads that are adding docs are not hung.
                for (int i = 0; i < NUM_THREADS; i++)
                {
                    // Without fix for LUCENE-1130: one of the threads will hang
                    if (threads[i] != null)
                    {
                        threads[i].Join();
                    }
                }

                // Quick test to make sure index is not corrupt.
                using (IndexReader reader = DirectoryReader.Open(dir))
                {
                    PostingsEnum tdocs = TestUtil.Docs(Random(), reader, "field", new BytesRef("aaa"), null, 0);
                    int count = 0;
                    while (tdocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        count++;
                    }

                    AssertTrue(count > 0);
                }
            }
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
                DummySystem.@out.Println("TEST: iter=" + iter);
            }

            MockDirectoryWrapper dir = NewMockDirectory();
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(4)).SetCommitOnClose(false));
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
            catch (ObjectDisposedException _)
            {
                // OK: abort closes the writer
                AssertTrue(writer.IsDeleterClosed());
            }
            catch (System.IO.IOException _)
            {
                writer.Rollback();
                failure.ClearDoFail();
            }
            finally
            {
                writer.Dispose();
            }

            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: success=" + success);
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
                        Fields? dummy = termVectors[j];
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
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergeScheduler(new ConcurrentMergeScheduler()).SetCommitOnClose(false);
        if (iwc.GetMergeScheduler() is ConcurrentMergeScheduler)
        {
            iwc.SetMergeScheduler(new AnonymousSuppressingConcurrentMergeScheduler());
        }

        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        doc.Add(NewField("field", "aaa bbb ccc ddd eee fff ggg hhh iii jjj", customType));
        for (int i = 0; i < 6; i++)
            writer.AddDocument(doc);
        dir.FailOn(failure);
        failure.SetDoFail();
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            writer.AddDocument(doc);
            writer.AddDocument(doc);
            writer.Commit();
        }));
        failure.ClearDoFail();
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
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
                if (CallStackContainsAnyOf("Abort", "FinishDocument") && false == CallStackContainsAnyOf("Merge", "Close", "Dispose"))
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
                if (CallStackContains(typeof(IndexingChain), "Flush"))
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
        using (Lucene.Store.Directory dir = NewDirectory())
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
        private readonly Lucene.Store.Directory dir;
        internal bool failed = false;
        internal Exception failure = null;
        private CyclicBarrier syncStart;
        public DelayedIndexAndCloseRunnable(Lucene.Store.Directory dir, CyclicBarrier syncStart)
        {
            this.dir = dir;
            this.syncStart = syncStart;
        }

        public override void Run()
        {
            try
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                Lucene.Document.Field field = NewTextField("field", "testData", Field.Store.YES);
                doc.Add(field);
                syncStart.Await();
                Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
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
        AtomicReference<Lucene.Index.IndexWriter> writerRef = new AtomicReference<IndexWriter>();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        writerRef.Set(new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(analyzer)));
        // Make initial commit so the test doesn't trip "corrupt first commit" when virus checker
        // refuses to delete partial segments_N file:
        writerRef.Get().Commit();
        LineFileDocs docs = new LineFileDocs(Random());
        ThreadWrapper[] threads = new ThreadWrapper[threadCount];
        int iters = AtLeast(25);
        AtomicBoolean failed = new AtomicBoolean();
        System.Threading.Lock rollbackLock = new System.Threading.Lock();
        System.Threading.Lock commitLock = new System.Threading.Lock();
        for (int threadID = 0; threadID < threadCount; threadID++)
        {
            threads[threadID] = new AnonymousThreadWrapper(iters, failed, rollbackLock, writerRef, d, commitLock, docs);
            threads[threadID].Start();
        }

        foreach (var t in threads)
        {
            t.Join();
        }

        AssertTrue(!failed.Get());
        writerRef.Get().Dispose();
        d.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            for (int iter = 0; iter < iters && !failed.Get(); iter++)
            {
                int x = Random().NextInt(3);
                try
                {
                    switch (x)
                    {
                        case 0:
                            rollbackLock.Lock();
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println("\nTEST: " + Thread.CurrentThread.GetName() + ": now rollback");
                            }

                            try
                            {
                                writerRef.Get().Rollback();
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": rollback done; now open new writer");
                                }

                                writerRef.Set(new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random()))));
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
                                DummySystem.@out.Println("\nTEST: " + Thread.CurrentThread.GetName() + ": now commit");
                            }

                            try
                            {
                                if (Random().NextBoolean())
                                {
                                    writerRef.Get().PrepareCommit();
                                }

                                writerRef.Get().Commit();
                            }
                            catch (ObjectDisposedException _)
                            {
                            }
                            catch (NullReferenceException _)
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
                                DummySystem.@out.Println("\nTEST: " + Thread.CurrentThread.GetName() + ": now add");
                            }

                            try
                            {
                                writerRef.Get().AddDocument(docs.NextDoc());
                            }
                            catch (ObjectDisposedException _)
                            {
                            }
                            catch (NullReferenceException _)
                            {
                            }
                            catch (InvalidOperationException _)
                            {
                            }

                            break;
                    }
                }
                catch (Exception t)
                {
                    failed.Set(true);
                    throw new Exception(nameof(Exception), t);
                }
            }
        }

        private readonly int iters;
        private readonly AtomicBoolean failed;
        private readonly System.Threading.Lock rollbackLock;
        private readonly AtomicReference<Lucene.Index.IndexWriter> writerRef;
        private readonly BaseDirectoryWrapper d;
        private readonly System.Threading.Lock commitLock;
        private readonly LineFileDocs docs;
        public AnonymousThreadWrapper(int iters, AtomicBoolean failed, System.Threading.Lock rollbackLock, AtomicReference<Lucene.Index.IndexWriter> writerRef, BaseDirectoryWrapper d, System.Threading.Lock commitLock, LineFileDocs docs)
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
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMaxBufferedDocs(-1).SetRAMBufferSizeMB(0.00001), useSoftDeletes))
        {
            int numThreads = TEST_NIGHTLY ? 3 + Random().NextInt(3) : 3;
            ThreadWrapper[] threads = new ThreadWrapper[numThreads];
            AtomicInt32 done = new AtomicInt32(0);
            CyclicBarrier barrier = new CyclicBarrier(threads.Length + 1);
            Lucene.Document.Document doc = new Lucene.Document.Document();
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
                            Lucene.Document.Document d = new Lucene.Document.Document();
                            d.Add(new StringField("id", "1", Field.Store.NO));
                            writer.UpdateDocument(new Term("id", "1"), d);
                        }
                    }
                    catch (Exception e)
                    {
                        throw new InvalidOperationException(nameof(Exception), e);
                    }
                    finally
                    {
                        done.IncrementAndGet();
                    }
                }));
                threads[i].Start();
            }

            Lucene.Index.DirectoryReader open = DirectoryReader.Open(writer.w);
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

                    Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(open);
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