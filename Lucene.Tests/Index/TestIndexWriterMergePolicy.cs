using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.MockFile;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

[HandleLimitFS.MaxOpenHandlesAttribute(limit: HandleLimitFS.MaxOpenHandlesAttribute.MaxOpenFiles * 2)]
[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestIndexWriterMergePolicy : LuceneTestCase
{
    /// <summary>
    /// A less sophisticated version of LogDocMergePolicy, only for testing the interaction between
    /// IndexWriter and the MergePolicy.
    /// </summary>
    private class MockMergePolicy : MergePolicy
    {
        private int mergeFactor = 10;
        public virtual int GetMergeFactor()
        {
            return mergeFactor;
        }

        public virtual void SetMergeFactor(int mergeFactor)
        {
            this.mergeFactor = mergeFactor;
        }

        public override MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
        {
            IList<SegmentCommitInfo> segments = new List<SegmentCommitInfo>();
            foreach (SegmentCommitInfo sci in segmentInfos)
            {
                segments.Add(sci);
            }

            MergePolicy.MergeSpecification spec = null;
            for (int start = 0; start <= segments.Count - mergeFactor;)
            {
                int startDocCount = segments[start].Info.MaxDoc;
                // Now search for the right-most segment that could be merged with the start segment
                int end = start + 1;
                for (int i = segments.Count - 1; i > start; --i)
                {
                    int docCount = segments[i].Info.MaxDoc;
                    if ((long)docCount * mergeFactor > startDocCount && docCount < (long)mergeFactor * startDocCount)
                    {
                        end = i + 1;
                        break;
                    }
                }

                // Now record a merge if possible
                if (start + mergeFactor <= end)
                {
                    if (spec == null)
                    {
                        spec = new MergePolicy.MergeSpecification();
                    }

                    spec.Add(new MergePolicy.OneMerge(segments.SubList(start, start + mergeFactor)));
                    start += mergeFactor;
                }
                else
                {
                    start++;
                }
            }

            return spec;
        }

        public override MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, IMergeContext mergeContext)
        {
            return null;
        }

        public override MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, IMergeContext mergeContext)
        {
            return null;
        }
    }

    // Test the normal case
    public virtual void TestNormalCase()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 10;
        iwc.MergePolicy = new MockMergePolicy();
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int i = 0; i < 100; i++)
        {
            AddDoc(writer);
            CheckInvariants(writer);
        }

        writer.Dispose();
        dir.Dispose();
    }

    // Test to see if there is over merge
    public virtual void TestNoOverMerge()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 10;
        iwc.MergePolicy = new MockMergePolicy();
        IndexWriter writer = new IndexWriter(dir, iwc);
        bool noOverMerge = false;
        for (int i = 0; i < 100; i++)
        {
            AddDoc(writer);
            CheckInvariants(writer);
            if (writer.NumBufferedDocuments + writer.SegmentCount >= 18)
            {
                noOverMerge = true;
            }
        }

        AssertTrue(noOverMerge);
        writer.Dispose();
        dir.Dispose();
    }

    // Test the case where flush is forced after every addDoc
    public virtual void TestForceFlush()
    {
        Directory dir = NewDirectory();
        MockMergePolicy mp = new MockMergePolicy();
        mp.SetMergeFactor(10);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 10;
        iwc.MergePolicy = mp;
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int i = 0; i < 100; i++)
        {
            AddDoc(writer);
            writer.Flush();
        }

        writer.Dispose();
        dir.Dispose();
    }

    // Test the case where mergeFactor changes
    public virtual void TestMergeFactorChange()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 10;
        iwc.MergePolicy = new MockMergePolicy();
        iwc.MergeScheduler = new SerialMergeScheduler();
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int i = 0; i < 250; i++)
        {
            AddDoc(writer);
            CheckInvariants(writer);
        }

        ((MockMergePolicy)writer.Config.MergePolicy).SetMergeFactor(5);
        // merge policy only fixes segments on levels where merges
        // have been triggered, so check invariants after all adds
        for (int i = 0; i < 10; i++)
        {
            AddDoc(writer);
        }

        CheckInvariants(writer);
        writer.Dispose();
        dir.Dispose();
    }

    // Test the case where both mergeFactor and maxBufferedDocs change
    [Nightly]
    public virtual void TestMaxBufferedDocsChange()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 101;
        iwc.MergePolicy = new MockMergePolicy();
        iwc.MergeScheduler = new SerialMergeScheduler();
        IndexWriter writer = new IndexWriter(dir, iwc);
        // leftmost* segment has 1 doc
        // rightmost* segment has 100 docs
        for (int i = 1; i <= 100; i++)
        {
            for (int j = 0; j < i; j++)
            {
                AddDoc(writer);
                CheckInvariants(writer);
            }

            writer.Dispose();
            IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc1.OpenMode = OpenMode.Append;
            iwc1.MaxBufferedDocs = 101;
            iwc1.MergePolicy = new MockMergePolicy();
            iwc1.MergeScheduler = new SerialMergeScheduler();
            writer = new IndexWriter(dir, iwc1);
        }

        writer.Dispose();
        MockMergePolicy ldmp = new MockMergePolicy();
        ldmp.SetMergeFactor(10);
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.OpenMode = OpenMode.Append;
        iwc2.MaxBufferedDocs = 10;
        iwc2.MergePolicy = ldmp;
        iwc2.MergeScheduler = new SerialMergeScheduler();
        writer = new IndexWriter(dir, iwc2);
        // merge policy only fixes segments on levels where merges
        // have been triggered, so check invariants after all adds
        for (int i = 0; i < 100; i++)
        {
            AddDoc(writer);
        }

        CheckInvariants(writer);
        for (int i = 100; i < 1000; i++)
        {
            AddDoc(writer);
        }

        writer.Commit();
        writer.WaitForMerges();
        writer.Commit();
        CheckInvariants(writer);
        writer.Dispose();
        dir.Dispose();
    }

    // Test the case where a merge results in no doc at all
    public virtual void TestMergeDocCount0()
    {
        Directory dir = NewDirectory();
        MockMergePolicy ldmp = new MockMergePolicy();
        ldmp.SetMergeFactor(100);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 10;
        iwc.MergePolicy = ldmp;
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int i = 0; i < 250; i++)
        {
            AddDoc(writer);
            CheckInvariants(writer);
        }

        writer.Dispose();
        // delete some docs without merging
        writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        writer.DeleteDocuments(new Term("content", "aaa"));
        writer.Dispose();
        ldmp = new MockMergePolicy();
        ldmp.SetMergeFactor(5);
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Append;
        iwc1.MaxBufferedDocs = 10;
        iwc1.MergePolicy = ldmp;
        iwc1.MergeScheduler = new ConcurrentMergeScheduler();
        writer = new IndexWriter(dir, iwc1);
        // merge factor is changed, so check invariants after all adds
        for (int i = 0; i < 10; i++)
        {
            AddDoc(writer);
        }

        writer.Commit();
        writer.WaitForMerges();
        writer.Commit();
        CheckInvariants(writer);
        AssertEquals(10, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        dir.Dispose();
    }

    private void AddDoc(IndexWriter writer)
    {
        Document doc = new Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.No));
        writer.AddDocument(doc);
    }

    private void CheckInvariants(IndexWriter writer)
    {
        writer.WaitForMerges();
        int maxBufferedDocs = writer.Config.MaxBufferedDocs;
        int mergeFactor = ((MockMergePolicy)writer.Config.MergePolicy).GetMergeFactor();
        int ramSegmentCount = writer.NumBufferedDocuments;
        AssertTrue(ramSegmentCount < maxBufferedDocs);
        int segmentCount = writer.SegmentCount;
        int lowerBound = int.MaxValue;
        for (int i = 0; i < segmentCount; ++i)
        {
            lowerBound = Math.Min(lowerBound, writer.MaxDoc(i));
        }

        int upperBound = lowerBound * mergeFactor;
        int segmentsAcrossLevels = 0;
        while (segmentsAcrossLevels < segmentCount)
        {
            int segmentsOnCurrentLevel = 0;
            for (int i = 0; i < segmentCount; ++i)
            {
                int docCount = writer.MaxDoc(i);
                if (docCount >= lowerBound && docCount < upperBound)
                {
                    segmentsOnCurrentLevel++;
                }
            }

            AssertTrue(segmentsOnCurrentLevel < mergeFactor);
            segmentsAcrossLevels += segmentsOnCurrentLevel;
        }
    }

    // Test basic semantics of merge on commit
    public virtual void TestMergeOnCommit()
    {
        Directory dir = NewDirectory();
        IndexWriter firstWriter = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        for (int i = 0; i < 5; i++)
        {
            TestIndexWriter.AddDoc(firstWriter);
            firstWriter.Flush();
        }

        DirectoryReader firstReader = DirectoryReader.Open(firstWriter);
        AssertEquals(5, firstReader.Leaves.Count);
        firstReader.Dispose();
        // When this writer closes, it does not merge on commit.
        firstWriter.Dispose();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.Commit);
        iwc.MaxFullFlushMergeWaitMillis = int.MaxValue;
        IndexWriter writerWithMergePolicy = new IndexWriter(dir, iwc);
        // No changes. Refresh doesn't trigger a merge.
        DirectoryReader unmergedReader = DirectoryReader.Open(writerWithMergePolicy);
        AssertEquals(5, unmergedReader.Leaves.Count);
        unmergedReader.Dispose();
        // Do merge on commit.
        writerWithMergePolicy.Commit();
        //
        AssertEquals(1, writerWithMergePolicy.SegmentCount);
        DirectoryReader mergedReader = DirectoryReader.Open(writerWithMergePolicy);
        AssertEquals(1, mergedReader.Leaves.Count);
        mergedReader.Dispose();
        using (IndexReader reader = DirectoryReader.Open(writerWithMergePolicy))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            AssertEquals(5, reader.NumDocs);
            AssertEquals(5, searcher.Count(MatchAllDocsQuery.Instance));
        }

        writerWithMergePolicy.Dispose();
        dir.Dispose();
    }

    // Test basic semantics of merge on commit and events recording invocation
    public virtual void TestMergeOnCommitWithEventListener()
    {
        Directory dir = NewDirectory();
        IndexWriter firstWriter = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        for (int i = 0; i < 5; i++)
        {
            TestIndexWriter.AddDoc(firstWriter);
            firstWriter.Flush();
        }

        DirectoryReader firstReader = DirectoryReader.Open(firstWriter);
        AssertEquals(5, firstReader.Leaves.Count);
        firstReader.Dispose();
        // When this writer closes, it does not merge on commit.
        firstWriter.Dispose();
        MockIndexWriterEventListener eventListener = new MockIndexWriterEventListener();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.Commit);
        iwc.MaxFullFlushMergeWaitMillis = int.MaxValue;
        iwc.IndexWriterEventListener = eventListener;
        IndexWriter writerWithMergePolicy = new IndexWriter(dir, iwc);
        // No changes. Refresh doesn't trigger a merge.
        DirectoryReader unmergedReader = DirectoryReader.Open(writerWithMergePolicy);
        AssertEquals(5, unmergedReader.Leaves.Count);
        unmergedReader.Dispose();
        AssertFalse(eventListener.IsEventsRecorded());
        // Do merge on commit.
        writerWithMergePolicy.Commit();
        //
        AssertEquals(1, writerWithMergePolicy.SegmentCount);
        AssertTrue(eventListener.IsEventsRecorded());
        writerWithMergePolicy.Dispose();
        dir.Dispose();
    }

    public virtual void TestCarryOverNewDeletesOnCommit()
    {
        using (Directory directory = NewDirectory())
        {
            bool useSoftDeletes = Random().NextBoolean();
            CountDownLatch waitForMerge = new CountDownLatch(1);
            CountDownLatch waitForUpdate = new CountDownLatch(1);
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = new MergeOnXMergePolicy(NoMergePolicy.Instance, MergeTrigger.Commit);
            iwc.MaxFullFlushMergeWaitMillis = 30 * 1000;
            iwc.SoftDeletesField = "soft_delete";
            iwc.MaxBufferedDocs = int.MaxValue;
            iwc.RAMBufferSizeMB = 100;
            iwc.MergeScheduler = new ConcurrentMergeScheduler();
            using (IndexWriter writer = new AnonymousIndexWriter(directory, iwc, waitForMerge, waitForUpdate))
            {
                Document d1 = new Document();
                d1.Add(new StringField("id", "1", Field.Store.No));
                Document d2 = new Document();
                d2.Add(new StringField("id", "2", Field.Store.No));
                Document d3 = new Document();
                d3.Add(new StringField("id", "3", Field.Store.No));
                writer.AddDocument(d1);
                writer.Flush();
                writer.AddDocument(d2);
                bool addThreeDocs = Random().NextBoolean();
                int expectedNumDocs = 2;
                if (addThreeDocs)
                {
                    // sometimes add another doc to ensure we don't have a fully deleted
                    // segment
                    expectedNumDocs = 3;
                    writer.AddDocument(d3);
                }

                ThreadWrapper t = new ThreadWrapper(() =>
                {
                    try
                    {
                        waitForMerge.Await();
                        if (useSoftDeletes)
                        {
                            writer.SoftUpdateDocument(new Term("id", "2"), d2, new NumericDocValuesField("soft_delete", 1));
                        }
                        else
                        {
                            writer.UpdateDocument(new Term("id", "2"), d2);
                        }

                        writer.Flush();
                    }
                    catch (Exception e)
                    {
                        throw new InvalidOperationException(nameof(Exception), e);
                    }
                    finally
                    {
                        waitForUpdate.CountDown();
                    }
                });
                t.Start();
                writer.Commit();
                t.Join();
                using (DirectoryReader open = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(directory), "soft_delete"))
                {
                    AssertEquals(expectedNumDocs, open.NumDocs);
                    AssertEquals("we should not have any deletes", expectedNumDocs, open.MaxDoc);
                }

                using (DirectoryReader open = DirectoryReader.Open(writer))
                {
                    AssertEquals(expectedNumDocs, open.NumDocs);
                    AssertEquals("we should not have one delete", expectedNumDocs + 1, open.MaxDoc);
                }
            }
        }
    }

    private sealed class AnonymousIndexWriter : IndexWriter
    {
        protected override void Merge(MergePolicy.OneMerge merge)
        {
            waitForMerge.CountDown();
            try
            {
                waitForUpdate.Await();
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new InvalidOperationException(nameof(System.Threading.ThreadInterruptedException), e);
            }

            base.Merge(merge);
        }

        private readonly CountDownLatch waitForMerge;
        private readonly CountDownLatch waitForUpdate;
        public AnonymousIndexWriter(Directory directory, IndexWriterConfig conf, CountDownLatch waitForMerge, CountDownLatch waitForUpdate) : base(directory, conf)
        {
            this.waitForMerge = waitForMerge;
            this.waitForUpdate = waitForUpdate;
        }
    }

    /// <summary>
    /// This test makes sure we release the merge readers on abort. MDW will fail if it can't close all
    /// files
    /// </summary>
    public virtual void TestAbortMergeOnCommit()
    {
        AbortMergeOnX(false);
    }

    public virtual void TestAbortMergeOnGetReader()
    {
        AbortMergeOnX(true);
    }

    internal virtual void AbortMergeOnX(bool useGetReader)
    {
        using (Directory directory = NewDirectory())
        {
            CountDownLatch waitForMerge = new CountDownLatch(1);
            CountDownLatch waitForDeleteAll = new CountDownLatch(1);
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = new MergeOnXMergePolicy(NewMergePolicy(), useGetReader ? MergeTrigger.GetReader : MergeTrigger.Commit);
            iwc.MaxFullFlushMergeWaitMillis = 30 * 1000;
            iwc.MergeScheduler = new AnonymousSerialMergeScheduler(waitForMerge, waitForDeleteAll);
            using (IndexWriter writer = new IndexWriter(directory, iwc))
            {
                Document d1 = new Document();
                d1.Add(new StringField("id", "1", Field.Store.No));
                Document d2 = new Document();
                d2.Add(new StringField("id", "2", Field.Store.No));
                Document d3 = new Document();
                d3.Add(new StringField("id", "3", Field.Store.No));
                writer.AddDocument(d1);
                writer.Flush();
                writer.AddDocument(d2);
                ThreadWrapper t = new ThreadWrapper(() =>
                {
                    bool success = false;
                    try
                    {
                        if (useGetReader)
                        {
                            DirectoryReader.Open(writer).Dispose();
                        }
                        else
                        {
                            writer.Commit();
                        }

                        success = true;
                    }
                    catch (IOException e)
                    {
                        throw new InvalidOperationException(nameof(IOException), e);
                    }
                    finally
                    {
                        if (success == false)
                        {
                            waitForMerge.CountDown();
                        }
                    }
                });
                t.Start();
                waitForMerge.Await();
                writer.DeleteAll();
                waitForDeleteAll.CountDown();
                t.Join();
            }
        }
    }

    private sealed class AnonymousSerialMergeScheduler : SerialMergeScheduler
    {
        private CountDownLatch waitForMerge;
        private CountDownLatch waitForDeleteAll;

        public AnonymousSerialMergeScheduler(CountDownLatch waitForMerge, CountDownLatch waitForDeleteAll)
        {
            this.waitForMerge = waitForMerge;
            this.waitForDeleteAll = waitForDeleteAll;
        }

        public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
        {
            lock (this)
            {
                waitForMerge.CountDown();
                try
                {
                    waitForDeleteAll.Await();
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    throw new InvalidOperationException(nameof(System.Threading.ThreadInterruptedException), e);
                }

                base.Merge(mergeSource, trigger);
            }
        }
    }

    public virtual void TestForceMergeWhileGetReader()
    {
        using (Directory directory = NewDirectory())
        {
            CountDownLatch waitForMerge = new CountDownLatch(1);
            CountDownLatch waitForForceMergeCalled = new CountDownLatch(1);
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.GetReader);
            iwc.MaxFullFlushMergeWaitMillis = 30 * 1000;
            iwc.MergeScheduler = new AnonymousSerialMergeScheduler1(waitForMerge, waitForForceMergeCalled);
            using (IndexWriter writer = new IndexWriter(directory, iwc))
            {
                Document d1 = new Document();
                d1.Add(new StringField("id", "1", Field.Store.No));
                writer.AddDocument(d1);
                writer.Flush();
                Document d2 = new Document();
                d2.Add(new StringField("id", "2", Field.Store.No));
                writer.AddDocument(d2);
                ThreadWrapper t = new ThreadWrapper(() =>
                {
                    try
                    {
                        using (DirectoryReader reader = DirectoryReader.Open(writer))
                        {
                            AssertEquals(2, reader.MaxDoc);
                        }
                    }
                    catch (IOException e)
                    {
                        throw new InvalidOperationException(nameof(IOException), e);
                    }
                });
                t.Start();
                waitForMerge.Await();
                Document d3 = new Document();
                d3.Add(new StringField("id", "3", Field.Store.No));
                writer.AddDocument(d3);
                waitForForceMergeCalled.CountDown();
                writer.ForceMerge(1);
                t.Join();
            }
        }
    }

    private sealed class AnonymousSerialMergeScheduler1 : SerialMergeScheduler
    {
        private CountDownLatch waitForMerge;
        private CountDownLatch waitForForceMergeCalled;

        public AnonymousSerialMergeScheduler1(CountDownLatch waitForMerge, CountDownLatch waitForForceMergeCalled)
        {
            this.waitForMerge = waitForMerge;
            this.waitForForceMergeCalled = waitForForceMergeCalled;
        }

        public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
        {
            waitForMerge.CountDown();
            try
            {
                waitForForceMergeCalled.Await();
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new InvalidOperationException(nameof(System.Threading.ThreadInterruptedException), e);
            }

            base.Merge(mergeSource, trigger);
        }
    }

    public virtual void TestFailAfterMergeCommitted()
    {
        using (Directory directory = NewDirectory())
        {
            AtomicBoolean mergeAndFail = new AtomicBoolean(false);
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = new MergeOnXMergePolicy(NoMergePolicy.Instance, MergeTrigger.GetReader);
            iwc.MaxFullFlushMergeWaitMillis = 30 * 1000;
            iwc.MergeScheduler = new SerialMergeScheduler();
            using (IndexWriter writer = new AnonymousIndexWriter1(directory, iwc, mergeAndFail))
            {
                Document d1 = new Document();
                d1.Add(new StringField("id", "1", Field.Store.No));
                writer.AddDocument(d1);
                writer.Flush();
                Document d2 = new Document();
                d2.Add(new StringField("id", "2", Field.Store.No));
                writer.AddDocument(d2);
                writer.Flush();
                mergeAndFail.Set(true);
                try
                {
                    Exception e = ExpectThrows(typeof(Exception), () => DirectoryReader.Open(writer));
                    AssertEquals("boom", e.GetMessage());
                }
                finally
                {
                    mergeAndFail.Set(false);
                }
            }
        }
    }

    private sealed class AnonymousIndexWriter1 : IndexWriter
    {
        protected override void DoAfterFlush()
        {
            if (mergeAndFail.Get() && HasPendingMerges)
            {
                ExecuteMerge(MergeTrigger.GetReader);
                throw new Exception("boom");
            }
        }

        private readonly AtomicBoolean mergeAndFail;
        public AnonymousIndexWriter1(Directory directory, IndexWriterConfig conf, AtomicBoolean mergeAndFail) : base(directory, conf)
        {
            this.mergeAndFail = mergeAndFail;
        }
    }

    // TODO: tests using stressUpdateSameDocumentWithMergeOnX have resource issues
    [AwaitsFix(bugUrl: "https://github.com/apache/lucene/issues/14483")]
    public virtual void TestStressUpdateSameDocumentWithMergeOnGetReader()
    {
        StressUpdateSameDocumentWithMergeOnX(true);
    }

    // TODO: tests using stressUpdateSameDocumentWithMergeOnX have resource issues
    [AwaitsFix(bugUrl: "https://github.com/apache/lucene/issues/14483")]
    public virtual void TestStressUpdateSameDocumentWithMergeOnCommit()
    {
        StressUpdateSameDocumentWithMergeOnX(false);
    }

    internal virtual void StressUpdateSameDocumentWithMergeOnX(bool useGetReader)
    {
        using (Directory directory = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = new MergeOnXMergePolicy(NewMergePolicy(), useGetReader ? MergeTrigger.GetReader : MergeTrigger.Commit);
            iwc.MaxFullFlushMergeWaitMillis = 10 + Random().NextInt(2000);
            iwc.SoftDeletesField = "soft_delete";
            iwc.MergeScheduler = new ConcurrentMergeScheduler();
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, iwc))
            {
                Document d1 = new Document();
                d1.Add(new StringField("id", "1", Field.Store.No));
                writer.UpdateDocument(new Term("id", "1"), d1);
                writer.Commit();
                AtomicInt32 iters = new AtomicInt32(100 + Random().NextInt(TestNightly ? 5000 : 1000));
                AtomicInt32 numFullFlushes = new AtomicInt32(10 + Random().NextInt(TestNightly ? 500 : 100));
                AtomicBoolean done = new AtomicBoolean(false);
                ThreadWrapper[] threads = new ThreadWrapper[1 + Random().NextInt(4)];
                for (int i = 0; i < threads.Length; i++)
                {
                    ThreadWrapper t = new ThreadWrapper(() =>
                    {
                        try
                        {
                            while (iters.DecrementAndGet() > 0 || numFullFlushes.Get() > 0)
                            {
                                writer.UpdateDocument(new Term("id", "1"), d1);
                                if (Random().NextBoolean())
                                {
                                    writer.AddDocument(new Document());
                                }
                            }
                        }
                        catch (Exception e)
                        {
                            throw new InvalidOperationException(nameof(Exception), e);
                        }
                        finally
                        {
                            done.Set(true);
                        }
                    });
                    t.Start();
                    threads[i] = t;
                }

                try
                {
                    while (done.Get() == false)
                    {
                        if (useGetReader)
                        {
                            using (DirectoryReader reader = writer.GetReader())
                            {
                                AssertEquals(1, new IndexSearcher(reader).Search(new TermQuery(new Term("id", "1")), 10).TotalHits.Value);
                            }
                        }
                        else
                        {
                            if (Random().NextBoolean())
                            {
                                writer.Commit();
                            }

                            using (DirectoryReader @delegate = DirectoryReader.Open(directory))
                            using (DirectoryReader open = new SoftDeletesDirectoryReaderWrapper(@delegate, "___soft_deletes"))
                            {
                                AssertEquals(1, new IndexSearcher(open).Search(new TermQuery(new Term("id", "1")), 10).TotalHits.Value);
                            }
                        }

                        numFullFlushes.DecrementAndGet();
                    }
                }
                finally
                {
                    numFullFlushes.Set(0);
                    foreach (ThreadWrapper t in threads)
                    {
                        t.Join();
                    }
                }
            }
        }
    }

    // Test basic semantics of merge on getReader
    public virtual void TestMergeOnGetReader()
    {
        Directory dir = NewDirectory();
        IndexWriter firstWriter = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        for (int i = 0; i < 5; i++)
        {
            TestIndexWriter.AddDoc(firstWriter);
            firstWriter.Flush();
        }

        DirectoryReader firstReader = DirectoryReader.Open(firstWriter);
        AssertEquals(5, firstReader.Leaves.Count);
        firstReader.Dispose();
        // When this writer closes, it does not merge on commit.
        firstWriter.Dispose();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.GetReader);
        iwc.MaxFullFlushMergeWaitMillis = int.MaxValue;
        IndexWriter writerWithMergePolicy = new IndexWriter(dir, iwc);
        using (DirectoryReader unmergedReader = DirectoryReader.Open(dir))
        {
            // No changes. GetReader doesn't trigger a merge.
            AssertEquals(5, unmergedReader.Leaves.Count);
        }

        TestIndexWriter.AddDoc(writerWithMergePolicy);
        using (DirectoryReader mergedReader = DirectoryReader.Open(writerWithMergePolicy))
        {
            // Doc added, do merge on getReader.
            AssertEquals(1, mergedReader.Leaves.Count);
        }

        writerWithMergePolicy.Dispose();
        dir.Dispose();
    }

    private class MergeOnXMergePolicy : FilterMergePolicy
    {
        private readonly MergeTrigger trigger;
        internal MergeOnXMergePolicy(MergePolicy @in, MergeTrigger trigger) : base(@in)
        {
            this.trigger = trigger;
        }

        public override MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
        {
            // Optimize down to a single segment on commit
            if (mergeTrigger == trigger && segmentInfos.Count() > 1)
            {
                IList<SegmentCommitInfo> nonMergingSegments = new List<SegmentCommitInfo>();
                foreach (SegmentCommitInfo sci in segmentInfos)
                {
                    if (mergeContext.MergingSegments.Contains(sci) == false)
                    {
                        nonMergingSegments.Add(sci);
                    }
                }

                if (nonMergingSegments.Count > 1)
                {
                    MergePolicy.MergeSpecification mergeSpecification = new MergePolicy.MergeSpecification();
                    mergeSpecification.Add(new MergePolicy.OneMerge(nonMergingSegments));
                    return mergeSpecification;
                }
            }

            return null;
        }
    }

    public virtual void TestSetDiagnostics()
    {
        LogMergePolicy logMp = NewLogMergePolicy(4);
        logMp.TargetSearchConcurrency = 1;
        MergePolicy myMergePolicy = new AnonymousFilterMergePolicy(logMp);
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = myMergePolicy;
        iwc.MaxBufferedDocs = 2;
        IndexWriter w = new IndexWriter(dir, iwc);
        Document doc = new Document();
        for (int i = 0; i < 20; ++i)
        {
            w.AddDocument(doc);
        }

        w.Dispose();
        SegmentInfos si = SegmentInfos.ReadLatestCommit(dir);
        bool hasOneMergedSegment = false;
        foreach (SegmentCommitInfo sci in si)
        {
            if (IndexWriter.SourceMerge.Equals(sci.Info.Diagnostics[IndexWriter.Source]))
            {
                AssertEquals("my_merge_policy", sci.Info.Diagnostics["merge_policy"]);
                hasOneMergedSegment = true;
            }
        }

        AssertTrue(hasOneMergedSegment);
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousOneMerge : MergePolicy.OneMerge
    {
        public AnonymousOneMerge(MergePolicy.OneMerge oneMerge) : base(oneMerge)
        {
        }

        public override void SetMergeInfo(SegmentCommitInfo info)
        {
            base.SetMergeInfo(info);
            info.Info.AddDiagnostics(Collections.SingletonMap("merge_policy", "my_merge_policy"));
        }
    }

    private sealed class AnonymousFilterMergePolicy : FilterMergePolicy
    {
        public AnonymousFilterMergePolicy(MergePolicy @in) : base(@in)
        {
        }

        public override MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
        {
            return WrapSpecification(base.FindMerges(mergeTrigger, segmentInfos, mergeContext));
        }

        public override MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
        {
            return WrapSpecification(base.FindFullFlushMerges(mergeTrigger, segmentInfos, mergeContext));
        }

        private MergePolicy.MergeSpecification WrapSpecification(MergePolicy.MergeSpecification spec)
        {
            if (spec == null)
            {
                return null;
            }

            MergePolicy.MergeSpecification newSpec = new MergePolicy.MergeSpecification();
            foreach (MergePolicy.OneMerge merge in spec.Merges)
            {
                newSpec.Add(new AnonymousOneMerge(merge));
            }

            return newSpec;
        }
    }

    private sealed class MockAssertFileExistIndexInput : IndexInput
    {
        private readonly string name;
        private readonly IndexInput @delegate;
        private readonly FileSystemInfo filePath;
        public MockAssertFileExistIndexInput(string name, IndexInput @delegate, FileSystemInfo filePath) : base("MockAssertFileExistIndexInput(name=" + name + " delegate=" + @delegate + ")")
        {
            this.name = name;
            this.@delegate = @delegate;
            this.filePath = filePath;
        }

        private void CheckFileExist()
        {
            if (Files.Exists(filePath) == false)
            {
                throw new FileNotFoundException(filePath.ToString());
            }
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        public override MockAssertFileExistIndexInput Clone()
        {
            return new MockAssertFileExistIndexInput(name, @delegate.Clone(), filePath);
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            CheckFileExist();
            IndexInput slice = @delegate.Slice(sliceDescription, offset, length);
            return new MockAssertFileExistIndexInput(sliceDescription, slice, filePath);
        }

        public override long FilePointer => @delegate.FilePointer;

        public override void Seek(long pos)
        {
            CheckFileExist();
            @delegate.Seek(pos);
        }

        public override long Length => @delegate.Length;

        public override byte ReadByte()
        {
            CheckFileExist();
            return @delegate.ReadByte();
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            CheckFileExist();
            @delegate.ReadBytes(b, offset, len);
        }
    }

    public virtual void TestForceMergeDVUpdateFileWithConcurrentFlush()
    {
        CountDownLatch waitForInitMergeReader = new CountDownLatch(1);
        CountDownLatch waitForDVUpdate = new CountDownLatch(1);
        CountDownLatch waitForMergeFinished = new CountDownLatch(1);
        FileSystemInfo path = CreateTempDir("testForceMergeDVUpdateFileWithConcurrentFlush");
        Directory mockDirectory = new AnonymousFilterDirectory(NewFSDirectory(path), path);
        MergePolicy mockMergePolicy = new OneMergeWrappingMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", () => MatchAllDocsQuery.Instance, new AnonymousLogDocMergePolicy()), (merge) => new AnonymousOneMerge1(merge.Segments, waitForInitMergeReader, waitForDVUpdate));
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = mockMergePolicy;
        iwc.SoftDeletesField = "soft_delete";
        IndexWriter writer = new IndexWriter(mockDirectory, iwc);
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        writer.Flush();
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        doc.Add(new StringField("version", "2", Field.Store.Yes));
        Field field = new NumericDocValuesField("soft_delete", 1);
        writer.SoftUpdateDocument(new Term("id", "2"), doc, field);
        writer.Flush();
        ThreadWrapper t = new ThreadWrapper(() =>
        {
            try
            {
                writer.ForceMerge(1);
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(nameof(Exception), e);
            }
            finally
            {
                waitForMergeFinished.CountDown();
            }
        });
        t.Start();
        waitForInitMergeReader.Await();
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        doc.Add(new StringField("version", "3", Field.Store.Yes));
        field = new NumericDocValuesField("soft_delete", 1);
        writer.SoftUpdateDocument(new Term("id", "2"), doc, field);
        writer.Flush();
        waitForDVUpdate.CountDown();
        waitForMergeFinished.Await();
        writer.Dispose();
        mockDirectory.Dispose();
    }

    private sealed class AnonymousFilterDirectory : FilterDirectory
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            IndexInput indexInput = base.OpenInput(name, context);
            return new MockAssertFileExistIndexInput(name, indexInput, path.Resolve(name));
        }

        private readonly FileSystemInfo path;
        public AnonymousFilterDirectory(Directory @in, FileSystemInfo path) : base(@in)
        {
            this.path = path;
        }
    }

    private sealed class AnonymousLogDocMergePolicy : LogDocMergePolicy
    {
        public override MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
        {
            // only allow force merge
            return null;
        }
    }

    private sealed class AnonymousOneMerge1 : MergePolicy.OneMerge
    {
        internal override void InitMergeReaders(IOFunction<SegmentCommitInfo, MergePolicy.MergeReader> readerFactory)
        {
            base.InitMergeReaders(readerFactory);
            waitForInitMergeReader.CountDown();
        }

        public override CodecReader WrapForMerge(CodecReader reader)
        {
            try
            {
                waitForDVUpdate.Await();
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new InvalidOperationException(nameof(System.Threading.ThreadInterruptedException), e);
            }

            return base.WrapForMerge(reader);
        }

        private readonly CountDownLatch waitForInitMergeReader;
        private readonly CountDownLatch waitForDVUpdate;
        public AnonymousOneMerge1(IEnumerable<SegmentCommitInfo> arg1, CountDownLatch waitForInitMergeReader, CountDownLatch waitForDVUpdate) : base(arg1)
        {
            this.waitForInitMergeReader = waitForInitMergeReader;
            this.waitForDVUpdate = waitForDVUpdate;
        }
    }

    public virtual void TestMergeDVUpdateFileOnGetReaderWithConcurrentFlush()
    {
        CountDownLatch waitForInitMergeReader = new CountDownLatch(1);
        CountDownLatch waitForDVUpdate = new CountDownLatch(1);
        FileSystemInfo path = CreateTempDir("testMergeDVUpdateFileOnGetReaderWithConcurrentFlush");
        Directory mockDirectory = new AnonymousFilterDirectory1(NewFSDirectory(path), path);
        IndexWriter firstWriter = new IndexWriter(mockDirectory, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        firstWriter.AddDocument(doc);
        firstWriter.Flush();
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        firstWriter.AddDocument(doc);
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        doc.Add(new StringField("version", "2", Field.Store.Yes));
        Field field = new NumericDocValuesField("soft_delete", 1);
        firstWriter.SoftUpdateDocument(new Term("id", "2"), doc, field);
        firstWriter.Flush();
        DirectoryReader firstReader = DirectoryReader.Open(firstWriter);
        AssertEquals(2, firstReader.Leaves.Count);
        firstReader.Dispose();
        firstWriter.Dispose();
        ConcurrentMergeScheduler mockConcurrentMergeScheduler = new AnonymousConcurrentMergeScheduler(waitForInitMergeReader, waitForDVUpdate);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.GetReader);
        iwc.MaxFullFlushMergeWaitMillis = int.MaxValue;
        iwc.MergeScheduler = mockConcurrentMergeScheduler;
        IndexWriter writerWithMergePolicy = new IndexWriter(mockDirectory, iwc);
        ThreadWrapper t = new ThreadWrapper(() =>
        {
            try
            {
                waitForInitMergeReader.Await();
                Document updateDoc = new Document();
                updateDoc.Add(new StringField("id", "2", Field.Store.Yes));
                updateDoc.Add(new StringField("version", "3", Field.Store.Yes));
                Field softDeleteField = new NumericDocValuesField("soft_delete", 1);
                writerWithMergePolicy.SoftUpdateDocument(new Term("id", "2"), updateDoc, softDeleteField);
                DirectoryReader reader = DirectoryReader.Open(writerWithMergePolicy, true, false);
                reader.Dispose();
                waitForDVUpdate.CountDown();
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(nameof(Exception), e);
            }
        });
        t.Start();
        using (DirectoryReader mergedReader = DirectoryReader.Open(writerWithMergePolicy))
        {
            AssertEquals(1, mergedReader.Leaves.Count);
        }

        writerWithMergePolicy.Dispose();
        mockDirectory.Dispose();
    }

    private sealed class AnonymousFilterDirectory1 : FilterDirectory
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            IndexInput indexInput = base.OpenInput(name, context);
            return new MockAssertFileExistIndexInput(name, indexInput, path.Resolve(name));
        }

        private readonly FileSystemInfo path;
        public AnonymousFilterDirectory1(Directory @in, FileSystemInfo path) : base(@in)
        {
            this.path = path;
        }
    }

    private sealed class AnonymousConcurrentMergeScheduler : ConcurrentMergeScheduler
    {
        public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
        {
            waitForInitMergeReader.CountDown();
            try
            {
                waitForDVUpdate.Await();
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new InvalidOperationException(nameof(System.Threading.ThreadInterruptedException), e);
            }

            base.Merge(mergeSource, trigger);
        }

        private readonly CountDownLatch waitForInitMergeReader;
        private readonly CountDownLatch waitForDVUpdate;
        public AnonymousConcurrentMergeScheduler(CountDownLatch waitForInitMergeReader, CountDownLatch waitForDVUpdate)
        {
            this.waitForInitMergeReader = waitForInitMergeReader;
            this.waitForDVUpdate = waitForDVUpdate;
        }
    }

    public virtual void TestMergeDVUpdateFileOnCommitWithConcurrentFlush()
    {
        CountDownLatch waitForInitMergeReader = new CountDownLatch(1);
        CountDownLatch waitForDVUpdate = new CountDownLatch(1);
        FileSystemInfo path = CreateTempDir("testMergeDVUpdateFileOnCommitWithConcurrentFlush");
        Directory mockDirectory = new AnonymousFilterDirectory2(NewFSDirectory(path), path);
        IndexWriter firstWriter = new IndexWriter(mockDirectory, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        firstWriter.AddDocument(doc);
        firstWriter.Flush();
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        firstWriter.AddDocument(doc);
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        doc.Add(new StringField("version", "2", Field.Store.Yes));
        Field field = new NumericDocValuesField("soft_delete", 1);
        firstWriter.SoftUpdateDocument(new Term("id", "2"), doc, field);
        firstWriter.Flush();
        DirectoryReader firstReader = DirectoryReader.Open(firstWriter);
        AssertEquals(2, firstReader.Leaves.Count);
        firstReader.Dispose();
        firstWriter.Dispose();
        ConcurrentMergeScheduler mockConcurrentMergeScheduler = new AnonymousConcurrentMergeScheduler1(waitForInitMergeReader, waitForDVUpdate);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.Commit);
        iwc.MaxFullFlushMergeWaitMillis = int.MaxValue;
        iwc.MergeScheduler = mockConcurrentMergeScheduler;
        IndexWriter writerWithMergePolicy = new IndexWriter(mockDirectory, iwc);
        ThreadWrapper t = new ThreadWrapper(() =>
        {
            try
            {
                waitForInitMergeReader.Await();
                Document updateDoc = new Document();
                updateDoc.Add(new StringField("id", "2", Field.Store.Yes));
                updateDoc.Add(new StringField("version", "3", Field.Store.Yes));
                Field softDeleteField = new NumericDocValuesField("soft_delete", 1);
                writerWithMergePolicy.SoftUpdateDocument(new Term("id", "2"), updateDoc, softDeleteField);
                DirectoryReader reader = DirectoryReader.Open(writerWithMergePolicy, true, false);
                reader.Dispose();
                waitForDVUpdate.CountDown();
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(nameof(Exception), e);
            }
        });
        t.Start();
        writerWithMergePolicy.Commit();
        AssertEquals(2, writerWithMergePolicy.SegmentCount);
        writerWithMergePolicy.Dispose();
        mockDirectory.Dispose();
    }

    private sealed class AnonymousFilterDirectory2 : FilterDirectory
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            IndexInput indexInput = base.OpenInput(name, context);
            return new MockAssertFileExistIndexInput(name, indexInput, path.Resolve(name));
        }

        private readonly FileSystemInfo path;
        public AnonymousFilterDirectory2(Directory @in, FileSystemInfo path) : base(@in)
        {
            this.path = path;
        }
    }

    private sealed class AnonymousConcurrentMergeScheduler1 : ConcurrentMergeScheduler
    {
        public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
        {
            waitForInitMergeReader.CountDown();
            try
            {
                waitForDVUpdate.Await();
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new InvalidOperationException(nameof(System.Threading.ThreadInterruptedException), e);
            }

            base.Merge(mergeSource, trigger);
        }

        private readonly CountDownLatch waitForInitMergeReader;
        private readonly CountDownLatch waitForDVUpdate;
        public AnonymousConcurrentMergeScheduler1(CountDownLatch waitForInitMergeReader, CountDownLatch waitForDVUpdate)
        {
            this.waitForInitMergeReader = waitForInitMergeReader;
            this.waitForDVUpdate = waitForDVUpdate;
        }
    }

    public virtual void TestForceMergeWithPendingHardAndSoftDeleteFile()
    {
        FileSystemInfo path = CreateTempDir("testForceMergeWithPendingHardAndSoftDeleteFile");
        Directory mockDirectory = new AnonymousFilterDirectory3(NewFSDirectory(path), path);
        MergePolicy mockMergePolicy = new OneMergeWrappingMergePolicy(new AnonymousTieredMergePolicy(), (merge) => new MergePolicy.OneMerge(merge.Segments));
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = mockMergePolicy;
        IndexWriter writer = new IndexWriter(mockDirectory, iwc);
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        writer.Commit();
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new StringField("id", "3", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new StringField("id", "4", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new StringField("id", "5", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        writer.Commit();
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        doc.Add(new StringField("version", "2", Field.Store.Yes));
        writer.UpdateDocument(new Term("id", "2"), doc);
        writer.Commit();
        doc = new Document();
        doc.Add(new StringField("id", "3", Field.Store.Yes));
        doc.Add(new StringField("version", "2", Field.Store.Yes));
        writer.UpdateDocument(new Term("id", "3"), doc);
        doc = new Document();
        doc.Add(new StringField("id", "4", Field.Store.Yes));
        doc.Add(new StringField("version", "2", Field.Store.Yes));
        Field field = new NumericDocValuesField("soft_delete", 1);
        writer.SoftUpdateDocument(new Term("id", "4"), doc, field);
        DirectoryReader reader = writer.GetReader(true, false);
        reader.Dispose();
        writer.Commit();
        writer.ForceMerge(1);
        writer.Dispose();
        mockDirectory.Dispose();
    }

    private sealed class AnonymousFilterDirectory3 : FilterDirectory
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            IndexInput indexInput = base.OpenInput(name, context);
            return new MockAssertFileExistIndexInput(name, indexInput, path.Resolve(name));
        }

        private readonly FileSystemInfo path;
        public AnonymousFilterDirectory3(Directory @in, FileSystemInfo path) : base(@in)
        {
            this.path = path;
        }
    }

    private sealed class AnonymousTieredMergePolicy : TieredMergePolicy
    {
        public override MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
        {
            // only allow force merge
            return null;
        }
    }
}
