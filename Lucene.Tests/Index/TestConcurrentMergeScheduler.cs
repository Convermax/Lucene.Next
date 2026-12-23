using Lucene.Codecs;
using Lucene.Document;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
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
using ConcurrentCollections;

namespace Lucene.Index;
public class TestConcurrentMergeScheduler : LuceneTestCase
{
    private class FailOnlyOnFlush : MockDirectoryWrapper.Failure
    {
        public FailOnlyOnFlush(TestConcurrentMergeScheduler pclass)
        {
            this.pclass = pclass;
        }
        internal bool doFail;
        internal bool hitExc;
        public override void SetDoFail()
        {
            this.doFail = true;
            hitExc = false;
        }

        public override void ClearDoFail()
        {
            this.doFail = false;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail && this.pclass.IsTestThread())
            {
                if (CallStackContainsAnyOf("Flush") && false == CallStackContainsAnyOf("Dispose") && Random().NextBoolean())
                {
                    hitExc = true;
                    throw new System.IO.IOException(Thread.CurrentThread.GetName() + ": now failing during flush");
                }
            }
        }

        private readonly TestConcurrentMergeScheduler pclass;
    }

    // Make sure running BG merges still work fine even when
    // we are hitting exceptions during flushing.
    public virtual void TestFlushExceptions()
    {
        MockDirectoryWrapper directory = NewMockDirectory();
        FailOnlyOnFlush failure = new FailOnlyOnFlush(this);
        directory.FailOn(failure);
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2);
        if (iwc.GetMergeScheduler() is ConcurrentMergeScheduler)
        {
            iwc.SetMergeScheduler(new AnonymousSuppressingConcurrentMergeScheduler());
        }

        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field idField = NewStringField("id", "", Field.Store.YES);
        KnnFloatVectorField knnField = new KnnFloatVectorField("knn", new float[] { 0.0F, 0.0F });
        doc.Add(idField);
        // Add knn float vectors to test parallel merge
        doc.Add(knnField);
            for (int i = 0; i < 10; i++)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: iter=" + i);
                }

                for (int j = 0; j < 20; j++)
                {
                    idField.SetStringValue(Convert.ToString(i * 20 + j));
                    knnField.SetVectorValue(new float[] { Random().NextFloat(), Random().NextFloat() });
                    writer.AddDocument(doc);
                }

                // must cycle here because sometimes the merge flushes
                // the doc we just added and so there's nothing to
                // flush, and we don't hit the exception
                while (true)
                {
                    writer.AddDocument(doc);
                    failure.SetDoFail();
                    try
                    {
                        writer.Flush(true, true);
                        if (failure.hitExc)
                        {
                            Fail("failed to hit IOException");
                        }
                    }
                    catch (System.IO.IOException ioe)
                    {
                        if (VERBOSE)
                        {
                            ioe.PrintStackTrace(DummySystem.@out);
                        }

                        failure.ClearDoFail();
                        // make sure we are closed or closing - if we are unlucky a merge does
                        // the actual closing for us. this is rare but might happen since the
                        // tragicEvent is checked by IFD and that might throw during a merge
                        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () => writer.EnsureOpen());
                        // Abort should have closed the deleter:
                        AssertTrue(writer.IsDeleterClosed());
                        // now wait for the close to actually happen if a merge thread did the
                        writer.Dispose();
                        // close.
                        goto breakOuter;
                    }
                }
            }

        breakOuter:;
        AssertFalse(DirectoryReader.IndexExists(directory));
        directory.Dispose();
    }

    private sealed class AnonymousSuppressingConcurrentMergeScheduler : SuppressingConcurrentMergeScheduler
    {
        protected override bool IsOK(Exception th)
        {
            return th is ObjectDisposedException || (th is InvalidOperationException && th.GetMessage().Contains("this writer hit an unrecoverable error"));
        }

        public // override here to ensure even tiny merges get the parallel executor
 override Executor GetIntraMergeExecutor(MergePolicy.OneMerge merge)
        {
            if (Asserts.Enabled && !(intraMergeExecutor != null))
                throw new InvalidOperationException("intraMergeExecutor is not initialized");
            return intraMergeExecutor;
        }
    }

    // Test that deletes committed after a merge started and
    // before it finishes, are correctly merged back:
    public virtual void TestDeleteMerging()
    {
        Lucene.Store.Directory directory = NewDirectory();
        LogDocMergePolicy mp = new LogDocMergePolicy();
        // Force degenerate merging so we can get a mix of
        // merging of segments with and without deletes at the
        // start:
        mp.SetMinMergeDocs(1000);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(mp));
        TestUtil.ReduceOpenFiles(writer);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field idField = NewStringField("id", "", Field.Store.YES);
        doc.Add(idField);
        for (int i = 0; i < 10; i++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: cycle");
            }

            for (int j = 0; j < 100; j++)
            {
                idField.SetStringValue(Convert.ToString(i * 100 + j));
                writer.AddDocument(doc);
            }

            int delID = i;
            while (delID < 100 * (1 + i))
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: del " + delID);
                }

                writer.DeleteDocuments(new Term("id", "" + delID));
                delID += 10;
            }

            writer.Commit();
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(directory);
        // Verify that we did not lose any deletes...
        AssertEquals(450, reader.NumDocs());
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestNoExtraFiles()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
        for (int iter = 0; iter < 7; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: iter=" + iter);
            }

            for (int j = 0; j < 21; j++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField("content", "a b c", Field.Store.NO));
                writer.AddDocument(doc);
            }

            writer.Dispose();
            TestIndexWriter.AssertNoUnreferencedFiles(directory, "testNoExtraFiles");
            // Reopen
            writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(2));
        }

        writer.Dispose();
        directory.Dispose();
    }

    public virtual void TestNoWaitClose()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field idField = NewStringField("id", "", Field.Store.YES);
        KnnFloatVectorField knnField = new KnnFloatVectorField("knn", new float[] { 0.0F, 0.0F });
        doc.Add(idField);
        doc.Add(knnField);
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(100)).SetCommitOnClose(false);
        if (iwc.GetMergeScheduler() is ConcurrentMergeScheduler)
        {
            iwc.SetMergeScheduler(new AnonymousConcurrentMergeScheduler());
        }

        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, iwc);
        int numIters = TEST_NIGHTLY ? 10 : 3;
        for (int iter = 0; iter < numIters; iter++)
        {
            for (int j = 0; j < 201; j++)
            {
                idField.SetStringValue(Convert.ToString(iter * 201 + j));
                knnField.SetVectorValue(new float[] { Random().NextFloat(), Random().NextFloat() });
                writer.AddDocument(doc);
            }

            int delID = iter * 201;
            for (int j = 0; j < 20; j++)
            {
                writer.DeleteDocuments(new Term("id", Convert.ToString(delID)));
                delID += 5;
            }

            // Force a bunch of merge threads to kick off so we
            // stress out aborting them on close:
            ((LogMergePolicy)(writer.GetConfig().GetMergePolicy())).SetMergeFactor(3);
            writer.AddDocument(doc);
            try
            {
                writer.Commit();
            }
            finally
            {
                writer.Dispose();
            }

            IndexReader reader = DirectoryReader.Open(directory);
            AssertEquals((1 + iter) * 182, reader.NumDocs());
            reader.Dispose();
            // Reopen
            writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMergePolicy(NewLogMergePolicy(100)).SetMaxBufferedDocs(2).SetCommitOnClose(false));
        }

        writer.Dispose();
        directory.Dispose();
    }

    private sealed class AnonymousConcurrentMergeScheduler : ConcurrentMergeScheduler
    {
        public // override here to ensure even tiny merges get the parallel executor
 override Executor GetIntraMergeExecutor(MergePolicy.OneMerge merge)
        {
            if (Asserts.Enabled && !(intraMergeExecutor != null))
                throw new InvalidOperationException("scaledExecutor is not initialized");
            return intraMergeExecutor;
        }
    }

    // LUCENE-4544
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestMaxMergeCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetCommitOnClose(false);
        int maxMergeCount = TestUtil.NextInt(Random(), 1, 5);
        int maxMergeThreads = TestUtil.NextInt(Random(), 1, maxMergeCount);
        CountDownLatch enoughMergesWaiting = new CountDownLatch(maxMergeCount);
        AtomicInt32 runningMergeCount = new AtomicInt32(0);
        AtomicBoolean failed = new AtomicBoolean();
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: maxMergeCount=" + maxMergeCount + " maxMergeThreads=" + maxMergeThreads);
        }

        ConcurrentMergeScheduler cms = new AnonymousConcurrentMergeScheduler1(runningMergeCount, enoughMergesWaiting, failed, maxMergeCount);
        cms.SetMaxMergesAndThreads(maxMergeCount, maxMergeThreads);
        iwc.SetMergeScheduler(cms);
        iwc.SetMaxBufferedDocs(2);
        TieredMergePolicy tmp = new TieredMergePolicy();
        iwc.SetMergePolicy(tmp);
        tmp.SetSegmentsPerTier(2);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewField("field", "field", TextField.TYPE_NOT_STORED));
        while (enoughMergesWaiting.GetCount() != 0 && !failed.Get())
        {
            for (int i = 0; i < 10; i++)
            {
                w.AddDocument(doc);
            }
        }

        try
        {
            w.Commit();
        }
        finally
        {
            w.Dispose();
        }

        dir.Dispose();
    }

    private sealed class AnonymousConcurrentMergeScheduler1 : ConcurrentMergeScheduler
    {
        [SuppressForbidden(reason: "Thread sleep")]
        protected override void DoMerge(MergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            try
            {
                // Stall all incoming merges until we see
                // maxMergeCount:
                int count = runningMergeCount.IncrementAndGet();
                try
                {
                    AssertTrue("count=" + count + " vs maxMergeCount=" + maxMergeCount, count <= maxMergeCount);
                    enoughMergesWaiting.CountDown();
                    // Stall this merge until we see exactly
                    // maxMergeCount merges waiting
                    while (true)
                    {
                        if (enoughMergesWaiting.Await(10, TimeUnit.MILLISECONDS) || failed.Get())
                        {
                            break;
                        }
                    }

                    // Then sleep a bit to give a chance for the bug
                    // (too many pending merges) to appear:
                    Thread.Sleep(20);
                    base.DoMerge(mergeSource, merge);
                }
                finally
                {
                    runningMergeCount.DecrementAndGet();
                }
            }
            catch (Exception t)
            {
                failed.Set(true);
                mergeSource.OnMergeFinished(merge);
                throw new Exception(nameof(Exception), t);
            }
        }

        private readonly AtomicInt32 runningMergeCount;
        private readonly CountDownLatch enoughMergesWaiting;
        private readonly AtomicBoolean failed;
        private readonly int maxMergeCount;

        public AnonymousConcurrentMergeScheduler1(AtomicInt32 runningMergeCount, CountDownLatch enoughMergesWaiting, AtomicBoolean failed, int maxMergeCount)
        {
            this.runningMergeCount = runningMergeCount;
            this.enoughMergesWaiting = enoughMergesWaiting;
            this.failed = failed;
            this.maxMergeCount = maxMergeCount;
        }
    }

    public virtual void TestSmallMergesDonNotGetThreads()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(2);
        iwc.SetMergeScheduler(new AnonymousConcurrentMergeScheduler2());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "" + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousConcurrentMergeScheduler2 : ConcurrentMergeScheduler
    {
        protected override void DoMerge(MergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            AssertTrue(this.GetIntraMergeExecutor(merge) is SameThreadExecutorService);
            base.DoMerge(mergeSource, merge);
        }
    }

    public virtual void TestIntraMergeThreadPoolIsLimitedByMaxThreads()
    {
        ConcurrentMergeScheduler mergeScheduler = new ConcurrentMergeScheduler();
        MergeScheduler.MergeSource mergeSource = new AnonymousMergeSource();
        using (Lucene.Store.Directory dir = NewDirectory())
        using (mergeScheduler)
        {
            MergePolicy.OneMerge merge = new MergePolicy.OneMerge(ListUtils.Of(new SegmentCommitInfo(new Lucene.Index.SegmentInfo(dir, Util.Version.LATEST, null, "test", 0, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), null), 0, 0, 0, 0, 0, new byte[16])));
            mergeScheduler.Initialize(InfoStream.NO_OUTPUT, dir);
            mergeScheduler.SetMaxMergesAndThreads(6, 6);
            Executor executor = mergeScheduler.intraMergeExecutor;
            AtomicInt32 threadsExecutedOnPool = new AtomicInt32();
            AtomicInt32 threadsExecutedOnSelf = new AtomicInt32();
            CountDownLatch latch = new CountDownLatch(1);
            int totalThreads = 4;
            for (int i = 0; i < totalThreads; i++)
            {
                mergeScheduler.mergeThreads.Add(new AnonymousMergeThread(mergeScheduler, mergeSource, merge, executor, threadsExecutedOnSelf, threadsExecutedOnPool, latch));
            }

            foreach (ConcurrentMergeScheduler.MergeThread thread in mergeScheduler.mergeThreads)
            {
                thread.Start();
            }

            while (threadsExecutedOnSelf.Get() + threadsExecutedOnPool.Get() < totalThreads)
            {
                Thread.Yield();
            }

            latch.CountDown();
            mergeScheduler.Sync();
            AssertEquals(3, threadsExecutedOnSelf.Get());
            AssertEquals(1, threadsExecutedOnPool.Get());
        }
    }

    private sealed class AnonymousMergeSource : ConcurrentMergeScheduler.MergeSource
    {
        public MergePolicy.OneMerge GetNextMerge()
        {
            Fail("should not be called");
            return null;
        }

        public void OnMergeFinished(MergePolicy.OneMerge merge)
        {
            Fail("should not be called");
        }

        public bool HasPendingMerges()
        {
            Fail("should not be called");
            return false;
        }

        public void Merge(MergePolicy.OneMerge merge)
        {
            Fail("should not be called");
        }
    }

    private sealed class AnonymousMergeThread : ConcurrentMergeScheduler.MergeThread
    {
        private readonly Executor executor;
        private readonly AtomicInt32 threadsExecutedOnSelf;
        private readonly AtomicInt32 threadsExecutedOnPool;
        private readonly CountDownLatch latch;

        public AnonymousMergeThread(ConcurrentMergeScheduler pclass, ConcurrentMergeScheduler.MergeSource mergeSource, MergePolicy.OneMerge merge, Executor executor, AtomicInt32 threadsExecutedOnSelf, AtomicInt32 threadsExecutedOnPool, CountDownLatch latch) : base(pclass, mergeSource, merge)
        {
            this.executor = executor;
            this.threadsExecutedOnSelf = threadsExecutedOnSelf;
            this.threadsExecutedOnPool = threadsExecutedOnPool;
            this.latch = latch;
        }

        public override void Run()
        {
            executor.Execute((() =>
            {
                if (Thread.CurrentThread == this)
                {
                    threadsExecutedOnSelf.IncrementAndGet();
                }
                else
                {
                    threadsExecutedOnPool.IncrementAndGet();
                }

                try
                {
                    latch.Await();
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    throw new Exception(nameof(System.Threading.ThreadInterruptedException), e);
                }
            }));
        }
    }

    private class TrackingCMS : ConcurrentMergeScheduler
    {
        internal long totMergedBytes;
        internal CountDownLatch atLeastOneMerge;
        public TrackingCMS(CountDownLatch atLeastOneMerge)
        {
            SetMaxMergesAndThreads(5, 5);
            this.atLeastOneMerge = atLeastOneMerge;
        }

        protected override void DoMerge(MergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            totMergedBytes += merge.TotalBytesSize();
            atLeastOneMerge.CountDown();
            base.DoMerge(mergeSource, merge);
        }
    }

    public virtual void TestTotalBytesSize()
    {
        Lucene.Store.Directory d = NewDirectory();
        if (d is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(d)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(5);
        CountDownLatch atLeastOneMerge = new CountDownLatch(1);
        iwc.SetMergeScheduler(new TrackingCMS(atLeastOneMerge));
        if (TestUtil.GetPostingsFormat("id").Equals("SimpleText"))
        {
            // no
            iwc.SetCodec(TestUtil.AlwaysPostingsFormat(TestUtil.GetDefaultPostingsFormat()));
        }

        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(d, iwc);
        for (int i = 0; i < 1000; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "" + i, Field.Store.NO));
            w.AddDocument(doc);
            if (Random().NextBoolean())
            {
                w.DeleteDocuments(new Term("id", "" + Random().NextInt(i + 1)));
            }
        }

        atLeastOneMerge.Await();
        AssertTrue(((TrackingCMS)(w.GetConfig().GetMergeScheduler())).totMergedBytes != 0);
        w.Dispose();
        d.Dispose();
    }

    public virtual void TestInvalidMaxMergeCountAndThreads()
    {
        ConcurrentMergeScheduler cms = new ConcurrentMergeScheduler();
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => cms.SetMaxMergesAndThreads(ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS, 3)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => cms.SetMaxMergesAndThreads(3, ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS)));
    }

    public virtual void TestLiveMaxMergeCount()
    {
        Lucene.Store.Directory d = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergePolicy(new AnonymousMergePolicy());
        iwc.SetMaxBufferedDocs(2);
        iwc.SetRAMBufferSizeMB(-1);
        AtomicInt32 maxRunningMergeCount = new AtomicInt32();
        ConcurrentMergeScheduler cms = new AnonymousConcurrentMergeScheduler3(maxRunningMergeCount);
        AssertEquals(ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS, cms.GetMaxMergeCount());
        AssertEquals(ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS, cms.GetMaxThreadCount());
        cms.SetMaxMergesAndThreads(5, 3);
        iwc.SetMergeScheduler(cms);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(d, iwc);
        // Makes 100 segments
        for (int i = 0; i < 200; i++)
        {
            w.AddDocument(new Lucene.Document.Document());
        }

        // No merges should have run so far, because TMP has high segmentsPerTier:
        AssertEquals(0, maxRunningMergeCount.Get());
        w.ForceMerge(1);
        // At most 5 merge threads should have launched at once:
        AssertTrue("maxRunningMergeCount=" + maxRunningMergeCount, maxRunningMergeCount.Get() <= 5);
        maxRunningMergeCount.Set(0);
        // Makes another 100 segments
        for (int i = 0; i < 200; i++)
        {
            w.AddDocument(new Lucene.Document.Document());
        }

        ((ConcurrentMergeScheduler)(w.GetConfig().GetMergeScheduler())).SetMaxMergesAndThreads(1, 1);
        w.ForceMerge(1);
        // At most 1 merge thread should have launched at once:
        AssertEquals(1, maxRunningMergeCount.Get());
        w.Dispose();
        d.Dispose();
    }

    private sealed class AnonymousMergePolicy : MergePolicy
    {
        public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            // no natural merges
            return null;
        }

        public override Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            // not needed
            return null;
        }

        public override Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
        {
            // The test is about testing that CMS bounds the number of merging threads, so we just
            // return many merges.
            Lucene.Index.MergePolicy.MergeSpecification spec = new Lucene.Index.MergePolicy.MergeSpecification();
            IList<SegmentCommitInfo> oneMerge = new List<SegmentCommitInfo>();
            foreach (SegmentCommitInfo sci in segmentsToMerge.KeySet())
            {
                oneMerge.Add(sci);
                if (oneMerge.Count >= 10)
                {
                    spec.Add(new Lucene.Index.MergePolicy.OneMerge(new List<SegmentCommitInfo>(oneMerge)));
                    oneMerge.Clear();
                }
            }

            return spec;
        }
    }

    private sealed class AnonymousConcurrentMergeScheduler3 : ConcurrentMergeScheduler
    {
        internal readonly AtomicInt32 runningMergeCount = new AtomicInt32();
        protected override void DoMerge(MergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            int count = runningMergeCount.IncrementAndGet();
            // evil?
            lock (this)
            {
                if (count > maxRunningMergeCount.Get())
                {
                    maxRunningMergeCount.Set(count);
                }
            }

            try
            {
                base.DoMerge(mergeSource, merge);
            }
            finally
            {
                runningMergeCount.DecrementAndGet();
            }
        }

        private readonly AtomicInt32 maxRunningMergeCount;
        public AnonymousConcurrentMergeScheduler3(AtomicInt32 maxRunningMergeCount)
        {
            this.maxRunningMergeCount = maxRunningMergeCount;
        }
    }

    // LUCENE-6063
    public virtual void TestMaybeStallCalled()
    {
        AtomicBoolean wasCalled = new AtomicBoolean();
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new LogByteSizeMergePolicy());
        iwc.SetMergeScheduler(new AnonymousConcurrentMergeScheduler4(wasCalled));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        w.AddDocument(new Lucene.Document.Document());
        w.Flush();
        w.AddDocument(new Lucene.Document.Document());
        w.ForceMerge(1);
        AssertTrue(wasCalled.Get());
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousConcurrentMergeScheduler4 : ConcurrentMergeScheduler
    {
        private AtomicBoolean wasCalled;

        public AnonymousConcurrentMergeScheduler4(AtomicBoolean wasCalled)
        {
            this.wasCalled = wasCalled;
        }

        protected override bool MaybeStall(MergeSource mergeSource)
        {
            wasCalled.Set(true);
            return true;
        }
    }

    // LUCENE-6094
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestHangDuringRollback()
    {
        Lucene.Store.Directory dir = NewMockDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(2);
        LogDocMergePolicy mp = new LogDocMergePolicy();
        iwc.SetMergePolicy(mp);
        mp.SetMergeFactor(2);
        CountDownLatch mergeStart = new CountDownLatch(1);
        CountDownLatch mergeFinish = new CountDownLatch(1);
        ConcurrentMergeScheduler cms = new AnonymousConcurrentMergeScheduler5(mergeStart, mergeFinish);
        cms.SetMaxMergesAndThreads(1, 1);
        iwc.SetMergeScheduler(cms);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        w.AddDocument(new Lucene.Document.Document());
        w.AddDocument(new Lucene.Document.Document());
        w.AddDocument(new Lucene.Document.Document());
        w.AddDocument(new Lucene.Document.Document());
        // flush + merge
        // Wait for merge to kick off
        mergeStart.Await();
        new AnonymousThreadWrapper(w, mergeFinish).Start();
        while (w.GetDocStats().numDocs != 8)
        {
            Thread.Sleep(10);
        }

        w.Rollback();
        dir.Dispose();
    }

    private sealed class AnonymousConcurrentMergeScheduler5 : ConcurrentMergeScheduler
    {
        protected override void DoMerge(MergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            mergeStart.CountDown();
            try
            {
                mergeFinish.Await();
            }
            catch (System.Threading.ThreadInterruptedException ie)
            {
                throw new Exception(nameof(System.Threading.ThreadInterruptedException), ie);
            }

            base.DoMerge(mergeSource, merge);
        }

        private readonly CountDownLatch mergeStart;
        private readonly CountDownLatch mergeFinish;
        public AnonymousConcurrentMergeScheduler5(CountDownLatch mergeStart, CountDownLatch mergeFinish)
        {
            this.mergeStart = mergeStart;
            this.mergeFinish = mergeFinish;
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                w.AddDocument(new Lucene.Document.Document());
                w.AddDocument(new Lucene.Document.Document());
                w.AddDocument(new Lucene.Document.Document());
                // W/o the fix for LUCENE-6094 we would hang forever here:
                w.AddDocument(new Lucene.Document.Document());
                // flush + merge
                // Now allow first merge to finish:
                mergeFinish.CountDown();
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }

        private readonly Lucene.Index.IndexWriter w;
        private readonly CountDownLatch mergeFinish;
        public AnonymousThreadWrapper(Lucene.Index.IndexWriter w, CountDownLatch mergeFinish)
        {
            this.w = w;
            this.mergeFinish = mergeFinish;
        }
    }

    // LUCENE-10118 : Verify the basic log output from MergeThreads
    public virtual void TestMergeThreadMessages()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        ICollection<ThreadWrapper> mergeThreadSet = new ConcurrentHashSet<ThreadWrapper>();
        ConcurrentMergeScheduler cms = new AnonymousConcurrentMergeScheduler6(mergeThreadSet);
        iwc.SetMergeScheduler(cms);
        IList<string> messages = Collections.SynchronizedList(new List<string>());
        iwc.SetInfoStream(new AnonymousInfoStream(messages));
        iwc.SetMaxBufferedDocs(2);
        LogMergePolicy lmp = NewLogMergePolicy();
        lmp.SetMergeFactor(2);
        lmp.SetTargetSearchConcurrency(1);
        iwc.SetMergePolicy(lmp);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new TextField("foo", new CannedTokenStream()));
        w.AddDocument(doc);
        w.AddDocument(new Lucene.Document.Document());
        // flush
        w.AddDocument(new Lucene.Document.Document());
        w.AddDocument(new Lucene.Document.Document());
        // flush + merge
        w.Dispose();
        dir.Dispose();
        AssertTrue(mergeThreadSet.Count > 0);
        foreach (ThreadWrapper t in mergeThreadSet)
        {
            t.Join();
        }

        foreach (ThreadWrapper t in mergeThreadSet)
        {
            string name = t.GetName();
            IList<string> threadMsgs = messages.Stream().Filter(((line) => line.StartsWith("merge thread " + name))).ToList();
            AssertTrue("Expected:·a·value·equal·to·or·greater·than·3,·got:" + threadMsgs.Count + ", threadMsgs=" + threadMsgs, threadMsgs.Count >= 3);
            AssertTrue(threadMsgs[0].StartsWith("merge thread " + name + " start"));
            AssertTrue(threadMsgs.Stream().AnyMatch(((line) => line.StartsWith("merge thread " + name + " merge segment"))));
            AssertTrue(threadMsgs[threadMsgs.Count - 1].StartsWith("merge thread " + name + " end"));
        }
    }

    private sealed class AnonymousConcurrentMergeScheduler6 : ConcurrentMergeScheduler
    {
        protected override MergeThread GetMergeThread(MergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            lock (this)
            {
                MergeThread newMergeThread = base.GetMergeThread(mergeSource, merge);
                mergeThreadSet.Add(newMergeThread);
                return newMergeThread;
            }
        }

        private readonly ICollection<ThreadWrapper> mergeThreadSet;
        public AnonymousConcurrentMergeScheduler6(ICollection<ThreadWrapper> mergeThreadSet)
        {
            this.mergeThreadSet = mergeThreadSet;
        }
    }

    private sealed class AnonymousInfoStream : InfoStream
    {
        private IList<string> messages;

        public AnonymousInfoStream(IList<string> messages)
        {
            this.messages = messages;
        }

        public override void Dispose()
        {
        }

        public override void Message(string component, string message)
        {
            if (component.Equals("MS"))
                messages.Add(message);
        }

        public override bool IsEnabled(string component)
        {
            return component.Equals("MS");
        }
    }

    public virtual void TestDynamicDefaults()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        ConcurrentMergeScheduler cms = new ConcurrentMergeScheduler();
        AssertEquals(ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS, cms.GetMaxMergeCount());
        AssertEquals(ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS, cms.GetMaxThreadCount());
        iwc.SetMergeScheduler(cms);
        iwc.SetMaxBufferedDocs(2);
        LogMergePolicy lmp = NewLogMergePolicy();
        lmp.SetMergeFactor(2);
        iwc.SetMergePolicy(lmp);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        w.AddDocument(new Lucene.Document.Document());
        w.AddDocument(new Lucene.Document.Document());
        w.AddDocument(new Lucene.Document.Document());
        w.AddDocument(new Lucene.Document.Document());
        // flush + merge
        // CMS should have now set true values:
        AssertTrue(cms.GetMaxMergeCount() != ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS);
        AssertTrue(cms.GetMaxThreadCount() != ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestResetToAutoDefault()
    {
        ConcurrentMergeScheduler cms = new ConcurrentMergeScheduler();
        AssertEquals(ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS, cms.GetMaxMergeCount());
        AssertEquals(ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS, cms.GetMaxThreadCount());
        cms.SetMaxMergesAndThreads(4, 3);
        AssertEquals(4, cms.GetMaxMergeCount());
        AssertEquals(3, cms.GetMaxThreadCount());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => cms.SetMaxMergesAndThreads(ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS, 4)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => cms.SetMaxMergesAndThreads(4, ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS)));
        cms.SetMaxMergesAndThreads(ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS, ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS);
        AssertEquals(ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS, cms.GetMaxMergeCount());
        AssertEquals(ConcurrentMergeScheduler.AUTO_DETECT_MERGES_AND_THREADS, cms.GetMaxThreadCount());
    }

    public virtual void TestSpinningDefaults()
    {
        ConcurrentMergeScheduler cms = new ConcurrentMergeScheduler();
        cms.SetDefaultMaxMergesAndThreads(true);
        AssertEquals(1, cms.GetMaxThreadCount());
        AssertEquals(6, cms.GetMaxMergeCount());
    }

    public virtual void TestAutoIOThrottleGetter()
    {
        ConcurrentMergeScheduler cms = new ConcurrentMergeScheduler();
        AssertFalse(cms.GetAutoIOThrottle());
        cms.EnableAutoIOThrottle();
        AssertTrue(cms.GetAutoIOThrottle());
        cms.DisableAutoIOThrottle();
        AssertFalse(cms.GetAutoIOThrottle());
    }

    public virtual void TestNonSpinningDefaults()
    {
        ConcurrentMergeScheduler cms = new ConcurrentMergeScheduler();
        cms.SetDefaultMaxMergesAndThreads(false);
        int threadCount = cms.GetMaxThreadCount();
        AssertTrue(threadCount >= 1);
        AssertTrue(threadCount <= 4);
        AssertEquals(5 + threadCount, cms.GetMaxMergeCount());
    }

    // LUCENE-6197
    public virtual void TestNoStallMergeThreads()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.INSTANCE);
        iwc.SetMaxBufferedDocs(2);
        // reduce open files
        iwc.SetUseCompoundFile(true);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        int numDocs = TEST_NIGHTLY ? 1000 : 100;
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("field", "" + i, Field.Store.YES));
            w.AddDocument(doc);
        }

        w.Dispose();
        iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        AtomicBoolean failed = new AtomicBoolean();
        ConcurrentMergeScheduler cms = new AnonymousConcurrentMergeScheduler7(failed);
        cms.EnableAutoIOThrottle();
        cms.SetMaxMergesAndThreads(2, 1);
        iwc.SetMergeScheduler(cms);
        iwc.SetMaxBufferedDocs(2);
        w = new Lucene.Index.IndexWriter(dir, iwc);
        w.ForceMerge(1);
        w.Dispose();
        dir.Dispose();
        AssertFalse(failed.Get());
    }

    private sealed class AnonymousConcurrentMergeScheduler7 : ConcurrentMergeScheduler
    {
        protected override void DoStall()
        {
            if (Thread.CurrentThread.GetName().StartsWith("Lucene Merge Thread"))
            {
                failed.Set(true);
            }

            base.DoStall();
        }

        private readonly AtomicBoolean failed;
        public AnonymousConcurrentMergeScheduler7(AtomicBoolean failed)
        {
            this.failed = failed;
        }
    }

    // GITHUB#14971
    public virtual void TestMergeSchedulerClosedOnIndexWriterInitFailure()
    {
        AtomicBoolean closed = new AtomicBoolean(false);
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetOpenMode(OpenMode.APPEND);
        iwc.SetMergeScheduler(new AnonymousConcurrentMergeScheduler8(closed));
        // Opening with APPEND on an empty directory should fail with IndexNotFoundException,
        // which happens after mergeScheduler.initialize() has already created the CachedExecutor.
        ExpectThrows(typeof(IndexNotFoundException), (() => new Lucene.Index.IndexWriter(dir, iwc)));
        // Verify the merge scheduler was properly closed despite the init failure
        AssertTrue("MergeScheduler should be closed on IndexWriter init failure", closed.Get());
        dir.Dispose();
    }

    private sealed class AnonymousConcurrentMergeScheduler8 : ConcurrentMergeScheduler
    {
        private readonly AtomicBoolean closed;

        public AnonymousConcurrentMergeScheduler8(AtomicBoolean closed)
        {
            this.closed = closed;
        }

        public override void Dispose()
        {
            base.Dispose();
            closed.Set(true);
        }
    }

    /*
     * This test tries to produce 2 merges running concurrently with 2 segments per merge. While these
     * merges run we kick off a forceMerge that puts a pending merge in the queue but waits for things to happen.
     * While we do this we reduce maxMergeCount to 1. If concurrency in CMS is not right the forceMerge will wait forever
     * since none of the currently running merges picks up the pending merge. This test fails every time.
     */
    public virtual void TestChangeMaxMergeCountyWhileForceMerge()
    {
        int numIters = TEST_NIGHTLY ? 100 : 10;
        for (int iters = 0; iters < numIters; iters++)
        {
            LogDocMergePolicy mp = new LogDocMergePolicy();
            mp.SetMergeFactor(2);
            CountDownLatch forceMergeWaits = new CountDownLatch(1);
            CountDownLatch mergeThreadsStartAfterWait = new CountDownLatch(1);
            CountDownLatch mergeThreadsArrived = new CountDownLatch(2);
            InfoStream stream = new AnonymousInfoStream1(mergeThreadsArrived, mergeThreadsStartAfterWait, forceMergeWaits);
            using (Lucene.Store.Directory dir = NewDirectory())
            using (Lucene.Index.IndexWriter writer = new AnonymousLuceneIndexIndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(mp).SetInfoStream(stream)))
            {
                ThreadWrapper t = new ThreadWrapper((() =>
                {
                    try
                    {
                        writer.ForceMerge(1);
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new InvalidOperationException(nameof(IOException), e);
                    }
                }));
                ConcurrentMergeScheduler cms = (ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler());
                cms.SetMaxMergesAndThreads(2, 2);
                try
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Lucene.Document.Document document = new Lucene.Document.Document();
                        document.Add(new TextField("foo", "the quick brown fox jumps over the lazy dog", Field.Store.YES));
                        document.Add(new TextField("bar", RandomStrings.RandomRealisticUnicodeOfLength(Random(), 20), Field.Store.YES));
                        writer.AddDocument(document);
                        writer.Flush();
                    }

                    AssertEquals(writer.CloneSegmentInfos().ToString(), 4, writer.GetSegmentCount());
                    mergeThreadsArrived.Await();
                    t.Start();
                    forceMergeWaits.Await();
                    cms.SetMaxMergesAndThreads(1, 1);
                }
                finally
                {
                    mergeThreadsStartAfterWait.CountDown();
                }

                while (t.IsAlive())
                {
                    t.Join(10);
                    if (cms.MergeThreadCount() == 0 && writer.HasPendingMerges())
                    {
                        Fail("writer has pending merges but no CMS threads are running");
                    }
                }

                AssertEquals(1, writer.GetSegmentCount());
            }
        }
    }

    private sealed class AnonymousInfoStream1 : InfoStream
    {
        public override void Message(string component, string message)
        {
            if ("TP".Equals(component) && "mergeMiddleStart".Equals(message))
            {
                mergeThreadsArrived.CountDown();
                try
                {
                    mergeThreadsStartAfterWait.Await();
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    throw new InvalidOperationException(nameof(System.Threading.ThreadInterruptedException), e);
                }
            }
            else if ("TP".Equals(component) && "forceMergeBeforeWait".Equals(message))
            {
                forceMergeWaits.CountDown();
            }
        }

        public override bool IsEnabled(string component)
        {
            return "TP".Equals(component);
        }

        public override void Dispose()
        {
        }

        private readonly CountDownLatch mergeThreadsArrived;
        private readonly CountDownLatch mergeThreadsStartAfterWait;
        private readonly CountDownLatch forceMergeWaits;
        public AnonymousInfoStream1(CountDownLatch mergeThreadsArrived, CountDownLatch mergeThreadsStartAfterWait, CountDownLatch forceMergeWaits)
        {
            this.mergeThreadsArrived = mergeThreadsArrived;
            this.mergeThreadsStartAfterWait = mergeThreadsStartAfterWait;
            this.forceMergeWaits = forceMergeWaits;
        }
    }

    private sealed class AnonymousLuceneIndexIndexWriter : Lucene.Index.IndexWriter
    {
        public AnonymousLuceneIndexIndexWriter(Store.Directory d, IndexWriterConfig conf) : base(d, conf)
        {
        }

        protected override bool IsEnableTestPoints()
        {
            return true;
        }
    }
}