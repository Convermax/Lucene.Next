using Lucene.Document;
using static Lucene.Index.MergePolicy;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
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
public class TestTieredMergePolicy : BaseMergePolicyTestCase
{
    private record DocCountAndSizeInBytes(int docCount, long sizeInBytes)
    {
    }

    protected override TieredMergePolicy MergePolicy()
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
        IList<DocCountAndSizeInBytes> segmentSizes = new List<DocCountAndSizeInBytes>();
        foreach (SegmentCommitInfo sci in infos)
        {
            totalDelCount += sci.GetDelCount();
            totalMaxDoc += sci.info.MaxDoc();
            long byteSize = sci.SizeInBytes();
            double liveRatio = 1 - (double)(sci.GetDelCount()) / sci.info.MaxDoc();
            long weightedByteSize = (long)((liveRatio * byteSize));
            totalBytes += weightedByteSize;
            segmentSizes.Add(new DocCountAndSizeInBytes(sci.info.MaxDoc() - sci.GetDelCount(), weightedByteSize));
            minSegmentBytes = Math.Min(minSegmentBytes, weightedByteSize);
        }

        Collections.Sort(segmentSizes, Comparator.ComparingLong<DocCountAndSizeInBytes>(x => x.sizeInBytes));
        double delPercentage = 100.0 * totalDelCount / totalMaxDoc;
        AssertTrue("Percentage of deleted docs " + delPercentage + " is larger than the target: " + tmp.GetDeletesPctAllowed(), delPercentage <= tmp.GetDeletesPctAllowed());
        long levelSizeBytes = Math.Max(minSegmentBytes, (long)((tmp.GetFloorSegmentMB() * 1024 * 1024)));
        long bytesLeft = totalBytes;
        double allowedSegCount = 0;
        IList<DocCountAndSizeInBytes> biggestSegments = segmentSizes;
        if (biggestSegments.Count > tmp.GetTargetSearchConcurrency() - 1)
        {
            biggestSegments = biggestSegments.SubList(biggestSegments.Count - tmp.GetTargetSearchConcurrency() + 1, biggestSegments.Count);
        }

        // Allow whole segments for the targetSearchConcurrency-1 biggest segments
        foreach (DocCountAndSizeInBytes size in biggestSegments)
        {
            bytesLeft -= size.sizeInBytes;
            allowedSegCount++;
        }

        int tooBigCount = 0;
        foreach (DocCountAndSizeInBytes size in segmentSizes)
        {
            if (size.sizeInBytes >= maxMergedSegmentBytes / 2)
            {
                tooBigCount++;
            }
        }

        // below we make the assumption that segments that reached the max segment
        // size divided by 2 don't need merging anymore
        int mergeFactor = (int)(tmp.GetSegmentsPerTier());
        while (true)
        {
            double segCountLevel = bytesLeft / (double)(levelSizeBytes);
            if (segCountLevel <= tmp.GetSegmentsPerTier() || levelSizeBytes >= maxMergedSegmentBytes / 2)
            {
                allowedSegCount += Math.Ceiling(segCountLevel);
                break;
            }

            allowedSegCount += tmp.GetSegmentsPerTier();
            bytesLeft -=(long)(tmp.GetSegmentsPerTier() * levelSizeBytes);
            levelSizeBytes = Math.Min(levelSizeBytes * mergeFactor, maxMergedSegmentBytes / 2);
        }

        // Allow at least a full tier in addition of the too big segments.
        allowedSegCount = Math.Max(allowedSegCount, tooBigCount + tmp.GetSegmentsPerTier());
        // Allow at least `targetSearchConcurrency` segments.
        allowedSegCount = Math.Max(allowedSegCount, tmp.GetTargetSearchConcurrency());
        // It's ok to be over the allowed segment count if none of the merges are legal, because they
        // are either not balanced or because they exceed the max merged segment doc count.
        // We only check pairwise merges instead of every possible merge to keep things simple. If none
        // of the pairwise merges are legal, chances are high that no merge is legal.
        int maxDocsPerSegment = tmp.GetMaxAllowedDocs(infos.TotalMaxDoc(), totalDelCount);
        bool hasLegalMerges = false;
        for (int i = 0; i < segmentSizes.Count - 1; ++i)
        {
            DocCountAndSizeInBytes size1 = segmentSizes[i];
            DocCountAndSizeInBytes size2 = segmentSizes[i + 1];
            long mergedSegmentSizeInBytes = size1.sizeInBytes + size2.sizeInBytes;
            int mergedSegmentDocCount = size1.docCount + size2.docCount;
            if (mergedSegmentSizeInBytes <= maxMergedSegmentBytes && size2.sizeInBytes * 1.5 <= mergedSegmentSizeInBytes && mergedSegmentDocCount <= maxDocsPerSegment)
            {
                hasLegalMerges = true;
                break;
            }
        }

        int numSegments = infos.AsList().Count;
        AssertTrue(String.Format(Locale.ROOT, "mergeFactor={0} minSegmentBytes={1:N0} maxMergedSegmentBytes={2:N0} segmentsPerTier={3:G6} numSegments={4} allowed={5:G6} totalBytes={6:N0} delPercentage={7:G6} deletesPctAllowed={8:G6} targetNumSegments={9}", mergeFactor, minSegmentBytes, maxMergedSegmentBytes, tmp.GetSegmentsPerTier(), numSegments, allowedSegCount, totalBytes, delPercentage, tmp.GetDeletesPctAllowed(), tmp.GetTargetSearchConcurrency()), numSegments <= allowedSegCount || hasLegalMerges == false);
    }

    protected override void AssertMerge(MergePolicy policy, Lucene.Index.MergePolicy.MergeSpecification merges)
    {
    }

    public virtual void TestForceMergeDeletes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        TieredMergePolicy tmp = NewTieredMergePolicy();
        conf.SetMergePolicy(tmp);
        conf.SetMaxBufferedDocs(4);
        tmp.SetSegmentsPerTier(100);
        tmp.SetDeletesPctAllowed(50.0);
        tmp.SetForceMergeDeletesPctAllowed(30.0);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, conf);
        for (int i = 0; i < 80; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("content", "aaa " + (i % 4), Field.Store.NO));
            w.AddDocument(doc);
        }

        AssertEquals(80, w.GetDocStats().maxDoc);
        AssertEquals(80, w.GetDocStats().numDocs);
        if (VERBOSE)
        {
            DummySystem.@out.Println("\nTEST: delete docs");
        }

        w.DeleteDocuments(new Term("content", "0"));
        w.ForceMergeDeletes();
        AssertEquals(80, w.GetDocStats().maxDoc);
        AssertEquals(60, w.GetDocStats().numDocs);
        if (VERBOSE)
        {
            DummySystem.@out.Println("\nTEST: forceMergeDeletes2");
        }

        ((TieredMergePolicy)(w.GetConfig().GetMergePolicy())).SetForceMergeDeletesPctAllowed(10.0);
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
                DummySystem.@out.Println("TEST: iter=" + iter);
            }

            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.SetMergeScheduler(new SerialMergeScheduler());
            TieredMergePolicy tmp = NewTieredMergePolicy();
            conf.SetMergePolicy(tmp);
            conf.SetMaxBufferedDocs(2);
            tmp.SetSegmentsPerTier(6);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, conf);
            int numDocs = TestUtil.NextInt(Random(), 20, 100);
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField("content", "aaa " + (i % 4), Field.Store.NO));
                w.AddDocument(doc);
            }

            w.Flush(true, true);
            int segmentCount = w.GetSegmentCount();
            int targetCount = TestUtil.NextInt(Random(), 1, segmentCount);
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: merge to " + targetCount + " segs (current count=" + segmentCount + ")");
            }

            w.ForceMerge(targetCount);
            double maxSegmentSize = Math.Max(tmp.GetMaxMergedSegmentMB(), tmp.GetFloorSegmentMB());
            long max125Pct = (long)(((maxSegmentSize * 1024.0 * 1024.0) * 1.25));
            // Other than in the case where the target count is 1 we can't say much except no segment
            // should be > 125% of max seg size.
            if (targetCount == 1)
            {
                AssertEquals("Should have merged down to one segment", targetCount, w.GetSegmentCount());
            }
            else
            {
                // why can't we say much? Well...
                // 1> the random numbers generated above mean we could have 10 segments and a target max
                // count of, say, 9. we
                //    could get there by combining only 2 segments. So tests like "no pair of segments
                // should total less than
                //    125% max segment size" aren't valid.
                //
                // 2> We could have 10 segments and a target count of 2. In that case there could be 5
                // segments resulting.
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        TieredMergePolicy tmp = new TieredMergePolicy();
        tmp.SetMaxMergedSegmentMB(0.01);
        tmp.SetForceMergeDeletesPctAllowed(0.0);
        conf.SetMergePolicy(tmp);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, conf);
        int numDocs = AtLeast(200);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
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
            DummySystem.@out.Println("\nTEST: delete doc");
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

    // LUCENE-7976 makes findForceMergeDeletes and findForcedDeletes respect max segment size by
    // default, so ensure that this works.
    public virtual void TestForcedMergesRespectSegSize()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        TieredMergePolicy tmp = new TieredMergePolicy();
        // Empirically, 100 docs the size below give us segments of 3,330 bytes. It's not all that
        // reliable in terms
        // of how big a segment _can_ get, so set it to prevent merges on commit.
        double mbSize = 0.004;
        long maxSegBytes = (long)(((1024.0 * 1024.0))); // fudge it up, we're trying to catch egregious errors and segbytes
        // don't really reflect the number for original merges.
        tmp.SetMaxMergedSegmentMB(mbSize);
        conf.SetMaxBufferedDocs(100);
        conf.SetMergePolicy(tmp);
        conf.SetMergeScheduler(new SerialMergeScheduler());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, conf);
        int numDocs = AtLeast(2400);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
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
        // Delete 12-17% of each segment and expungeDeletes. This should result in:
        // > the same number of segments as before.
        // > no segments larger than maxSegmentSize.
        // > no deleted docs left.
        int remainingDocs = numDocs - DeletePctDocsFromEachSeg(w, Random().NextInt(5) + 12, true);
        w.ForceMergeDeletes();
        w.Commit();
        CheckSegmentSizeNotExceeded(w.CloneSegmentInfos(), maxSegBytes);
        AssertFalse("There should be no deleted docs in the index.", w.HasDeletions());
        // Check that deleting _fewer_ than 10% doesn't merge inappropriately. Nothing should be merged
        // since no segment
        // has had more than 10% of its docs deleted.
        segNamesBefore = GetSegmentNames(w);
        int deletedThisPass = DeletePctDocsFromEachSeg(w, Random().NextInt(4) + 3, false);
        w.ForceMergeDeletes();
        remainingDocs -= deletedThisPass;
        // There should have been no merges
        CheckSegmentsInExpectations(w, segNamesBefore, false);
        AssertEquals("NumDocs should reflect removed documents ", remainingDocs, w.GetDocStats().numDocs);
        AssertTrue("Should still be deleted docs in the index", w.GetDocStats().numDocs < w.GetDocStats().maxDoc);
        // This time, forceMerge. By default, this should respect max segment size.
        // Will change for LUCENE-8236
        w.ForceMerge(int.MaxValue);
        CheckSegmentSizeNotExceeded(w.CloneSegmentInfos(), maxSegBytes);
        // Now forceMerge down to one segment, there should be exactly remainingDocs in exactly one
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
        // sanity check, at this point we should have an over`-large segment, we know we have exactly
        // one.
        AssertTrue("Our single segment should have quite a few docs", w.GetDocStats().numDocs > 1000);
        deletedThisPass = DeletePctDocsFromEachSeg(w, (w.GetDocStats().numDocs * 60) / 100, true);
        remainingDocs -= deletedThisPass;
        for (int i = 0; i < 50; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + (i + numDocs), Field.Store.NO));
            doc.Add(NewTextField("content", "aaa " + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        // want to trigger merge no matter what.
        w.Commit();
        AssertEquals("There should be exactly one very large and one small segment", 2, w.CloneSegmentInfos().Count());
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
    private int PostMergesSegmentCount(int startingSegmentCount, Lucene.Index.MergePolicy.MergeSpecification spec)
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

    // verify that all merges in the spec do not create a final merged segment size too much bigger
    // than the configured maxMergedSegmentSizeMb
    private static void AssertMaxMergedSize(Lucene.Index.MergePolicy.MergeSpecification specification, double maxMergedSegmentSizeMB, double indexTotalSizeInMB, int maxMergedSegmentCount)
    {
        // When the two configs conflict, TMP favors the requested number of segments. I.e., it will
        // produce
        // too-large (> maxMergedSegmentMB) merged segments.
        double maxMBPerSegment = indexTotalSizeInMB / maxMergedSegmentCount;
        foreach (Lucene.Index.MergePolicy.OneMerge merge in specification.merges)
        {
            // compute total size of all segments being merged
            long mergeTotalSizeInBytes = 0;
            foreach (var segment in merge.segments)
            {
                mergeTotalSizeInBytes += segment.SizeInBytes();
            }

            // we allow up to 50% "violation" of the configured maxMergedSegmentSizeMb (why? TMP itself is
            // on only adding 25% fudge factor):
            // TODO: drop this fudge factor back down to 25% -- TooMuchFudgeException!
            long limitBytes = (long)((1024 * 1024 * Math.Max(maxMBPerSegment, maxMergedSegmentSizeMB) * 1.5));
            AssertTrue("mergeTotalSizeInBytes=" + mergeTotalSizeInBytes + " limitBytes=" + limitBytes + " maxMergedSegmentSizeMb=" + maxMergedSegmentSizeMB, mergeTotalSizeInBytes < limitBytes);
        }
    }

    // LUCENE-8688 reports that force-merges merged more segments that necessary to respect
    // maxSegmentCount as a result
    // of LUCENE-7976, so we ensure that it only does the minimum number of merges here.
    public virtual void TestForcedMergesUseLeastNumberOfMerges()
    {
        TieredMergePolicy tmp = new TieredMergePolicy();
        double oneSegmentSizeMB = 1.0D;
        double maxMergedSegmentSizeMB = 10 * oneSegmentSizeMB;
        tmp.SetMaxMergedSegmentMB(maxMergedSegmentSizeMB);
        if (VERBOSE)
        {
            DummySystem.@out.Printf(Locale.ROOT, "TEST: maxMergedSegmentSizeMB=%.2f%n", maxMergedSegmentSizeMB);
        }

        // create simulated 30 segment index where each segment is 1 MB
        SegmentInfos infos = new SegmentInfos(Util.Version.LATEST.major);
        int segmentCount = 30;
        for (int j = 0; j < segmentCount; j++)
        {
            infos.Add(MakeSegmentCommitInfo("_" + j, 1000, 0, oneSegmentSizeMB, IndexWriter.SOURCE_MERGE));
        }

        double indexTotalSizeMB = segmentCount * oneSegmentSizeMB;
        int maxSegmentCountAfterForceMerge = Random().NextInt(10) + 3;
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: maxSegmentCountAfterForceMerge=" + maxSegmentCountAfterForceMerge);
        }

        Lucene.Index.MergePolicy.MergeSpecification specification = tmp.FindForcedMerges(infos, maxSegmentCountAfterForceMerge, SegmentsToMerge(infos), new MockMergeContext(v => v.GetDelCount()));
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: specification=" + specification);
        }

        AssertMaxMergedSize(specification, maxMergedSegmentSizeMB, indexTotalSizeMB, maxSegmentCountAfterForceMerge);
        // verify we achieved exactly the max segment count post-force-merge (which is a bit odd -- the
        // API only ensures <= segments, not ==)
        // TODO: change this to a <= equality like the last assert below?
        AssertEquals(maxSegmentCountAfterForceMerge, PostMergesSegmentCount(infos.Count(), specification));
        // now create many segments index, containing 0.1 MB sized segments
        infos = new SegmentInfos(Util.Version.LATEST.major);
        int manySegmentsCount = AtLeast(100);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: manySegmentsCount=" + manySegmentsCount);
        }

        oneSegmentSizeMB = 0.1D;
        for (int j = 0; j < manySegmentsCount; j++)
        {
            infos.Add(MakeSegmentCommitInfo("_" + j, 1000, 0, oneSegmentSizeMB, IndexWriter.SOURCE_MERGE));
        }

        indexTotalSizeMB = manySegmentsCount * oneSegmentSizeMB;
        specification = tmp.FindForcedMerges(infos, maxSegmentCountAfterForceMerge, SegmentsToMerge(infos), new MockMergeContext(v => v.GetDelCount()));
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: specification=" + specification);
        }

        AssertMaxMergedSize(specification, maxMergedSegmentSizeMB, indexTotalSizeMB, maxSegmentCountAfterForceMerge);
        AssertTrue(PostMergesSegmentCount(infos.Count(), specification) >= maxSegmentCountAfterForceMerge);
    }

    // Make sure that TieredMergePolicy doesn't do the final merge while there are merges ongoing, but
    // does do non-final
    // merges while merges are ongoing.
    public virtual void TestForcedMergeWithPending()
    {
        TieredMergePolicy tmp = new TieredMergePolicy();
        double maxSegmentSize = 10.0D;
        tmp.SetMaxMergedSegmentMB(maxSegmentSize);
        SegmentInfos infos = new SegmentInfos(Util.Version.LATEST.major);
        for (int j = 0; j < 30; ++j)
        {
            infos.Add(MakeSegmentCommitInfo("_" + j, 1000, 0, 1.0D, IndexWriter.SOURCE_MERGE));
        }

        MockMergeContext mergeContext = new MockMergeContext(v => v.GetDelCount());
        mergeContext.SetMergingSegments(Collections.Singleton(infos.AsList()[0]));
        int expectedCount = Random().NextInt(10) + 3;
        Lucene.Index.MergePolicy.MergeSpecification specification = tmp.FindForcedMerges(infos, expectedCount, SegmentsToMerge(infos), mergeContext);
        // Since we have fewer than 30 (the max merge count) segments more than the final size this
        // would have been the final merge, so we check that it was prevented.
        AssertNull(specification);
    }

    private static Dictionary<SegmentCommitInfo, bool> SegmentsToMerge(SegmentInfos infos)
    {
        Dictionary<SegmentCommitInfo, bool> segmentsToMerge = new Dictionary<SegmentCommitInfo, bool>();
        foreach (SegmentCommitInfo info in infos)
        {
            segmentsToMerge.Put(info, true);
        }

        return segmentsToMerge;
    }

    internal virtual void CheckSegmentsInExpectations(Lucene.Index.IndexWriter w, IList<string> segNamesBefore, bool twoMayHaveBeenMerged)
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

        // forceMerge merged a tiny segment into a not-quite-max-sized segment so check that:
        // Two segments in the before list have been merged into one segment in the after list.
        if (segNamesAfter.Count != segNamesBefore.Count - 1)
        {
            Fail("forceMerge didn't merge a small and large segment into one segment as expected: " + segNamesBefore + " After list: " + segNamesAfter);
        }

        // There should be exactly two segments in the before not in after and one in after not in
        // before.
        IList<string> testBefore = new List<string>(segNamesBefore);
        IList<string> testAfter = new List<string>(segNamesAfter);
        testBefore.RemoveAll(segNamesAfter);
        testAfter.RemoveAll(segNamesBefore);
        if (testBefore.Count != 2 || testAfter.Count != 1)
        {
            Fail("Expected two unique 'before' segments and one unique 'after' segment: " + segNamesBefore + " After list: " + segNamesAfter);
        }
    }

    internal virtual IList<string> GetSegmentNames(Lucene.Index.IndexWriter w)
    {
        IList<string> names = new List<string>();
        foreach (SegmentCommitInfo info in w.CloneSegmentInfos())
        {
            names.Add(info.info.name);
        }

        return names;
    }

    // Deletes some docs from each segment
    internal virtual int DeletePctDocsFromEachSeg(Lucene.Index.IndexWriter w, int pct, bool roundUp)
    {
        IndexReader reader = DirectoryReader.Open(w);
        IList<Term> toDelete = new List<Term>();
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            toDelete.AddAll(GetRandTerms(ctx, pct, roundUp));
        }

        reader.Dispose();
        w.DeleteDocuments(toDelete.ToArray());
        w.Commit();
        return toDelete.Count;
    }

    // Get me some Ids to delete.
    // So far this supposes that there are no deleted docs in the segment.
    // When the numbers of docs in segments is small, rounding matters. So tests that want over a
    // percentage
    // pass "true" for roundUp, tests that want to be sure they're under some limit pass false.
    private IList<Term> GetRandTerms(LeafReaderContext ctx, int pct, bool roundUp)
    {
        AssertFalse("This method assumes no deleted documents", ctx.Reader().HasDeletions());
        // The indeterminate last segment is a pain, if we're there the number of docs is much less than
        // we expect
        IList<Term> ret = new List<Term>(100);
        double numDocs = ctx.Reader().NumDocs();
        double tmp = (numDocs * (double)(pct)) / 100.0;
        if (tmp <= 1.0)
        {
            // Calculations break down for segments with very few documents, the "tail end
            // Charlie"
            return ret;
        }

        int mod = (int)((numDocs / tmp));
        if (mod == 0)
            return ret;
        Terms terms = ctx.Reader().Terms("id");
        Lucene.Index.TermsEnum iter = terms.GetEnumerator();
        int counter = 0;
        // Small numbers are tricky, they're subject to off-by-one errors. bail if we're going to exceed
        // our target if we add another doc.
        int lim = (int)((numDocs * (double)(pct) / 100.0));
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
            // assertTrue("Found an unexpectedly large segment: " + info.toString(), info.info.maxDoc() -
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
        tmp.SetMaxMergedSegmentMB(double.PositiveInfinity);
        AssertEquals(long.MaxValue / 1024.0 / 1024.0, tmp.GetMaxMergedSegmentMB(), EPSILON * long.MaxValue);
        tmp.SetMaxMergedSegmentMB(long.MaxValue / 1024.0 / 1024.0);
        AssertEquals(long.MaxValue / 1024.0 / 1024.0, tmp.GetMaxMergedSegmentMB(), EPSILON * long.MaxValue);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            tmp.SetMaxMergedSegmentMB(-2.0);
        }));
        tmp.SetFloorSegmentMB(2.0);
        AssertEquals(2.0, tmp.GetFloorSegmentMB(), EPSILON);
        tmp.SetFloorSegmentMB(double.PositiveInfinity);
        AssertEquals(long.MaxValue / 1024.0 / 1024.0, tmp.GetFloorSegmentMB(), EPSILON * long.MaxValue);
        tmp.SetFloorSegmentMB(long.MaxValue / 1024.0 / 1024.0);
        AssertEquals(long.MaxValue / 1024.0 / 1024.0, tmp.GetFloorSegmentMB(), EPSILON * long.MaxValue);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            tmp.SetFloorSegmentMB(-2.0);
        }));
    }

    // LUCENE-5668
    public virtual void TestUnbalancedMergeSelection()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        TieredMergePolicy tmp = (TieredMergePolicy)(iwc.GetMergePolicy());
        tmp.SetFloorSegmentMB(0.00001);
        // We need stable sizes for each segment:
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        iwc.SetMaxBufferedDocs(100);
        iwc.SetRAMBufferSizeMB(-1);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 15000 * RANDOM_MULTIPLIER; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            // Incompressible content so that merging 10 segments of size x creates a segment whose size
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
            AssertTrue("got numDocs=" + numDocs, numDocs == 100 || numDocs == 800 || numDocs == 6400);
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
        SegmentInfos infos = new SegmentInfos(Util.Version.LATEST.major);
        int i = 0;
        for (int j = 0; j < 30; ++j)
        {
            infos.Add(MakeSegmentCommitInfo("_" + i, 1000, 0, 1024, IndexWriter.SOURCE_MERGE)); // max size
        }

        for (int j = 0; j < 8; ++j)
        {
            infos.Add(MakeSegmentCommitInfo("_" + i, 1000, 0, 102, IndexWriter.SOURCE_FLUSH)); // 102MB flushes
        }

        // Only 8 segments on 1 tier in addition to the max-size segments, nothing to do
        Lucene.Index.MergePolicy.MergeSpecification mergeSpec = policy.FindMerges(MergeTrigger.SEGMENT_FLUSH, infos, new MockMergeContext(v => v.GetDelCount()));
        AssertNull(mergeSpec);
        for (int j = 0; j < 5; ++j)
        {
            infos.Add(MakeSegmentCommitInfo("_" + i, 1000, 0, 102, IndexWriter.SOURCE_FLUSH)); // 102MB flushes
        }

        // Now 13 segments on 1 tier in addition to the max-size segments, 10 of them should get merged
        // in one merge
        mergeSpec = policy.FindMerges(MergeTrigger.SEGMENT_FLUSH, infos, new MockMergeContext(v => v.GetDelCount()));
        AssertNotNull(mergeSpec);
        AssertEquals(1, mergeSpec.merges.Count);
        Lucene.Index.MergePolicy.OneMerge merge = mergeSpec.merges[0];
        AssertEquals(8, merge.segments.Count);
    }

    /// <summary>
    /// Make sure that singleton merges are considered when the max number of deletes is crossed.
    /// </summary>
    public virtual void TestMergePurelyToReclaimDeletes()
    {
        TieredMergePolicy mergePolicy = MergePolicy();
        SegmentInfos infos = new SegmentInfos(Util.Version.LATEST.major);
        // single 1GB segment with no deletes
        infos.Add(MakeSegmentCommitInfo("_0", 1000000, 0, 1024, IndexWriter.SOURCE_MERGE));
        // not eligible for merging
        AssertNull(mergePolicy.FindMerges(MergeTrigger.EXPLICIT, infos, new MockMergeContext(v => v.GetDelCount())));
        // introduce 15% deletes, still not eligible
        infos = ApplyDeletes(infos, (int)((0.15 * 1000000)));
        AssertNull(mergePolicy.FindMerges(MergeTrigger.EXPLICIT, infos, new MockMergeContext(v => v.GetDelCount())));
        // now cross the delete threshold, becomes eligible
        infos = ApplyDeletes(infos, (int)(((mergePolicy.GetDeletesPctAllowed() - 15 + 1) / 100 * 1000000)));
        AssertNotNull(mergePolicy.FindMerges(MergeTrigger.EXPLICIT, infos, new MockMergeContext(v => v.GetDelCount())));
    }

    // TODO: incredibly slow
    [Nightly]
    public override void TestSimulateAppendOnly()
    {
        TieredMergePolicy mergePolicy = MergePolicy();
        // Avoid low values of the max merged segment size which prevent this merge policy from scaling
        // well
        mergePolicy.SetMaxMergedSegmentMB(TestUtil.NextInt(Random(), 1024, 10 * 1024));
        DoTestSimulateAppendOnly(mergePolicy, 100000000, 10000);
    }

    public override void TestSimulateUpdates()
    {
        TieredMergePolicy mergePolicy = MergePolicy();
        // Avoid low values of the max merged segment size which prevent this merge policy from scaling
        // well
        mergePolicy.SetMaxMergedSegmentMB(TestUtil.NextInt(Random(), 1024, 10 * 1024));
        int numDocs = TEST_NIGHTLY ? AtLeast(10000000) : AtLeast(1000000);
        DoTestSimulateUpdates(mergePolicy, numDocs, 2500);
    }

    public virtual void TestMergeSizeIsLessThanFloorSize()
    {
        MergeContext mergeContext = new MockMergeContext(v => v.GetDelCount());
        SegmentInfos infos = new SegmentInfos(Lucene.Util.Version.LATEST.major);
        // 5*mergeFactor 1MB segments
        for (int i = 0; i < 5 * 8; ++i)
        {
            infos.Add(MakeSegmentCommitInfo("_0", 1000000, 0, 1, IndexWriter.SOURCE_FLUSH));
        }

        TieredMergePolicy mergePolicy = new TieredMergePolicy();
        mergePolicy.SetFloorSegmentMB(0.1);
        // Segments are above the floor segment size, we get 4 merges of mergeFactor=8 segments each
        Lucene.Index.MergePolicy.MergeSpecification mergeSpec = mergePolicy.FindMerges(MergeTrigger.FULL_FLUSH, infos, mergeContext);
        AssertNotNull(mergeSpec);
        AssertEquals(4, mergeSpec.merges.Count);
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in mergeSpec.merges)
        {
            AssertEquals(mergePolicy.GetSegmentsPerTier(), oneMerge.segments.Count, 0D);
        }

        // Segments are below the floor segment size and it takes 12 segments to go above the floor
        // segment size. We get 3 merges of 12 segments each.
        mergePolicy.SetFloorSegmentMB(12);
        mergeSpec = mergePolicy.FindMerges(MergeTrigger.FULL_FLUSH, infos, mergeContext);
        AssertNotNull(mergeSpec);
        AssertEquals(3, mergeSpec.merges.Count);
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in mergeSpec.merges)
        {
            AssertEquals(12, oneMerge.segments.Count);
        }

        // Segments are below the floor segment size. We get one merge that merges the 40 segments
        // together.
        mergePolicy.SetFloorSegmentMB(60);
        mergeSpec = mergePolicy.FindMerges(MergeTrigger.FULL_FLUSH, infos, mergeContext);
        AssertNotNull(mergeSpec);
        AssertEquals(1, mergeSpec.merges.Count);
        AssertEquals(40, mergeSpec.merges[0].segments.Count);
    }

    public virtual void TestFullFlushMerges()
    {
        AtomicInt64 segNameGenerator = new AtomicInt64();
        IOStats stats = new IOStats();
        MergeContext mergeContext = new MockMergeContext(v => v.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Util.Version.LATEST.major);
        TieredMergePolicy mp = new TieredMergePolicy();
        for (int i = 0; i < 31; ++i)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 1, 0, double.MinValue, IndexWriter.SOURCE_FLUSH));
        }

        Lucene.Index.MergePolicy.MergeSpecification spec = mp.FindFullFlushMerges(MergeTrigger.FULL_FLUSH, segmentInfos, mergeContext);
        AssertNotNull(spec);
        foreach (Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
        {
            segmentInfos = ApplyMerge(segmentInfos, merge, "_" + segNameGenerator.GetAndIncrement(), stats);
        }

        AssertEquals(1, segmentInfos.Size());
    }
}