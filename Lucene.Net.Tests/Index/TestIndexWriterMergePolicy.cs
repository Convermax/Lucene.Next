using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Mockfile;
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
[HandleLimitFS.MaxOpenHandles(limit: HandleLimitFS.MaxOpenHandles.MAX_OPEN_FILES * 2)]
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

        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            IList<SegmentCommitInfo> segments = new List();
            foreach (SegmentCommitInfo sci in segmentInfos)
            {
                segments.Add(sci);
            }

            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec = null;
            for (int start = 0; start <= segments.Count - mergeFactor;)
            {
                int startDocCount = segments[start].info.MaxDoc();
                // Now search for the right-most segment that could be merged with the start segment
                int end = start + 1;
                for (int i = segments.Count - 1; i > start; --i)
                {
                    int docCount = segments[i].info.MaxDoc();
                    if ((long)(docCount) * mergeFactor > startDocCount && docCount < (long)(mergeFactor) * startDocCount)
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
                        spec = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
                    }

                    spec.Add(new Org.Apache.Lucene.Index.MergePolicy.OneMerge(segments.SubList(start, start + mergeFactor)));
                    start += mergeFactor;
                }
                else
                {
                    start++;
                }
            }

            return spec;
        }

        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, Dictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
        {
            return null;
        }

        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            return null;
        }
    }

    // Test the normal case
    public virtual void TestNormalCase()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10).SetMergePolicy(new MockMergePolicy()));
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10).SetMergePolicy(new MockMergePolicy()));
        bool noOverMerge = false;
        for (int i = 0; i < 100; i++)
        {
            AddDoc(writer);
            CheckInvariants(writer);
            if (writer.GetNumBufferedDocuments() + writer.GetSegmentCount() >= 18)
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockMergePolicy mp = new MockMergePolicy();
        mp.SetMergeFactor(10);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10).SetMergePolicy(mp));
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10).SetMergePolicy(new MockMergePolicy()).SetMergeScheduler(new SerialMergeScheduler()));
        for (int i = 0; i < 250; i++)
        {
            AddDoc(writer);
            CheckInvariants(writer);
        }

        ((MockMergePolicy)(writer.GetConfig().GetMergePolicy())).SetMergeFactor(5);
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
    public virtual void TestMaxBufferedDocsChange()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(101).SetMergePolicy(new MockMergePolicy()).SetMergeScheduler(new SerialMergeScheduler()));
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
            writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(101).SetMergePolicy(new MockMergePolicy()).SetMergeScheduler(new SerialMergeScheduler()));
        }

        writer.Dispose();
        MockMergePolicy ldmp = new MockMergePolicy();
        ldmp.SetMergeFactor(10);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(10).SetMergePolicy(ldmp).SetMergeScheduler(new SerialMergeScheduler()));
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockMergePolicy ldmp = new MockMergePolicy();
        ldmp.SetMergeFactor(100);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10).SetMergePolicy(ldmp));
        for (int i = 0; i < 250; i++)
        {
            AddDoc(writer);
            CheckInvariants(writer);
        }

        writer.Dispose();
        // delete some docs without merging
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        writer.DeleteDocuments(new Term("content", "aaa"));
        writer.Dispose();
        ldmp = new MockMergePolicy();
        ldmp.SetMergeFactor(5);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(10).SetMergePolicy(ldmp).SetMergeScheduler(new ConcurrentMergeScheduler()));
        // merge factor is changed, so check invariants after all adds
        for (int i = 0; i < 10; i++)
        {
            AddDoc(writer);
        }

        writer.Commit();
        writer.WaitForMerges();
        writer.Commit();
        CheckInvariants(writer);
        AssertEquals(10, writer.GetDocStats().maxDoc);
        writer.Dispose();
        dir.Dispose();
    }

    private void AddDoc(Org.Apache.Lucene.Index.IndexWriter writer)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        writer.AddDocument(doc);
    }

    private void CheckInvariants(Org.Apache.Lucene.Index.IndexWriter writer)
    {
        writer.WaitForMerges();
        int maxBufferedDocs = writer.GetConfig().GetMaxBufferedDocs();
        int mergeFactor = ((MockMergePolicy)(writer.GetConfig().GetMergePolicy())).GetMergeFactor();
        int ramSegmentCount = writer.GetNumBufferedDocuments();
        AssertTrue(ramSegmentCount < maxBufferedDocs);
        int segmentCount = writer.GetSegmentCount();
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

    private static readonly double EPSILON = 1E-14;
    public virtual void TestSetters()
    {
        AssertSetters(new LogByteSizeMergePolicy());
        AssertSetters(new MockMergePolicy());
    }

    // Test basic semantics of merge on commit
    public virtual void TestMergeOnCommit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter firstWriter = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        for (int i = 0; i < 5; i++)
        {
            TestIndexWriter.AddDoc(firstWriter);
            firstWriter.Flush();
        }

        Org.Apache.Lucene.Index.DirectoryReader firstReader = DirectoryReader.Open(firstWriter);
        AssertEquals(5, firstReader.Leaves().Count);
        firstReader.Dispose();
        // When this writer closes, it does not merge on commit.
        firstWriter.Dispose();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.COMMIT)).SetMaxFullFlushMergeWaitMillis(int.MaxValue);
        Org.Apache.Lucene.Index.IndexWriter writerWithMergePolicy = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        // No changes. Refresh doesn't trigger a merge.
        Org.Apache.Lucene.Index.DirectoryReader unmergedReader = DirectoryReader.Open(writerWithMergePolicy);
        AssertEquals(5, unmergedReader.Leaves().Count);
        unmergedReader.Dispose();
        // Do merge on commit.
        writerWithMergePolicy.Commit();
        //
        AssertEquals(1, writerWithMergePolicy.GetSegmentCount());
        Org.Apache.Lucene.Index.DirectoryReader mergedReader = DirectoryReader.Open(writerWithMergePolicy);
        AssertEquals(1, mergedReader.Leaves().Count);
        mergedReader.Dispose();
        using (IndexReader reader = DirectoryReader.Open(writerWithMergePolicy))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            AssertEquals(5, reader.NumDocs());
            AssertEquals(5, searcher.Count(new MatchAllDocsQuery()));
        }

        writerWithMergePolicy.Dispose();
        dir.Dispose();
    }

    // Test basic semantics of merge on commit and events recording invocation
    public virtual void TestMergeOnCommitWithEventListener()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter firstWriter = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        for (int i = 0; i < 5; i++)
        {
            TestIndexWriter.AddDoc(firstWriter);
            firstWriter.Flush();
        }

        Org.Apache.Lucene.Index.DirectoryReader firstReader = DirectoryReader.Open(firstWriter);
        AssertEquals(5, firstReader.Leaves().Count);
        firstReader.Dispose();
        // When this writer closes, it does not merge on commit.
        firstWriter.Dispose();
        MockIndexWriterEventListener eventListener = new MockIndexWriterEventListener();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.COMMIT)).SetMaxFullFlushMergeWaitMillis(int.MaxValue).SetIndexWriterEventListener(eventListener);
        Org.Apache.Lucene.Index.IndexWriter writerWithMergePolicy = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        // No changes. Refresh doesn't trigger a merge.
        Org.Apache.Lucene.Index.DirectoryReader unmergedReader = DirectoryReader.Open(writerWithMergePolicy);
        AssertEquals(5, unmergedReader.Leaves().Count);
        unmergedReader.Dispose();
        AssertFalse(eventListener.IsEventsRecorded());
        // Do merge on commit.
        writerWithMergePolicy.Commit();
        //
        AssertEquals(1, writerWithMergePolicy.GetSegmentCount());
        AssertTrue(eventListener.IsEventsRecorded());
        writerWithMergePolicy.Dispose();
        dir.Dispose();
    }

    private void AssertSetters(MergePolicy lmp)
    {
        lmp.SetMaxCFSSegmentSizeMB(2.0);
        AssertEquals(2.0, lmp.GetMaxCFSSegmentSizeMB(), EPSILON);
        lmp.SetMaxCFSSegmentSizeMB(Double.POSITIVE_INFINITY);
        AssertEquals(long.MaxValue / 1024. / 1024., lmp.GetMaxCFSSegmentSizeMB(), EPSILON * long.MaxValue);
        lmp.SetMaxCFSSegmentSizeMB(long.MaxValue / 1024. / 1024.);
        AssertEquals(long.MaxValue / 1024. / 1024., lmp.GetMaxCFSSegmentSizeMB(), EPSILON * long.MaxValue);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            lmp.SetMaxCFSSegmentSizeMB(-2.0);
        })); // TODO: Add more checks for other non-double setters!
    }

    public virtual void TestCarryOverNewDeletesOnCommit()
    {
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        {
            bool useSoftDeletes = Random().NextBoolean();
            CountDownLatch waitForMerge = new CountDownLatch(1);
            CountDownLatch waitForUpdate = new CountDownLatch(1);
            using (Org.Apache.Lucene.Index.IndexWriter writer = new AnonymousOrgApacheLuceneIndexIndexWriter(directory, NewIndexWriterConfig().SetMergePolicy(new MergeOnXMergePolicy(NoMergePolicy.INSTANCE, MergeTrigger.COMMIT)).SetMaxFullFlushMergeWaitMillis(30 * 1000).SetSoftDeletesField("soft_delete").SetMaxBufferedDocs(int.MaxValue).SetRAMBufferSizeMB(100).SetMergeScheduler(new ConcurrentMergeScheduler()), waitForMerge, waitForUpdate))
            {
                Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
                d1.Add(new StringField("id", "1", Field.Store.NO));
                Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
                d2.Add(new StringField("id", "2", Field.Store.NO));
                Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
                d3.Add(new StringField("id", "3", Field.Store.NO));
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

                ThreadWrapper t = new ThreadWrapper((() =>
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
                        throw new InvalidOperationException(e);
                    }
                    finally
                    {
                        waitForUpdate.CountDown();
                    }
                }));
                t.Start();
                writer.Commit();
                t.Join();
                using (Org.Apache.Lucene.Index.DirectoryReader open = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(directory), "soft_delete"))
                {
                    AssertEquals(expectedNumDocs, open.NumDocs());
                    AssertEquals("we should not have any deletes", expectedNumDocs, open.MaxDoc());
                }

                using (Org.Apache.Lucene.Index.DirectoryReader open = DirectoryReader.Open(writer))
                {
                    AssertEquals(expectedNumDocs, open.NumDocs());
                    AssertEquals("we should not have one delete", expectedNumDocs + 1, open.MaxDoc());
                }
            }
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexIndexWriter : Org.Apache.Lucene.Index.IndexWriter
    {
        protected override void Merge(MergePolicy.OneMerge merge)
        {
            waitForMerge.CountDown();
            try
            {
                waitForUpdate.Await();
            }
            catch (InterruptedException e)
            {
                throw new InvalidOperationException(e);
            }

            base.Merge(merge);
        }

        private readonly Org.Apache.Lucene.Store.Directory directory;
        private readonly Org.Apache.Lucene.Index.IndexWriterConfig conf;
        private readonly CountDownLatch waitForMerge;
        private readonly CountDownLatch waitForUpdate;
        public AnonymousOrgApacheLuceneIndexIndexWriter(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.IndexWriterConfig conf, CountDownLatch waitForMerge, CountDownLatch waitForUpdate) : base(directory, conf)
        {
            this.directory = directory;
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
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        {
            CountDownLatch waitForMerge = new CountDownLatch(1);
            CountDownLatch waitForDeleteAll = new CountDownLatch(1);
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig().SetMergePolicy(new MergeOnXMergePolicy(NewMergePolicy(), useGetReader ? MergeTrigger.GET_READER : MergeTrigger.COMMIT)).SetMaxFullFlushMergeWaitMillis(30 * 1000).SetMergeScheduler(new AnonymousSerialMergeScheduler())))
            {
                Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
                d1.Add(new StringField("id", "1", Field.Store.NO));
                Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
                d2.Add(new StringField("id", "2", Field.Store.NO));
                Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
                d3.Add(new StringField("id", "3", Field.Store.NO));
                writer.AddDocument(d1);
                writer.Flush();
                writer.AddDocument(d2);
                ThreadWrapper t = new ThreadWrapper((() =>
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
                    catch (System.IO.IOException e)
                    {
                        throw new InvalidOperationException(e);
                    }
                    finally
                    {
                        if (success == false)
                        {
                            waitForMerge.CountDown();
                        }
                    }
                }));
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
        public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
        {
            lock (this)
            {
                waitForMerge.CountDown();
                try
                {
                    waitForDeleteAll.Await();
                }
                catch (InterruptedException e)
                {
                    throw new InvalidOperationException(e);
                }

                base.Merge(mergeSource, trigger);
            }
        }
    }

    public virtual void TestForceMergeWhileGetReader()
    {
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        {
            CountDownLatch waitForMerge = new CountDownLatch(1);
            CountDownLatch waitForForceMergeCalled = new CountDownLatch(1);
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig().SetMergePolicy(new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.GET_READER)).SetMaxFullFlushMergeWaitMillis(30 * 1000).SetMergeScheduler(new AnonymousSerialMergeScheduler1())))
            {
                Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
                d1.Add(new StringField("id", "1", Field.Store.NO));
                writer.AddDocument(d1);
                writer.Flush();
                Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
                d2.Add(new StringField("id", "2", Field.Store.NO));
                writer.AddDocument(d2);
                ThreadWrapper t = new ThreadWrapper((() =>
                {
                    try
                    {
                        using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
                        {
                            AssertEquals(2, reader.MaxDoc());
                        }
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new InvalidOperationException(e);
                    }
                }));
                t.Start();
                waitForMerge.Await();
                Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
                d3.Add(new StringField("id", "3", Field.Store.NO));
                writer.AddDocument(d3);
                waitForForceMergeCalled.CountDown();
                writer.ForceMerge(1);
                t.Join();
            }
        }
    }

    private sealed class AnonymousSerialMergeScheduler1 : SerialMergeScheduler
    {
        public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
        {
            waitForMerge.CountDown();
            try
            {
                waitForForceMergeCalled.Await();
            }
            catch (InterruptedException e)
            {
                throw new InvalidOperationException(e);
            }

            base.Merge(mergeSource, trigger);
        }
    }

    public virtual void TestFailAfterMergeCommitted()
    {
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        {
            AtomicBoolean mergeAndFail = new AtomicBoolean(false);
            using (Org.Apache.Lucene.Index.IndexWriter writer = new AnonymousOrgApacheLuceneIndexIndexWriter1(directory, NewIndexWriterConfig().SetMergePolicy(new MergeOnXMergePolicy(NoMergePolicy.INSTANCE, MergeTrigger.GET_READER)).SetMaxFullFlushMergeWaitMillis(30 * 1000).SetMergeScheduler(new SerialMergeScheduler()), mergeAndFail))
            {
                Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
                d1.Add(new StringField("id", "1", Field.Store.NO));
                writer.AddDocument(d1);
                writer.Flush();
                Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
                d2.Add(new StringField("id", "2", Field.Store.NO));
                writer.AddDocument(d2);
                writer.Flush();
                mergeAndFail.Set(true);
                try
                {
                    using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
                    {
                        // make compiler happy and use the reader
                        AssertNotNull(reader);
                        Fail();
                    }
                }
                catch (Exception e)
                {
                    AssertEquals("boom", e.GetMessage());
                }
                finally
                {
                    mergeAndFail.Set(false);
                }
            }
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexIndexWriter1 : Org.Apache.Lucene.Index.IndexWriter
    {
        protected override void DoAfterFlush()
        {
            if (mergeAndFail.Get() && HasPendingMerges())
            {
                ExecuteMerge(MergeTrigger.GET_READER);
                throw new Exception("boom");
            }
        }

        private readonly Org.Apache.Lucene.Store.Directory directory;
        private readonly Org.Apache.Lucene.Index.IndexWriterConfig conf;
        private readonly AtomicBoolean mergeAndFail;
        public AnonymousOrgApacheLuceneIndexIndexWriter1(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.IndexWriterConfig conf, AtomicBoolean mergeAndFail) : base(directory, conf)
        {
            this.directory = directory;
            this.mergeAndFail = mergeAndFail;
        }
    }

    public virtual void TestStressUpdateSameDocumentWithMergeOnGetReader()
    {
        StressUpdateSameDocumentWithMergeOnX(true);
    }

    public virtual void TestStressUpdateSameDocumentWithMergeOnCommit()
    {
        StressUpdateSameDocumentWithMergeOnX(false);
    }

    internal virtual void StressUpdateSameDocumentWithMergeOnX(bool useGetReader)
    {
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        {
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig().SetMergePolicy(new MergeOnXMergePolicy(NewMergePolicy(), useGetReader ? MergeTrigger.GET_READER : MergeTrigger.COMMIT)).SetMaxFullFlushMergeWaitMillis(10 + Random().NextInt(2000)).SetSoftDeletesField("soft_delete").SetMergeScheduler(new ConcurrentMergeScheduler())))
            {
                Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
                d1.Add(new StringField("id", "1", Field.Store.NO));
                writer.UpdateDocument(new Term("id", "1"), d1);
                writer.Commit();
                AtomicInt32 iters = new AtomicInt32(100 + Random().NextInt(TEST_NIGHTLY ? 5000 : 1000));
                AtomicInt32 numFullFlushes = new AtomicInt32(10 + Random().NextInt(TEST_NIGHTLY ? 500 : 100));
                AtomicBoolean done = new AtomicBoolean(false);
                ThreadWrapper[] threads = new ThreadWrapper[1 + Random().NextInt(4)];
                for (int i = 0; i < threads.Length; i++)
                {
                    ThreadWrapper t = new ThreadWrapper((() =>
                    {
                        try
                        {
                            while (iters.DecrementAndGet() > 0 || numFullFlushes.Get() > 0)
                            {
                                writer.UpdateDocument(new Term("id", "1"), d1);
                                if (Random().NextBoolean())
                                {
                                    writer.AddDocument(new Org.Apache.Lucene.Document.Document());
                                }
                            }
                        }
                        catch (Exception e)
                        {
                            throw new InvalidOperationException(e);
                        }
                        finally
                        {
                            done.Set(true);
                        }
                    }));
                    t.Start();
                    threads[i] = t;
                }

                try
                {
                    while (done.Get() == false)
                    {
                        if (useGetReader)
                        {
                            using (Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader())
                            {
                                AssertEquals(1, new IndexSearcher(reader).Search(new TermQuery(new Term("id", "1")), 10).totalHits.Value());
                            }
                        }
                        else
                        {
                            if (Random().NextBoolean())
                            {
                                writer.Commit();
                            }

                            using (Org.Apache.Lucene.Index.DirectoryReader @delegate = DirectoryReader.Open(directory))
                            using (Org.Apache.Lucene.Index.DirectoryReader open = new SoftDeletesDirectoryReaderWrapper(@delegate, "___soft_deletes"))
                            {
                                AssertEquals(1, new IndexSearcher(open).Search(new TermQuery(new Term("id", "1")), 10).totalHits.Value());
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter firstWriter = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        for (int i = 0; i < 5; i++)
        {
            TestIndexWriter.AddDoc(firstWriter);
            firstWriter.Flush();
        }

        Org.Apache.Lucene.Index.DirectoryReader firstReader = DirectoryReader.Open(firstWriter);
        AssertEquals(5, firstReader.Leaves().Count);
        firstReader.Dispose();
        // When this writer closes, it does not merge on commit.
        firstWriter.Dispose();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.GET_READER)).SetMaxFullFlushMergeWaitMillis(int.MaxValue);
        Org.Apache.Lucene.Index.IndexWriter writerWithMergePolicy = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        using (Org.Apache.Lucene.Index.DirectoryReader unmergedReader = DirectoryReader.Open(dir))
        {
            // No changes. GetReader doesn't trigger a merge.
            AssertEquals(5, unmergedReader.Leaves().Count);
        }

        TestIndexWriter.AddDoc(writerWithMergePolicy);
        using (Org.Apache.Lucene.Index.DirectoryReader mergedReader = DirectoryReader.Open(writerWithMergePolicy))
        {
            // Doc added, do merge on getReader.
            AssertEquals(1, mergedReader.Leaves().Count);
        }

        writerWithMergePolicy.Dispose();
        dir.Dispose();
    }

    private class MergeOnXMergePolicy : FilterMergePolicy
    {
        private readonly MergeTrigger trigger;
        private MergeOnXMergePolicy(MergePolicy @in, MergeTrigger trigger) : base(@in)
        {
            this.trigger = trigger;
        }

        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            // Optimize down to a single segment on commit
            if (mergeTrigger == trigger && segmentInfos.Count() > 1)
            {
                IList<SegmentCommitInfo> nonMergingSegments = new List();
                foreach (SegmentCommitInfo sci in segmentInfos)
                {
                    if (mergeContext.GetMergingSegments().Contains(sci) == false)
                    {
                        nonMergingSegments.Add(sci);
                    }
                }

                if (nonMergingSegments.Count > 1)
                {
                    Org.Apache.Lucene.Index.MergePolicy.MergeSpecification mergeSpecification = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
                    mergeSpecification.Add(new Org.Apache.Lucene.Index.MergePolicy.OneMerge(nonMergingSegments));
                    return mergeSpecification;
                }
            }

            return null;
        }
    }

    public virtual void TestSetDiagnostics()
    {
        LogMergePolicy logMp = NewLogMergePolicy(4);
        logMp.SetTargetSearchConcurrency(1);
        MergePolicy myMergePolicy = new AnonymousFilterMergePolicy(logMp);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(myMergePolicy).SetMaxBufferedDocs(2));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        for (int i = 0; i < 20; ++i)
        {
            w.AddDocument(doc);
        }

        w.Dispose();
        SegmentInfos si = SegmentInfos.ReadLatestCommit(dir);
        bool hasOneMergedSegment = false;
        foreach (SegmentCommitInfo sci in si)
        {
            if (IndexWriter.SOURCE_MERGE.Equals(sci.info.GetDiagnostics()[IndexWriter.SOURCE]))
            {
                AssertEquals("my_merge_policy", sci.info.GetDiagnostics()["merge_policy"]);
                hasOneMergedSegment = true;
            }
        }

        AssertTrue(hasOneMergedSegment);
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneIndexMergePolicyOneMerge : Org.Apache.Lucene.Index.MergePolicy.OneMerge
    {
        public override void SetMergeInfo(SegmentCommitInfo info)
        {
            base.SetMergeInfo(info);
            info.info.AddDiagnostics(Collections.SingletonMap("merge_policy", "my_merge_policy"));
        }
    }

    private sealed class AnonymousFilterMergePolicy : FilterMergePolicy
    {
        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            return WrapSpecification(base.FindMerges(mergeTrigger, segmentInfos, mergeContext));
        }

        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            return WrapSpecification(base.FindFullFlushMerges(mergeTrigger, segmentInfos, mergeContext));
        }

        private Org.Apache.Lucene.Index.MergePolicy.MergeSpecification WrapSpecification(Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec)
        {
            if (spec == null)
            {
                return null;
            }

            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification newSpec = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
            foreach (Org.Apache.Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
            {
                newSpec.Add(new AnonymousOrgApacheLuceneIndexMergePolicyOneMerge(merge));
            }

            return newSpec;
        }
    }

    private sealed class MockAssertFileExistIndexInput : IndexInput
    {
        private readonly string name;
        private readonly IndexInput @delegate;
        private readonly System.IO.DirectoryInfo filePath;
        public MockAssertFileExistIndexInput(string name, IndexInput @delegate, System.IO.DirectoryInfo filePath) : base("MockAssertFileExistIndexInput(name=" + name + " delegate=" + @delegate + ")")
        {
            this.name = name;
            this.@delegate = @delegate;
            this.filePath = filePath;
        }

        private void CheckFileExist()
        {
            if (Files.Exists(filePath) == false)
            {
                throw new System.IO.FileNotFoundException(filePath.ToString());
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

        public override long GetFilePointer()
        {
            return @delegate.GetFilePointer();
        }

        public override void Seek(long pos)
        {
            CheckFileExist();
            @delegate.Seek(pos);
        }

        public override long Length()
        {
            return @delegate.Length();
        }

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
        System.IO.DirectoryInfo path = CreateTempDir("testForceMergeDVUpdateFileWithConcurrentFlush");
        Org.Apache.Lucene.Store.Directory mockDirectory = new AnonymousFilterDirectory(NewFSDirectory(path), path);
        MergePolicy mockMergePolicy = new OneMergeWrappingMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", MatchAllDocsQuery.New(), new AnonymousLogDocMergePolicy()), ((merge) => new AnonymousOrgApacheLuceneIndexMergePolicyOneMerge1(merge.segments, waitForInitMergeReader, waitForDVUpdate)));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(mockDirectory, NewIndexWriterConfig().SetMergePolicy(mockMergePolicy).SetSoftDeletesField("soft_delete"));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Flush();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        Org.Apache.Lucene.Document.Field field = new NumericDocValuesField("soft_delete", 1);
        writer.SoftUpdateDocument(new Term("id", "2"), doc, field);
        writer.Flush();
        ThreadWrapper t = new ThreadWrapper((() =>
        {
            try
            {
                writer.ForceMerge(1);
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(e);
            }
            finally
            {
                waitForMergeFinished.CountDown();
            }
        }));
        t.Start();
        waitForInitMergeReader.Await();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "3", Field.Store.YES));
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
        public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            IndexInput indexInput = base.OpenInput(name, context);
            return new MockAssertFileExistIndexInput(name, indexInput, path.Resolve(name));
        }

        private readonly Org.Apache.Lucene.Store.Directory @in;
        private readonly System.IO.DirectoryInfo path;
        public AnonymousFilterDirectory(Org.Apache.Lucene.Store.Directory @in, System.IO.DirectoryInfo path) : base(@in)
        {
            this.path = path;
        }
    }

    private sealed class AnonymousLogDocMergePolicy : LogDocMergePolicy
    {
        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            // only allow force merge
            return null;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexMergePolicyOneMerge1 : MergePolicy.OneMerge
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
            catch (InterruptedException e)
            {
                throw new InvalidOperationException(e);
            }

            return base.WrapForMerge(reader);
        }

        private readonly object arg1;
        private readonly CountDownLatch waitForInitMergeReader;
        private readonly CountDownLatch waitForDVUpdate;
        public AnonymousOrgApacheLuceneIndexMergePolicyOneMerge1(object arg1, CountDownLatch waitForInitMergeReader, CountDownLatch waitForDVUpdate) : base(arg1)
        {
            this.waitForInitMergeReader = waitForInitMergeReader;
            this.waitForDVUpdate = waitForDVUpdate;
        }
    }

    public virtual void TestMergeDVUpdateFileOnGetReaderWithConcurrentFlush()
    {
        CountDownLatch waitForInitMergeReader = new CountDownLatch(1);
        CountDownLatch waitForDVUpdate = new CountDownLatch(1);
        System.IO.DirectoryInfo path = CreateTempDir("testMergeDVUpdateFileOnGetReaderWithConcurrentFlush");
        Org.Apache.Lucene.Store.Directory mockDirectory = new AnonymousFilterDirectory1(NewFSDirectory(path), path);
        Org.Apache.Lucene.Index.IndexWriter firstWriter = new Org.Apache.Lucene.Index.IndexWriter(mockDirectory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        firstWriter.AddDocument(doc);
        firstWriter.Flush();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        firstWriter.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        Org.Apache.Lucene.Document.Field field = new NumericDocValuesField("soft_delete", 1);
        firstWriter.SoftUpdateDocument(new Term("id", "2"), doc, field);
        firstWriter.Flush();
        Org.Apache.Lucene.Index.DirectoryReader firstReader = DirectoryReader.Open(firstWriter);
        AssertEquals(2, firstReader.Leaves().Count);
        firstReader.Dispose();
        firstWriter.Dispose();
        ConcurrentMergeScheduler mockConcurrentMergeScheduler = new AnonymousConcurrentMergeScheduler(waitForInitMergeReader, waitForDVUpdate);
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.GET_READER)).SetMaxFullFlushMergeWaitMillis(int.MaxValue).SetMergeScheduler(mockConcurrentMergeScheduler);
        Org.Apache.Lucene.Index.IndexWriter writerWithMergePolicy = new Org.Apache.Lucene.Index.IndexWriter(mockDirectory, iwc);
        ThreadWrapper t = new ThreadWrapper((() =>
        {
            try
            {
                waitForInitMergeReader.Await();
                Org.Apache.Lucene.Document.Document updateDoc = new Org.Apache.Lucene.Document.Document();
                updateDoc.Add(new StringField("id", "2", Field.Store.YES));
                updateDoc.Add(new StringField("version", "3", Field.Store.YES));
                Org.Apache.Lucene.Document.Field softDeleteField = new NumericDocValuesField("soft_delete", 1);
                writerWithMergePolicy.SoftUpdateDocument(new Term("id", "2"), updateDoc, softDeleteField);
                Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writerWithMergePolicy, true, false);
                reader.Dispose();
                waitForDVUpdate.CountDown();
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(e);
            }
        }));
        t.Start();
        using (Org.Apache.Lucene.Index.DirectoryReader mergedReader = DirectoryReader.Open(writerWithMergePolicy))
        {
            AssertEquals(1, mergedReader.Leaves().Count);
        }

        writerWithMergePolicy.Dispose();
        mockDirectory.Dispose();
    }

    private sealed class AnonymousFilterDirectory1 : FilterDirectory
    {
        public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            IndexInput indexInput = base.OpenInput(name, context);
            return new MockAssertFileExistIndexInput(name, indexInput, path.Resolve(name));
        }

        private readonly Org.Apache.Lucene.Store.Directory @in;
        private readonly System.IO.DirectoryInfo path;
        public AnonymousFilterDirectory1(Org.Apache.Lucene.Store.Directory @in, System.IO.DirectoryInfo path) : base(@in)
        {
            this.path = path;
        }
    }

    private sealed class AnonymousConcurrentMergeScheduler : ConcurrentMergeScheduler
    {
        public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
        {
            waitForInitMergeReader.CountDown();
            try
            {
                waitForDVUpdate.Await();
            }
            catch (InterruptedException e)
            {
                throw new InvalidOperationException(e);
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
        System.IO.DirectoryInfo path = CreateTempDir("testMergeDVUpdateFileOnCommitWithConcurrentFlush");
        Org.Apache.Lucene.Store.Directory mockDirectory = new AnonymousFilterDirectory2(NewFSDirectory(path), path);
        Org.Apache.Lucene.Index.IndexWriter firstWriter = new Org.Apache.Lucene.Index.IndexWriter(mockDirectory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        firstWriter.AddDocument(doc);
        firstWriter.Flush();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        firstWriter.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        Org.Apache.Lucene.Document.Field field = new NumericDocValuesField("soft_delete", 1);
        firstWriter.SoftUpdateDocument(new Term("id", "2"), doc, field);
        firstWriter.Flush();
        Org.Apache.Lucene.Index.DirectoryReader firstReader = DirectoryReader.Open(firstWriter);
        AssertEquals(2, firstReader.Leaves().Count);
        firstReader.Dispose();
        firstWriter.Dispose();
        ConcurrentMergeScheduler mockConcurrentMergeScheduler = new AnonymousConcurrentMergeScheduler1(waitForInitMergeReader, waitForDVUpdate);
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new MergeOnXMergePolicy(NewMergePolicy(), MergeTrigger.COMMIT)).SetMaxFullFlushMergeWaitMillis(int.MaxValue).SetMergeScheduler(mockConcurrentMergeScheduler);
        Org.Apache.Lucene.Index.IndexWriter writerWithMergePolicy = new Org.Apache.Lucene.Index.IndexWriter(mockDirectory, iwc);
        ThreadWrapper t = new ThreadWrapper((() =>
        {
            try
            {
                waitForInitMergeReader.Await();
                Org.Apache.Lucene.Document.Document updateDoc = new Org.Apache.Lucene.Document.Document();
                updateDoc.Add(new StringField("id", "2", Field.Store.YES));
                updateDoc.Add(new StringField("version", "3", Field.Store.YES));
                Org.Apache.Lucene.Document.Field softDeleteField = new NumericDocValuesField("soft_delete", 1);
                writerWithMergePolicy.SoftUpdateDocument(new Term("id", "2"), updateDoc, softDeleteField);
                Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writerWithMergePolicy, true, false);
                reader.Dispose();
                waitForDVUpdate.CountDown();
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(e);
            }
        }));
        t.Start();
        writerWithMergePolicy.Commit();
        AssertEquals(2, writerWithMergePolicy.GetSegmentCount());
        writerWithMergePolicy.Dispose();
        mockDirectory.Dispose();
    }

    private sealed class AnonymousFilterDirectory2 : FilterDirectory
    {
        public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            IndexInput indexInput = base.OpenInput(name, context);
            return new MockAssertFileExistIndexInput(name, indexInput, path.Resolve(name));
        }

        private readonly Org.Apache.Lucene.Store.Directory @in;
        private readonly System.IO.DirectoryInfo path;
        public AnonymousFilterDirectory2(Org.Apache.Lucene.Store.Directory @in, System.IO.DirectoryInfo path) : base(@in)
        {
            this.path = path;
        }
    }

    private sealed class AnonymousConcurrentMergeScheduler1 : ConcurrentMergeScheduler
    {
        public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
        {
            waitForInitMergeReader.CountDown();
            try
            {
                waitForDVUpdate.Await();
            }
            catch (InterruptedException e)
            {
                throw new InvalidOperationException(e);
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
        System.IO.DirectoryInfo path = CreateTempDir("testForceMergeWithPendingHardAndSoftDeleteFile");
        Org.Apache.Lucene.Store.Directory mockDirectory = new AnonymousFilterDirectory3(NewFSDirectory(path), path);
        MergePolicy mockMergePolicy = new OneMergeWrappingMergePolicy(new AnonymousTieredMergePolicy(), ((merge) => new MergePolicy.OneMerge(merge.segments)));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(mockDirectory, NewIndexWriterConfig().SetMergePolicy(mockMergePolicy));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "3", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "4", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "5", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        writer.UpdateDocument(new Term("id", "2"), doc);
        writer.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "3", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        writer.UpdateDocument(new Term("id", "3"), doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "4", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        Org.Apache.Lucene.Document.Field field = new NumericDocValuesField("soft_delete", 1);
        writer.SoftUpdateDocument(new Term("id", "4"), doc, field);
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader(true, false);
        reader.Dispose();
        writer.Commit();
        writer.ForceMerge(1);
        writer.Dispose();
        mockDirectory.Dispose();
    }

    private sealed class AnonymousFilterDirectory3 : FilterDirectory
    {
        public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            IndexInput indexInput = base.OpenInput(name, context);
            return new MockAssertFileExistIndexInput(name, indexInput, path.Resolve(name));
        }

        private readonly Org.Apache.Lucene.Store.Directory @in;
        private readonly System.IO.DirectoryInfo path;
        public AnonymousFilterDirectory3(Org.Apache.Lucene.Store.Directory @in, System.IO.DirectoryInfo path) : base(@in)
        {
            this.path = path;
        }
    }

    private sealed class AnonymousTieredMergePolicy : TieredMergePolicy
    {
        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            // only allow force merge
            return null;
        }
    }
}
