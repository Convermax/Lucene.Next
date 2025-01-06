using static Lucene.Index.MergePolicy;
using Lucene.Tests.Index;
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
using Version = Org.Apache.Lucene.Util.Version;

namespace Lucene.Index;
public class TestLogMergePolicy : BaseMergePolicyTestCase
{
    protected override LogMergePolicy MergePolicy()
    {
        return NewLogMergePolicy(Random());
    }

    public virtual void TestDefaultForcedMergeMB()
    {
        LogByteSizeMergePolicy mp = new LogByteSizeMergePolicy();
        AssertTrue(mp.GetMaxMergeMBForForcedMerge() > 0.0);
    }

    protected override void AssertSegmentInfos(MergePolicy policy, SegmentInfos infos)
    {
        LogMergePolicy mp = (LogMergePolicy)(policy);
        MergeContext mockMergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        foreach (SegmentCommitInfo info in infos)
        {
            AssertTrue(mp.Size(info, mockMergeContext) / mp.GetMergeFactor() < mp.maxMergeSize);
        } // TODO: what else can we check?
    }

    protected override void AssertMerge(MergePolicy policy, Lucene.Index.MergePolicy.MergeSpecification merge)
    {
        LogMergePolicy lmp = (LogMergePolicy)(policy);
        MergeContext mockMergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in merge.merges)
        {
            long mergeSize = 0;
            foreach (SegmentCommitInfo info in oneMerge.segments)
            {
                mergeSize += lmp.Size(info, mockMergeContext);
            }

            AssertTrue("mergeSize: " + mergeSize + " minMergeSize: " + lmp.minMergeSize + " segmentsCount: " + oneMerge.segments.Count + " mergeFactor: " + lmp.GetMergeFactor(), mergeSize <= lmp.minMergeSize || oneMerge.segments.Count <= lmp.GetMergeFactor());
        }
    }

    public virtual void TestIncreasingSegmentSizes()
    {
        LogDocMergePolicy mergePolicy = new LogDocMergePolicy();
        IOStats stats = new IOStats();
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        // 11 segments of increasing sizes
        for (int i = 0; i < 11; ++i)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), (i + 1) * 1000, 0, 0, IndexWriter.SOURCE_MERGE));
        }

        Lucene.Index.MergePolicy.MergeSpecification spec = mergePolicy.FindMerges(MergeTrigger.EXPLICIT, segmentInfos, mergeContext);
        AssertNotNull(spec);
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in spec.merges)
        {
            segmentInfos = ApplyMerge(segmentInfos, oneMerge, "_" + segNameGenerator.GetAndIncrement(), stats);
        }

        AssertEquals(2, segmentInfos.Count);
        AssertEquals(55000, segmentInfos.Info(0).info.MaxDoc());
        AssertEquals(11000, segmentInfos.Info(1).info.MaxDoc());
    }

    public virtual void TestOneSmallMiddleSegment()
    {
        LogDocMergePolicy mergePolicy = new LogDocMergePolicy();
        IOStats stats = new IOStats();
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        // 5 big segments
        for (int i = 0; i < 5; ++i)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 10000, 0, 0, IndexWriter.SOURCE_MERGE));
        }

        // 1 segment on a lower tier
        segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 100, 0, 0, IndexWriter.SOURCE_MERGE));
        // 5 big segments again
        for (int i = 0; i < 5; ++i)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 10000, 0, 0, IndexWriter.SOURCE_MERGE));
        }

        // Ensure that having a small segment in the middle doesn't prevent merging
        Lucene.Index.MergePolicy.MergeSpecification spec = mergePolicy.FindMerges(MergeTrigger.EXPLICIT, segmentInfos, mergeContext);
        AssertNotNull(spec);
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in spec.merges)
        {
            segmentInfos = ApplyMerge(segmentInfos, oneMerge, "_" + segNameGenerator.GetAndIncrement(), stats);
        }

        AssertEquals(2, segmentInfos.Count);
        AssertEquals(90100, segmentInfos.Info(0).info.MaxDoc());
        AssertEquals(10000, segmentInfos.Info(1).info.MaxDoc());
    }

    public virtual void TestManySmallMiddleSegment()
    {
        LogDocMergePolicy mergePolicy = new LogDocMergePolicy();
        IOStats stats = new IOStats();
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        // 1 big segment
        segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 10000, 0, 0, IndexWriter.SOURCE_MERGE));
        // 9 segment on a lower tier
        for (int i = 0; i < 9; ++i)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 100, 0, 0, IndexWriter.SOURCE_MERGE));
        }

        // 1 big segment again
        segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 10000, 0, 0, IndexWriter.SOURCE_MERGE));
        // Ensure that having small segments in the middle doesn't prevent merging
        Lucene.Index.MergePolicy.MergeSpecification spec = mergePolicy.FindMerges(MergeTrigger.EXPLICIT, segmentInfos, mergeContext);
        AssertNotNull(spec);
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in spec.merges)
        {
            segmentInfos = ApplyMerge(segmentInfos, oneMerge, "_" + segNameGenerator.GetAndIncrement(), stats);
        }

        AssertEquals(2, segmentInfos.Count);
        AssertEquals(10900, segmentInfos.Info(0).info.MaxDoc());
        AssertEquals(10000, segmentInfos.Info(1).info.MaxDoc());
    }

    public virtual void TestRejectUnbalancedMerges()
    {
        LogDocMergePolicy mergePolicy = new LogDocMergePolicy();
        mergePolicy.SetMinMergeDocs(10000);
        IOStats stats = new IOStats();
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        // 1 100-docs segment
        segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 100, 0, 0, IndexWriter.SOURCE_MERGE));
        // 9 1-doc segments again
        for (int i = 0; i < 9; ++i)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 1, 0, 0, IndexWriter.SOURCE_FLUSH));
        }

        // Ensure though we're below the floor size, the merge would be too unbalanced
        Lucene.Index.MergePolicy.MergeSpecification spec = mergePolicy.FindMerges(MergeTrigger.EXPLICIT, segmentInfos, mergeContext);
        AssertNull(spec);
        // another 1-doc segment, now we can merge 10 1-doc segments
        segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 1, 0, 0, IndexWriter.SOURCE_FLUSH));
        spec = mergePolicy.FindMerges(MergeTrigger.EXPLICIT, segmentInfos, mergeContext);
        AssertNotNull(spec);
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in spec.merges)
        {
            segmentInfos = ApplyMerge(segmentInfos, oneMerge, "_" + segNameGenerator.GetAndIncrement(), stats);
        }

        AssertEquals(2, segmentInfos.Count);
        AssertEquals(100, segmentInfos.Info(0).info.MaxDoc());
        AssertEquals(10, segmentInfos.Info(1).info.MaxDoc());
    }

    public virtual void TestPackLargeSegments()
    {
        LogDocMergePolicy mergePolicy = new LogDocMergePolicy();
        IOStats stats = new IOStats();
        mergePolicy.SetMaxMergeDocs(10000);
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        // 10 segments below the max segment size, but larger than maxMergeSize/mergeFactor
        for (int i = 0; i < 10; ++i)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 3000, 0, 0, IndexWriter.SOURCE_MERGE));
        }

        Lucene.Index.MergePolicy.MergeSpecification spec = mergePolicy.FindMerges(MergeTrigger.EXPLICIT, segmentInfos, mergeContext);
        AssertNotNull(spec);
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in spec.merges)
        {
            segmentInfos = ApplyMerge(segmentInfos, oneMerge, "_" + segNameGenerator.GetAndIncrement(), stats);
        }

        // LogMP packed 3 3k segments together
        AssertEquals(9000, segmentInfos.Info(0).info.MaxDoc());
    }

    public virtual void TestIgnoreLargeSegments()
    {
        LogDocMergePolicy mergePolicy = new LogDocMergePolicy();
        IOStats stats = new IOStats();
        mergePolicy.SetMaxMergeDocs(10000);
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        // 1 segment that reached the maximum segment size
        segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 11000, 0, 0, IndexWriter.SOURCE_MERGE));
        // and 10 segments below the max segment size, but within the same level
        for (int i = 0; i < 10; ++i)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 2000, 0, 0, IndexWriter.SOURCE_MERGE));
        }

        // LogMergePolicy used to have a bug that would make it exclude the first mergeFactor segments
        // from merging if any of them was above the maximum merged size
        Lucene.Index.MergePolicy.MergeSpecification spec = mergePolicy.FindMerges(MergeTrigger.EXPLICIT, segmentInfos, mergeContext);
        AssertNotNull(spec);
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in spec.merges)
        {
            segmentInfos = ApplyMerge(segmentInfos, oneMerge, "_" + segNameGenerator.GetAndIncrement(), stats);
        }

        AssertEquals(11000, segmentInfos.Info(0).info.MaxDoc());
        AssertEquals(10000, segmentInfos.Info(1).info.MaxDoc());
    }

    public virtual void TestFullFlushMerges()
    {
        AtomicInt64 segNameGenerator = new AtomicInt64();
        IOStats stats = new IOStats();
        MergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        LogMergePolicy mp = MergePolicy();
        // Number of segments guaranteed to trigger a merge.
        int numSegmentsForMerging = mp.GetMergeFactor() + mp.GetTargetSearchConcurrency();
        for (int i = 0; i < numSegmentsForMerging; ++i)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 1, 0, double.MinValue, IndexWriter.SOURCE_FLUSH));
        }

        Lucene.Index.MergePolicy.MergeSpecification spec = mp.FindFullFlushMerges(MergeTrigger.FULL_FLUSH, segmentInfos, mergeContext);
        AssertNotNull(spec);
        foreach (Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
        {
            segmentInfos = ApplyMerge(segmentInfos, merge, "_" + segNameGenerator.GetAndIncrement(), stats);
        }

        AssertTrue(segmentInfos.Count() < numSegmentsForMerging);
    }
}
