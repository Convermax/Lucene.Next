using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.MergePolicy;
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
public class TestTieredMergePolicy : BaseMergePolicyTestCase
{
    public override TieredMergePolicy MergePolicy()
    {
        return NewTieredMergePolicy();
    }

    protected override void AssertSegmentInfos(MergePolicy policy, SegmentInfos infos)
    {
        TieredMergePolicy tmp = (TieredMergePolicy)(policy);
        long maxMergedSegmentBytes = (long)((tmp.GetMaxMergedSegmentMB() * 1024 * 1024));
        long minSegmentBytes = long.MaxValue;
        int totalDelCount = 0;
        int totalMaxDoc = 0;
        long totalBytes = 0;
        IList<long> segmentSizes = new List();
        foreach (SegmentCommitInfo sci in infos)
        {
            totalDelCount += sci.GetDelCount();
            totalMaxDoc += sci.info.MaxDoc();
            long byteSize = sci.SizeInBytes();
            double liveRatio = 1 - (double)(sci.GetDelCount()) / sci.info.MaxDoc();
            long weightedByteSize = (long)((liveRatio * byteSize));
            totalBytes += weightedByteSize;
            segmentSizes.Add(weightedByteSize);
            minSegmentBytes = Math.Min(minSegmentBytes, weightedByteSize);
        }

        Collections.Sort(segmentSizes);
        double delPercentage = 100 * totalDelCount / totalMaxDoc;
        AssertTrue("Percentage of deleted docs " + delPercentage + " is larger than the target: " + tmp.GetDeletesPctAllowed(), delPercentage <= tmp.GetDeletesPctAllowed());
        long levelSizeBytes = Math.Max(minSegmentBytes, (long)((tmp.GetFloorSegmentMB() * 1024 * 1024)));
        long bytesLeft = totalBytes;
        double allowedSegCount = 0;
        IList<long> biggestSegments = segmentSizes;
        if (biggestSegments.Count > tmp.GetTargetSearchConcurrency() - 1)
        {
            biggestSegments = biggestSegments.SubList(biggestSegments.Count - tmp.GetTargetSearchConcurrency() + 1, biggestSegments.Count);
        }

        // Allow whole segments for the targetSearchConcurrency-1 biggest segments
        foreach (long size in biggestSegments)
        {
            bytesLeft -= size;
            allowedSegCount++;
        }

        // size divided by 2 don't need merging anymore
        int mergeFactor = (int)(Math.Min(tmp.GetSegmentsPerTier(), tmp.GetMaxMergeAtOnce()));
        while (true)
        {
            double segCountLevel = bytesLeft / (double)(levelSizeBytes);
            if (segCountLevel <= tmp.GetSegmentsPerTier() || levelSizeBytes >= maxMergedSegmentBytes / 2)
            {
                allowedSegCount += Math.Ceil(segCountLevel);
                break;
            }

            allowedSegCount += tmp.GetSegmentsPerTier();
            bytesLeft -= tmp.GetSegmentsPerTier() * levelSizeBytes;
            levelSizeBytes = Math.Min(levelSizeBytes * mergeFactor, maxMergedSegmentBytes / 2);
        }

        allowedSegCount = Math.Max(allowedSegCount, tmp.GetSegmentsPerTier());
        // enough
        bool hasBalancedMerges = false;
        for (int i = 0; i < segmentSizes.Count - mergeFactor; ++i)
        {
            long maxMergeSegmentSize = segmentSizes[i + mergeFactor - 1];
            if (maxMergeSegmentSize >= maxMergedSegmentBytes / 2)
            {
                break;
            }

            long totalMergeSize = 0;
            for (int j = 0; j < i + mergeFactor; ++j)
            {
                totalMergeSize += segmentSizes[j];
            }

            if (maxMergedSegmentBytes * 1.5 <= totalMergeSize)
            {
                hasBalancedMerges = true;
                break;
            }
        }

        // should be 2 segments to merge
        int maxDocsPerSegment = tmp.GetMaxAllowedDocs(infos.TotalMaxDoc(), totalDelCount);
        IList<int> segmentDocs = infos.AsList().Stream().Map(((info) => info.info.MaxDoc() - info.GetDelCount())).Sorted().ToList();
        bool eligibleDocsMerge = segmentDocs.Count >= 2 && segmentDocs[0] + segmentDocs[1] < maxDocsPerSegment;
        int numSegments = infos.AsList().Count;
        AssertTrue(String.Format(Locale.ROOT, "mergeFactor=%d minSegmentBytes=%,d maxMergedSegmentBytes=%,d segmentsPerTier=%g maxMergeAtOnce=%d numSegments=%d allowed=%g totalBytes=%,d delPercentage=%g deletesPctAllowed=%g targetNumSegments=%d", mergeFactor, minSegmentBytes, maxMergedSegmentBytes, tmp.GetSegmentsPerTier(), tmp.GetMaxMergeAtOnce(), numSegments, allowedSegCount, totalBytes, delPercentage, tmp.GetDeletesPctAllowed(), tmp.GetTargetSearchConcurrency()), numSegments <= allowedSegCount || hasBalancedMerges == false || eligibleDocsMerge == false);
    }

    protected override void AssertMerge(MergePolicy policy, Org.Apache.Lucene.Index.MergePolicy.MergeSpecification merges)
    {
        TieredMergePolicy tmp = (TieredMergePolicy)(policy);
        int mergeFactor = (int)(Math.Min(tmp.GetMaxMergeAtOnce(), tmp.GetSegmentsPerTier()));
        foreach (Org.Apache.Lucene.Index.MergePolicy.OneMerge merge in merges.merges)
        {
            AssertTrue(merge.segments.Count <= mergeFactor);
        }
    }

    public virtual void TestForceMergeDeletes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        TieredMergePolicy tmp = NewTieredMergePolicy();
        conf.SetMergePolicy(tmp);
        conf.SetMaxBufferedDocs(4);
        tmp.SetMaxMergeAtOnce(100);
        tmp.SetSegmentsPerTier(100);
        tmp.SetDeletesPctAllowed(50);
        tmp.SetForceMergeDeletesPctAllowed(30);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        for (int i = 0; i < 80; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "aaa " + (i % 4), Field.Store.NO));
            w.AddDocument(doc);
        }

        AssertEquals(80, w.GetDocStats().maxDoc);
        AssertEquals(80, w.GetDocStats().numDocs);
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: delete docs");
        }

        w.DeleteDocuments(new Term("content", "0"));
        w.ForceMergeDeletes();
        AssertEquals(80, w.GetDocStats().maxDoc);
        AssertEquals(60, w.GetDocStats().numDocs);
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: forceMergeDeletes2");
        }

        ((TieredMergePolicy)(w.GetConfig().GetMergePolicy())).SetForceMergeDeletesPctAllowed(10);
        w.ForceMergeDeletes();
        AssertEquals(60, w.GetDocStats().maxDoc);
        AssertEquals(60, w.GetDocStats().numDocs);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestPartialMerge()
    {
        int num = AtLeast(10);
        for (int iter = 0; iter < num; iter++)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: iter=" + iter);
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.SetMergeScheduler(new SerialMergeScheduler());
            TieredMergePolicy tmp = NewTieredMergePolicy();
            conf.SetMergePolicy(tmp);
            conf.SetMaxBufferedDocs(2);
            tmp.SetMaxMergeAtOnce(3);
            tmp.SetSegmentsPerTier(6);
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
            int maxCount = 0;
            int numDocs = TestUtil.NextInt(Random(), 20, 100);
            for (int i = 0; i < numDocs; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewTextField("content", "aaa " + (i % 4), Field.Store.NO));
                w.AddDocument(doc);
                int count = w.GetSegmentCount();
                maxCount = Math.Max(count, maxCount);
                AssertTrue("count=" + count + " maxCount=" + maxCount, count >= maxCount - 3);
            }

            w.Flush(true, true);
            int segmentCount = w.GetSegmentCount();
            int targetCount = TestUtil.NextInt(Random(), 1, segmentCount);
            if (VERBOSE)
            {
                System.@out.Println("TEST: merge to " + targetCount + " segs (current count=" + segmentCount + ")");
            }

            w.ForceMerge(targetCount);
            double maxSegmentSize = Math.Max(tmp.GetMaxMergedSegmentMB(), tmp.GetFloorSegmentMB());
            long max125Pct = (long)(((maxSegmentSize * 1024 * 1024) * 1.25));
            // should be > 125% of max seg size.
            if (targetCount == 1)
            {
                AssertEquals("Should have merged down to one segment", targetCount, w.GetSegmentCount());
            }
            else
            {
                //    as long as they're all < 125% max seg size, that's valid.
                foreach (SegmentCommitInfo info in w.CloneSegmentInfos())
                {
                    AssertTrue("No segment should be more than 125% of max segment size ", max125Pct >= info.SizeInBytes());
                }
            }

            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestForceMergeDeletesMaxSegSize()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        TieredMergePolicy tmp = new TieredMergePolicy();
        tmp.SetMaxMergedSegmentMB(0.01);
        tmp.SetForceMergeDeletesPctAllowed(0);
        conf.SetMergePolicy(tmp);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        int numDocs = AtLeast(200);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            doc.Add(NewTextField("content", "aaa " + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(numDocs, r.MaxDoc());
        AssertEquals(numDocs, r.NumDocs());
        r.Dispose();
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: delete doc");
        }

        w.DeleteDocuments(new Term("id", "" + (42 + 17)));
        r = DirectoryReader.Open(w);
        AssertEquals(numDocs, r.MaxDoc());
        AssertEquals(numDocs - 1, r.NumDocs());
        r.Dispose();
        w.ForceMergeDeletes();
        r = DirectoryReader.Open(w);
        AssertEquals(numDocs - 1, r.MaxDoc());
        AssertEquals(numDocs - 1, r.NumDocs());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // default, so ensure that this works.
    public virtual void TestForcedMergesRespectSegSize()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        TieredMergePolicy tmp = new TieredMergePolicy();
        // of how big a segment _can_ get, so set it to prevent merges on commit.
        double mbSize = 0.004;
        long maxSegBytes = (long)(((1024 * 1024)));
        // don't really reflect the number for original merges.
        tmp.SetMaxMergedSegmentMB(mbSize);
        conf.SetMaxBufferedDocs(100);
        conf.SetMergePolicy(tmp);
        conf.SetMergeScheduler(new SerialMergeScheduler());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        int numDocs = AtLeast(2400);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            doc.Add(NewTextField("content", "aaa " + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.Commit();
        // These should be no-ops on an index with no deletions and segments are pretty big.
        IList<string> segNamesBefore = GetSegmentNames(w);
        w.ForceMergeDeletes();
        // There should have been no merges.
        CheckSegmentsInExpectations(w, segNamesBefore, false);
        w.ForceMerge(int.MaxValue);
        CheckSegmentsInExpectations(w, segNamesBefore, true);
        CheckSegmentSizeNotExceeded(w.CloneSegmentInfos(), maxSegBytes);
        // > no deleted docs left.
        int remainingDocs = numDocs - DeletePctDocsFromEachSeg(w, Random().NextInt(5) + 12, true);
        w.ForceMergeDeletes();
        w.Commit();
        CheckSegmentSizeNotExceeded(w.CloneSegmentInfos(), maxSegBytes);
        AssertFalse("There should be no deleted docs in the index.", w.HasDeletions());
        // has had more than 10% of its docs deleted.
        segNamesBefore = GetSegmentNames(w);
        int deletedThisPass = DeletePctDocsFromEachSeg(w, Random().NextInt(4) + 3, false);
        w.ForceMergeDeletes();
        remainingDocs -= deletedThisPass;
        // There should have been no merges
        CheckSegmentsInExpectations(w, segNamesBefore, false);
        AssertEquals("NumDocs should reflect removed documents ", remainingDocs, w.GetDocStats().numDocs);
        AssertTrue("Should still be deleted docs in the index", w.GetDocStats().numDocs < w.GetDocStats().maxDoc);
        // Will change for LUCENE-8236
        w.ForceMerge(int.MaxValue);
        CheckSegmentSizeNotExceeded(w.CloneSegmentInfos(), maxSegBytes);
        // segment.
        w.ForceMerge(1);
        AssertEquals("There should be exactly one segment now", 1, w.GetSegmentCount());
        AssertEquals("maxDoc and numDocs should be identical", w.GetDocStats().numDocs, w.GetDocStats().maxDoc);
        AssertEquals("There should be an exact number of documents in that one segment", remainingDocs, w.GetDocStats().numDocs);
        // Delete 5% and expunge, should be no change.
        segNamesBefore = GetSegmentNames(w);
        remainingDocs -= DeletePctDocsFromEachSeg(w, Random().NextInt(5) + 1, false);
        w.ForceMergeDeletes();
        CheckSegmentsInExpectations(w, segNamesBefore, false);
        AssertEquals("There should still be only one segment. ", 1, w.GetSegmentCount());
        AssertTrue("The segment should have deleted documents", w.GetDocStats().numDocs < w.GetDocStats().maxDoc);
        // back to one segment so deletePctDocsFromEachSeg still works
        w.ForceMerge(1);
        // Test singleton merge for expungeDeletes
        remainingDocs -= DeletePctDocsFromEachSeg(w, Random().NextInt(5) + 20, true);
        w.ForceMergeDeletes();
        AssertEquals("There should still be only one segment. ", 1, w.GetSegmentCount());
        AssertEquals("The segment should have no deleted documents", w.GetDocStats().numDocs, w.GetDocStats().maxDoc);
        // one.
        AssertTrue("Our single segment should have quite a few docs", w.GetDocStats().numDocs > 1000);
        deletedThisPass = DeletePctDocsFromEachSeg(w, (w.GetDocStats().numDocs * 60) / 100, true);
        remainingDocs -= deletedThisPass;
        for (int i = 0; i < 50; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + (i + numDocs), Field.Store.NO));
            doc.Add(NewTextField("content", "aaa " + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        // want to trigger merge no matter what.
        w.Commit();
        AssertEquals("There should be exactly one very large and one small segment", 2, w.CloneSegmentInfos().Count);
        SegmentCommitInfo info0 = w.CloneSegmentInfos().Info(0);
        SegmentCommitInfo info1 = w.CloneSegmentInfos().Info(1);
        int largeSegDocCount = Math.Max(info0.info.MaxDoc(), info1.info.MaxDoc());
        int smallSegDocCount = Math.Min(info0.info.MaxDoc(), info1.info.MaxDoc());
        AssertEquals("The large segment should have a bunch of docs", largeSegDocCount, remainingDocs);
        AssertEquals("Small segment should have fewer docs", smallSegDocCount, 50);
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Returns how many segments are in the index after applying all merges from the {@code spec} to
    /// an index with {@code startingSegmentCount} segments
    /// </summary>
    private int PostMergesSegmentCount(int startingSegmentCount, Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec)
    {
        int count = startingSegmentCount;
        // remove the segments that are merged away
        foreach (var merge in spec.merges)
        {
            count -= merge.segments.Count;
        }

        // add one for each newly merged segment
        count += spec.merges.Count;
        return count;
    }

    // than the configured maxMergedSegmentSizeMb
    private static void AssertMaxMergedSize(Org.Apache.Lucene.Index.MergePolicy.MergeSpecification specification, double maxMergedSegmentSizeMB, double indexTotalSizeInMB, int maxMergedSegmentCount)
    {
        // too-large (> maxMergedSegmentMB) merged segments.
        double maxMBPerSegment = indexTotalSizeInMB / maxMergedSegmentCount;
        foreach (Org.Apache.Lucene.Index.MergePolicy.OneMerge merge in specification.merges)
        {
            // compute total size of all segments being merged
            long mergeTotalSizeInBytes = 0;
            foreach (var segment in merge.segments)
            {
                mergeTotalSizeInBytes += segment.SizeInBytes();
            }

            // TODO: drop this fudge factor back down to 25% -- TooMuchFudgeException!
            long limitBytes = (long)((1024 * 1024 * Math.Max(maxMBPerSegment, maxMergedSegmentSizeMB) * 1.5));
            AssertTrue("mergeTotalSizeInBytes=" + mergeTotalSizeInBytes + " limitBytes=" + limitBytes + " maxMergedSegmentSizeMb=" + maxMergedSegmentSizeMB, mergeTotalSizeInBytes < limitBytes);
        }
    }

    // of LUCENE-7976, so we ensure that it only does the minimum number of merges here.
    public virtual void TestForcedMergesUseLeastNumberOfMerges()
    {
        TieredMergePolicy tmp = new TieredMergePolicy();
        double oneSegmentSizeMB = 1;
        double maxMergedSegmentSizeMB = 10 * oneSegmentSizeMB;
        tmp.SetMaxMergedSegmentMB(maxMergedSegmentSizeMB);
        if (VERBOSE)
        {
            System.@out.Printf(Locale.ROOT, "TEST: maxMergedSegmentSizeMB=%.2f%n", maxMergedSegmentSizeMB);
        }

        // create simulated 30 segment index where each segment is 1 MB
        SegmentInfos infos = new SegmentInfos(Version.LATEST.major);
        int segmentCount = 30;
        for (int j = 0; j < segmentCount; j++)
        {
            infos.Add(MakeSegmentCommitInfo("_" + j, 1000, 0, oneSegmentSizeMB, IndexWriter.SOURCE_MERGE));
        }

        double indexTotalSizeMB = segmentCount * oneSegmentSizeMB;
        int maxSegmentCountAfterForceMerge = Random().NextInt(10) + 3;
        if (VERBOSE)
        {
            System.@out.Println("TEST: maxSegmentCountAfterForceMerge=" + maxSegmentCountAfterForceMerge);
        }

        Org.Apache.Lucene.Index.MergePolicy.MergeSpecification specification = tmp.FindForcedMerges(infos, maxSegmentCountAfterForceMerge, SegmentsToMerge(infos), new MockMergeContext(SegmentCommitInfo.GetDelCount()));
        if (VERBOSE)
        {
            System.@out.Println("TEST: specification=" + specification);
        }

        AssertMaxMergedSize(specification, maxMergedSegmentSizeMB, indexTotalSizeMB, maxSegmentCountAfterForceMerge);
        // TODO: change this to a <= equality like the last assert below?
        AssertEquals(maxSegmentCountAfterForceMerge, PostMergesSegmentCount(infos.Count, specification));
        // now create many segments index, containing 0.1 MB sized segments
        infos = new SegmentInfos(Version.LATEST.major);
        int manySegmentsCount = AtLeast(100);
        if (VERBOSE)
        {
            System.@out.Println("TEST: manySegmentsCount=" + manySegmentsCount);
        }

        oneSegmentSizeMB = 0.1;
        for (int j = 0; j < manySegmentsCount; j++)
        {
            infos.Add(MakeSegmentCommitInfo("_" + j, 1000, 0, oneSegmentSizeMB, IndexWriter.SOURCE_MERGE));
        }

        indexTotalSizeMB = manySegmentsCount * oneSegmentSizeMB;
        specification = tmp.FindForcedMerges(infos, maxSegmentCountAfterForceMerge, SegmentsToMerge(infos), new MockMergeContext(SegmentCommitInfo.GetDelCount()));
        if (VERBOSE)
        {
            System.@out.Println("TEST: specification=" + specification);
        }

        AssertMaxMergedSize(specification, maxMergedSegmentSizeMB, indexTotalSizeMB, maxSegmentCountAfterForceMerge);
        AssertTrue(PostMergesSegmentCount(infos.Count, specification) >= maxSegmentCountAfterForceMerge);
    }

    // merges while merges are ongoing.
    public virtual void TestForcedMergeWithPending()
    {
        TieredMergePolicy tmp = new TieredMergePolicy();
        double maxSegmentSize = 10;
        tmp.SetMaxMergedSegmentMB(maxSegmentSize);
        SegmentInfos infos = new SegmentInfos(Version.LATEST.major);
        for (int j = 0; j < 30; ++j)
        {
            infos.Add(MakeSegmentCommitInfo("_" + j, 1000, 0, 1, IndexWriter.SOURCE_MERGE));
        }

        MockMergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        mergeContext.SetMergingSegments(Collections.Singleton(infos.AsList()[0]));
        int expectedCount = Random().NextInt(10) + 3;
        Org.Apache.Lucene.Index.MergePolicy.MergeSpecification specification = tmp.FindForcedMerges(infos, expectedCount, SegmentsToMerge(infos), mergeContext);
        // would have been the final merge, so we check that it was prevented.
        AssertNull(specification);
    }

    private static Dictionary<SegmentCommitInfo, bool> SegmentsToMerge(SegmentInfos infos)
    {
        Dictionary<SegmentCommitInfo, bool> segmentsToMerge = new Dictionary();
        foreach (SegmentCommitInfo info in infos)
        {
            segmentsToMerge.Put(info, true);
        }

        return segmentsToMerge;
    }

    internal virtual void CheckSegmentsInExpectations(Org.Apache.Lucene.Index.IndexWriter w, IList<string> segNamesBefore, bool twoMayHaveBeenMerged)
    {
        IList<string> segNamesAfter = GetSegmentNames(w);
        if (twoMayHaveBeenMerged == false || segNamesAfter.Count == segNamesBefore.Count)
        {
            if (segNamesAfter.Count != segNamesBefore.Count)
            {
                Fail("Segment lists different sizes!: " + segNamesBefore + " After list: " + segNamesAfter);
            }

            if (segNamesAfter.ContainsAll(segNamesBefore) == false)
            {
                Fail("Segment lists should be identical: " + segNamesBefore + " After list: " + segNamesAfter);
            }

            return;
        }

        // Two segments in the before list have been merged into one segment in the after list.
        if (segNamesAfter.Count != segNamesBefore.Count - 1)
        {
            Fail("forceMerge didn't merge a small and large segment into one segment as expected: " + segNamesBefore + " After list: " + segNamesAfter);
        }

        // before.
        IList<string> testBefore = new List(segNamesBefore);
        IList<string> testAfter = new List(segNamesAfter);
        testBefore.RemoveAll(segNamesAfter);
        testAfter.RemoveAll(segNamesBefore);
        if (testBefore.Count != 2 || testAfter.Count != 1)
        {
            Fail("Expected two unique 'before' segments and one unique 'after' segment: " + segNamesBefore + " After list: " + segNamesAfter);
        }
    }

    internal virtual IList<string> GetSegmentNames(Org.Apache.Lucene.Index.IndexWriter w)
    {
        IList<string> names = new List();
        foreach (SegmentCommitInfo info in w.CloneSegmentInfos())
        {
            names.Add(info.info.name);
        }

        return names;
    }

    // Deletes some docs from each segment
    internal virtual int DeletePctDocsFromEachSeg(Org.Apache.Lucene.Index.IndexWriter w, int pct, bool roundUp)
    {
        IndexReader reader = DirectoryReader.Open(w);
        IList<Term> toDelete = new List();
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            toDelete.AddAll(GetRandTerms(ctx, pct, roundUp));
        }

        reader.Dispose();
        Term[] termsToDel = new Term[toDelete.Count];
        toDelete.ToArray(termsToDel);
        w.DeleteDocuments(termsToDel);
        w.Commit();
        return toDelete.Count;
    }

    // pass "true" for roundUp, tests that want to be sure they're under some limit pass false.
    private IList<Term> GetRandTerms(LeafReaderContext ctx, int pct, bool roundUp)
    {
        AssertFalse("This method assumes no deleted documents", ctx.Reader().HasDeletions());
        // we expect
        IList<Term> ret = new List(100);
        double numDocs = ctx.Reader().NumDocs();
        double tmp = (numDocs * (double)(pct)) / 100;
        if (tmp <= 1)
        {
            // Charlie"
            return ret;
        }

        int mod = (int)((numDocs / tmp));
        if (mod == 0)
            return ret;
        Terms terms = ctx.Reader().Terms("id");
        Org.Apache.Lucene.Index.TermsEnum iter = terms.GetEnumerator();
        int counter = 0;
        // our target if we add another doc.
        int lim = (int)((numDocs * (double)(pct) / 100));
        if (roundUp)
            ++lim;
        for (BytesRef br = iter.Next(); br != null && ret.Count < lim; br = iter.Next())
        {
            if ((counter % mod) == 0)
            {
                ret.Add(new Term("id", br));
            }

            ++counter;
        }

        return ret;
    }

    private void CheckSegmentSizeNotExceeded(SegmentInfos infos, long maxSegBytes)
    {
        foreach (SegmentCommitInfo info in infos)
        {
            // info.getDelCount() <= docLim);
            AssertTrue("Found an unexpectedly large segment: " + info.ToString(), info.SizeInBytes() <= maxSegBytes);
        }
    }

    private static readonly double EPSILON = 1E-14;
    public virtual void TestSetters()
    {
        TieredMergePolicy tmp = new TieredMergePolicy();
        tmp.SetMaxMergedSegmentMB(0.5);
        AssertEquals(0.5, tmp.GetMaxMergedSegmentMB(), EPSILON);
        tmp.SetMaxMergedSegmentMB(Double.POSITIVE_INFINITY);
        AssertEquals(long.MaxValue / 1024 / 1024, tmp.GetMaxMergedSegmentMB(), EPSILON * long.MaxValue);
        tmp.SetMaxMergedSegmentMB(long.MaxValue / 1024 / 1024);
        AssertEquals(long.MaxValue / 1024 / 1024, tmp.GetMaxMergedSegmentMB(), EPSILON * long.MaxValue);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            tmp.SetMaxMergedSegmentMB(-2);
        }));
        tmp.SetFloorSegmentMB(2);
        AssertEquals(2, tmp.GetFloorSegmentMB(), EPSILON);
        tmp.SetFloorSegmentMB(Double.POSITIVE_INFINITY);
        AssertEquals(long.MaxValue / 1024 / 1024, tmp.GetFloorSegmentMB(), EPSILON * long.MaxValue);
        tmp.SetFloorSegmentMB(long.MaxValue / 1024 / 1024);
        AssertEquals(long.MaxValue / 1024 / 1024, tmp.GetFloorSegmentMB(), EPSILON * long.MaxValue);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            tmp.SetFloorSegmentMB(-2);
        }));
        tmp.SetMaxCFSSegmentSizeMB(2);
        AssertEquals(2, tmp.GetMaxCFSSegmentSizeMB(), EPSILON);
        tmp.SetMaxCFSSegmentSizeMB(Double.POSITIVE_INFINITY);
        AssertEquals(long.MaxValue / 1024 / 1024, tmp.GetMaxCFSSegmentSizeMB(), EPSILON * long.MaxValue);
        tmp.SetMaxCFSSegmentSizeMB(long.MaxValue / 1024 / 1024);
        AssertEquals(long.MaxValue / 1024 / 1024, tmp.GetMaxCFSSegmentSizeMB(), EPSILON * long.MaxValue);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            tmp.SetMaxCFSSegmentSizeMB(-2);
        }));
    }

    // LUCENE-5668
    public virtual void TestUnbalancedMergeSelection()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        TieredMergePolicy tmp = (TieredMergePolicy)(iwc.GetMergePolicy());
        tmp.SetFloorSegmentMB(1E-05);
        // We need stable sizes for each segment:
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        iwc.SetMaxBufferedDocs(100);
        iwc.SetRAMBufferSizeMB(-1);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 15000 * RANDOM_MULTIPLIER; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            // is about 10x
            byte[] idBytes = new byte[128];
            Random().NextBytes(idBytes);
            doc.Add(new StoredField("id", idBytes));
            w.AddDocument(doc);
        }

        IndexReader r = DirectoryReader.Open(w);
        // Make sure TMP always merged equal-number-of-docs segments:
        foreach (LeafReaderContext ctx in r.Leaves())
        {
            int numDocs = ctx.Reader().NumDocs();
            AssertTrue("got numDocs=" + numDocs, numDocs == 100 || numDocs == 1000 || numDocs == 10000);
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestManyMaxSizeSegments()
    {
        TieredMergePolicy policy = new TieredMergePolicy();
        // 1GB
        policy.SetMaxMergedSegmentMB(1024);
        SegmentInfos infos = new SegmentInfos(Version.LATEST.major);
        int i = 0;
        for (int j = 0; j < 30; ++j)
        {
            infos.Add(MakeSegmentCommitInfo("_" + i, 1000, 0, 1024, IndexWriter.SOURCE_MERGE));
        }

        for (int j = 0; j < 8; ++j)
        {
            infos.Add(MakeSegmentCommitInfo("_" + i, 1000, 0, 102, IndexWriter.SOURCE_FLUSH));
        }

        // Only 8 segments on 1 tier in addition to the max-size segments, nothing to do
        Org.Apache.Lucene.Index.MergePolicy.MergeSpecification mergeSpec = policy.FindMerges(MergeTrigger.SEGMENT_FLUSH, infos, new MockMergeContext(SegmentCommitInfo.GetDelCount()));
        AssertNull(mergeSpec);
        for (int j = 0; j < 5; ++j)
        {
            infos.Add(MakeSegmentCommitInfo("_" + i, 1000, 0, 102, IndexWriter.SOURCE_FLUSH));
        }

        // in one merge
        mergeSpec = policy.FindMerges(MergeTrigger.SEGMENT_FLUSH, infos, new MockMergeContext(SegmentCommitInfo.GetDelCount()));
        AssertNotNull(mergeSpec);
        AssertEquals(1, mergeSpec.merges.Count);
        Org.Apache.Lucene.Index.MergePolicy.OneMerge merge = mergeSpec.merges[0];
        AssertEquals(10, merge.segments.Count);
    }

    /// <summary>
    /// Make sure that singleton merges are considered when the max number of deletes is crossed.
    /// </summary>
    public virtual void TestMergePurelyToReclaimDeletes()
    {
        TieredMergePolicy mergePolicy = MergePolicy();
        SegmentInfos infos = new SegmentInfos(Version.LATEST.major);
        // single 1GB segment with no deletes
        infos.Add(MakeSegmentCommitInfo("_0", 1000000, 0, 1024, IndexWriter.SOURCE_MERGE));
        // not eligible for merging
        AssertNull(mergePolicy.FindMerges(MergeTrigger.EXPLICIT, infos, new MockMergeContext(SegmentCommitInfo.GetDelCount())));
        // introduce 15% deletes, still not eligible
        infos = ApplyDeletes(infos, (int)((0.15 * 1000000)));
        AssertNull(mergePolicy.FindMerges(MergeTrigger.EXPLICIT, infos, new MockMergeContext(SegmentCommitInfo.GetDelCount())));
        // now cross the delete threshold, becomes eligible
        infos = ApplyDeletes(infos, (int)(((mergePolicy.GetDeletesPctAllowed() - 15 + 1) / 100 * 1000000)));
        AssertNotNull(mergePolicy.FindMerges(MergeTrigger.EXPLICIT, infos, new MockMergeContext(SegmentCommitInfo.GetDelCount())));
    }

    public override void TestSimulateAppendOnly()
    {
        TieredMergePolicy mergePolicy = MergePolicy();
        // well
        mergePolicy.SetMaxMergedSegmentMB(TestUtil.NextInt(Random(), 1024, 10 * 1024));
        DoTestSimulateAppendOnly(mergePolicy, 100000000, 10000);
    }

    public override void TestSimulateUpdates()
    {
        TieredMergePolicy mergePolicy = MergePolicy();
        // well
        mergePolicy.SetMaxMergedSegmentMB(TestUtil.NextInt(Random(), 1024, 10 * 1024));
        int numDocs = TEST_NIGHTLY ? AtLeast(10000000) : AtLeast(1000000);
        DoTestSimulateUpdates(mergePolicy, numDocs, 2500);
    }

    public virtual void TestFullFlushMerges()
    {
        AtomicInt64 segNameGenerator = new AtomicInt64();
        IOStats stats = new IOStats();
        MergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        TieredMergePolicy mp = new TieredMergePolicy();
        for (int i = 0; i < 11; ++i)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 1, 0, double.MinValue, IndexWriter.SOURCE_FLUSH));
        }

        Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec = mp.FindFullFlushMerges(MergeTrigger.FULL_FLUSH, segmentInfos, mergeContext);
        AssertNotNull(spec);
        foreach (Org.Apache.Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
        {
            segmentInfos = ApplyMerge(segmentInfos, merge, "_" + segNameGenerator.GetAndIncrement(), stats);
        }

        AssertEquals(2, segmentInfos.Count);
    }
}