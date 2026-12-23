using static Lucene.Index.MergePolicy;
using Lucene.Tests.Index;
using Lucene.Util;
using Lucene.Tests.Util;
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
using Version = Lucene.Util.Version;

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
        MergeContext mockMergeContext = new MockMergeContext(v => v.GetDelCount());
        foreach (SegmentCommitInfo info in infos)
        {
            AssertTrue(mp.Size(info, mockMergeContext) / mp.GetMergeFactor() < mp.maxMergeSize);
        } // TODO: what else can we check?
    }

    protected override void AssertMerge(MergePolicy policy, Lucene.Index.MergePolicy.MergeSpecification merge)
    {
        LogMergePolicy lmp = (LogMergePolicy)(policy);
        MergeContext mockMergeContext = new MockMergeContext(v => v.GetDelCount());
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
        MergeContext mergeContext = new MockMergeContext(v => v.GetDelCount());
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

        AssertEquals(2, segmentInfos.Count());
        AssertEquals(55000, segmentInfos.Info(0).info.MaxDoc());
        AssertEquals(11000, segmentInfos.Info(1).info.MaxDoc());
    }

    public virtual void TestOneSmallMiddleSegment()
    {
        LogDocMergePolicy mergePolicy = new LogDocMergePolicy();
        IOStats stats = new IOStats();
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(v => v.GetDelCount());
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

        AssertEquals(2, segmentInfos.Count());
        AssertEquals(90100, segmentInfos.Info(0).info.MaxDoc());
        AssertEquals(10000, segmentInfos.Info(1).info.MaxDoc());
    }

    public virtual void TestManySmallMiddleSegment()
    {
        LogDocMergePolicy mergePolicy = new LogDocMergePolicy();
        IOStats stats = new IOStats();
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(v => v.GetDelCount());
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

        AssertEquals(2, segmentInfos.Count());
        AssertEquals(10900, segmentInfos.Info(0).info.MaxDoc());
        AssertEquals(10000, segmentInfos.Info(1).info.MaxDoc());
    }

    public virtual void TestRejectUnbalancedMerges()
    {
        LogDocMergePolicy mergePolicy = new LogDocMergePolicy();
        mergePolicy.SetMinMergeDocs(10000);
        IOStats stats = new IOStats();
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(v => v.GetDelCount());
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

        AssertEquals(2, segmentInfos.Count());
        AssertEquals(100, segmentInfos.Info(0).info.MaxDoc());
        AssertEquals(10, segmentInfos.Info(1).info.MaxDoc());
    }

    public virtual void TestPackLargeSegments()
    {
        LogDocMergePolicy mergePolicy = new LogDocMergePolicy();
        IOStats stats = new IOStats();
        mergePolicy.SetMaxMergeDocs(10000);
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(v => v.GetDelCount());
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
        MergeContext mergeContext = new MockMergeContext(v => v.GetDelCount());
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
        MergeContext mergeContext = new MockMergeContext(v => v.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        LogMergePolicy mp = MergePolicy();
        // Number of segments guaranteed to trigger a merge.
        int numSegmentsForMerging = mp.GetMergeFactor() + mp.GetTargetSearchConcurrency();
        for (int i = 0; i < numSegmentsForMerging; ++i)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), 1, 0, double.Epsilon, IndexWriter.SOURCE_FLUSH));
        }

        Lucene.Index.MergePolicy.MergeSpecification spec = mp.FindFullFlushMerges(MergeTrigger.FULL_FLUSH, segmentInfos, mergeContext);
        AssertNotNull(spec);
        foreach (Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
        {
            segmentInfos = ApplyMerge(segmentInfos, merge, "_" + segNameGenerator.GetAndIncrement(), stats);
        }

        AssertTrue(segmentInfos.Count() < numSegmentsForMerging);
    }

    private static void AssertMergeNames(Lucene.Index.MergePolicy.MergeSpecification spec, List<List<string>> expected)
    {
        AssertNotNull(spec);
        List<List<string>> actual = new List<List<string>>(spec.merges.Count);
        foreach (Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
        {
            List<string> names = new List<string>(merge.segments.Count);
            foreach (SegmentCommitInfo info in merge.segments)
            {
                names.Add(info.info.name);
            }

            actual.Add(names);
        }

        AssertEquals(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            AssertEquals(expected[i], actual[i]);
        }
    }

    public virtual void TestFindForcedDeletesMergesRespectsMaxMergeMB()
    {
        MergeContext mergeContext = new MockMergeContext(x => x.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        for (int i = 0; i < 6; i++)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + i, 1000, 200, 500, IndexWriter.SOURCE_MERGE));
        }

        LogByteSizeMergePolicy mp = new LogByteSizeMergePolicy();
        mp.SetMergeFactor(10);
        mp.SetMaxMergeMB(900);
        mp.SetCalibrateSizeByDeletes(true);
        // Live size per segment = 400 MB: pairs are 800 MB <= 900 MB, triples are 1200 MB > 900 MB.
        AssertMergeNames(mp.FindForcedDeletesMerges(segmentInfos, mergeContext), ListUtils.Of(ListUtils.Of("_0", "_1"), ListUtils.Of("_2", "_3"), ListUtils.Of("_4", "_5")));

        mp.SetCalibrateSizeByDeletes(false);
        // On-disk size per segment = 500 MB: pairs are 1000 MB > 900 MB, so each becomes a singleton.
        AssertMergeNames(mp.FindForcedDeletesMerges(segmentInfos, mergeContext), ListUtils.Of(ListUtils.Of("_0"), ListUtils.Of("_1"), ListUtils.Of("_2"), ListUtils.Of("_3"), ListUtils.Of("_4"), ListUtils.Of("_5")));

        // Regression control: when limit is above total size, all 6 merge in one OneMerge.
        mp.SetMaxMergeMB(3000);
        mp.SetCalibrateSizeByDeletes(true);
        AssertMergeNames(mp.FindForcedDeletesMerges(segmentInfos, mergeContext), ListUtils.Of(ListUtils.Of("_0", "_1", "_2", "_3", "_4", "_5")));
    }

    public virtual void TestFindForcedDeletesMergesOversizedSingleSegment()
    {
        MergeContext mergeContext = new MockMergeContext(x => x.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        segmentInfos.Add(MakeSegmentCommitInfo("_0", 1000, 200, 375, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_1", 1000, 200, 1875, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_2", 1000, 200, 1875, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_3", 1000, 200, 375, IndexWriter.SOURCE_MERGE));

        LogByteSizeMergePolicy mp = new LogByteSizeMergePolicy();
        mp.SetMergeFactor(10);
        mp.SetMaxMergeMB(1000);
        mp.SetCalibrateSizeByDeletes(true);
        AssertMergeNames(mp.FindForcedDeletesMerges(segmentInfos, mergeContext), ListUtils.Of(ListUtils.Of("_0"), ListUtils.Of("_1"), ListUtils.Of("_2"), ListUtils.Of("_3")));
    }

    public virtual void TestFindForcedDeletesMergesRespectsMaxMergeDocs()
    {
        MergeContext mergeContext = new MockMergeContext(x => x.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        segmentInfos.Add(MakeSegmentCommitInfo("_0", 500, 100, 10, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_1", 500, 100, 10, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_2", 500, 100, 10, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_3", 1500, 100, 10, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_4", 500, 100, 10, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_5", 500, 0, 10, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_6", 500, 100, 10, IndexWriter.SOURCE_MERGE));

        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.SetMergeFactor(10);
        mp.SetMaxMergeDocs(1000);
        mp.SetCalibrateSizeByDeletes(true);
        AssertMergeNames(mp.FindForcedDeletesMerges(segmentInfos, mergeContext), ListUtils.Of(ListUtils.Of("_0", "_1"), ListUtils.Of("_2"), ListUtils.Of("_3"), ListUtils.Of("_4"), ListUtils.Of("_6")));
    }

    public virtual void TestFindForcedDeletesMergesFullyDeletedAndZeroDeleteSegments()
    {
        MergeContext mergeContext = new MockMergeContext(x => x.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        segmentInfos.Add(MakeSegmentCommitInfo("_0", 1000, 200, 750, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_1", 1000, 1000, 500, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_2", 1000, 200, 500, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_3", 1000, 0, 100, IndexWriter.SOURCE_MERGE));
        segmentInfos.Add(MakeSegmentCommitInfo("_4", 1000, 1000, 100, IndexWriter.SOURCE_MERGE));

        LogByteSizeMergePolicy mp = new LogByteSizeMergePolicy();
        mp.SetMergeFactor(10);
        mp.SetMaxMergeMB(1000);

        // Boundary regression control: calibrated live sizes sum to 600 + 0 + 400 = 1000 <= 1000.
        mp.SetCalibrateSizeByDeletes(true);
        AssertMergeNames(mp.FindForcedDeletesMerges(segmentInfos, mergeContext), ListUtils.Of(ListUtils.Of("_0", "_1", "_2"), ListUtils.Of("_4")));

        // Uncalibrated: 750 + 500 = 1250 > 1000, then 500 + 500 = 1000 <= 1000; _3 excluded.
        mp.SetCalibrateSizeByDeletes(false);
        AssertMergeNames(mp.FindForcedDeletesMerges(segmentInfos, mergeContext), ListUtils.Of(ListUtils.Of("_0"), ListUtils.Of("_1", "_2"), ListUtils.Of("_4")));
    }

    public virtual void TestFindForcedDeletesMergesRespectsMergeFactor()
    {
        MergeContext mergeContext = new MockMergeContext(x => x.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        for (int i = 0; i < 7; i++)
        {
            segmentInfos.Add(MakeSegmentCommitInfo("_" + i, 100, 10, 1, IndexWriter.SOURCE_MERGE));
        }

        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.SetMergeFactor(3);
        mp.SetMaxMergeDocs(int.MaxValue);
        AssertMergeNames(mp.FindForcedDeletesMerges(segmentInfos, mergeContext), ListUtils.Of(ListUtils.Of("_0", "_1", "_2"), ListUtils.Of("_3", "_4", "_5"), ListUtils.Of("_6")));
    }

    public virtual void TestFindForcedDeletesMergesOverflowBoundaries()
    {
        MergeContext mergeContext = new MockMergeContext(x => x.GetDelCount());

        SegmentInfos byteInfos = new SegmentInfos(Version.LATEST.major);
        byteInfos.Add(MakeSegmentCommitInfo("_0", 100, 1, (double)(1L << 61) / (1024 * 1024), IndexWriter.SOURCE_MERGE));
        byteInfos.Add(MakeSegmentCommitInfo("_1", 100, 1, (double)(1L << 61) / (1024 * 1024), IndexWriter.SOURCE_MERGE));
        byteInfos.Add(MakeSegmentCommitInfo("_2", 100, 1, (double)(1L << 62) / (1024 * 1024), IndexWriter.SOURCE_MERGE));

        LogByteSizeMergePolicy byteMp = new LogByteSizeMergePolicy();
        byteMp.SetMergeFactor(10);
        byteMp.SetMaxMergeMB(double.PositiveInfinity);
        byteMp.SetCalibrateSizeByDeletes(false);
        AssertMergeNames(byteMp.FindForcedDeletesMerges(byteInfos, mergeContext), ListUtils.Of(ListUtils.Of("_0", "_1"), ListUtils.Of("_2")));

        SegmentInfos docInfos = new SegmentInfos(Version.LATEST.major);
        docInfos.Add(MakeSegmentCommitInfo("_0", 1_000_000_000, 1, 1, IndexWriter.SOURCE_MERGE));
        docInfos.Add(MakeSegmentCommitInfo("_1", 1_100_000_000, 1, 1, IndexWriter.SOURCE_MERGE));
        docInfos.Add(MakeSegmentCommitInfo("_2", 100_000_000, 1, 1, IndexWriter.SOURCE_MERGE));

        LogDocMergePolicy docMp = new LogDocMergePolicy();
        docMp.SetMergeFactor(10);
        AssertMergeNames(docMp.FindForcedDeletesMerges(docInfos, mergeContext), ListUtils.Of(ListUtils.Of("_0", "_1"), ListUtils.Of("_2")));
    }

    public virtual void TestFindForcedDeletesMergesInvariantsRandom()
    {
        MergeContext mergeContext = new MockMergeContext(x => x.GetDelCount());
        int iters = AtLeast(20);
        for (int iter = 0; iter < iters; iter++)
        {
            LogMergePolicy mp;
            if (Random().NextBoolean())
            {
                LogByteSizeMergePolicy byteMp = new LogByteSizeMergePolicy();
                byteMp.SetMaxMergeMB(TestUtil.NextInt(Random(), 1, 200));
                if (Random().NextBoolean())
                {
                    byteMp.SetMaxMergeDocs(TestUtil.NextInt(Random(), 10, 500));
                }

                mp = byteMp;
            }
            else
            {
                LogDocMergePolicy docMp = new LogDocMergePolicy();
                docMp.SetMaxMergeDocs(TestUtil.NextInt(Random(), 10, 500));
                mp = docMp;
            }

            mp.SetMergeFactor(TestUtil.NextInt(Random(), 2, 10));
            mp.SetCalibrateSizeByDeletes(Random().NextBoolean());

            int numSegments = TestUtil.NextInt(Random(), 0, 40);
            SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
            Dictionary<string, int> indexByName = new Dictionary<string, int>();
            for (int i = 0; i < numSegments; i++)
            {
                int maxDoc = TestUtil.NextInt(Random(), 1, 800);
                int kind = Random().NextInt(4);
                int delCount;
                if (kind == 0)
                {
                    delCount = 0;
                }
                else if (kind == 1)
                {
                    delCount = maxDoc;
                }
                else
                {
                    delCount = TestUtil.NextInt(Random(), 1, maxDoc);
                }

                double sizeMB = TestUtil.NextInt(Random(), 1, 300);
                string name = "_" + i;
                segmentInfos.Add(MakeSegmentCommitInfo(name, maxDoc, delCount, sizeMB, IndexWriter.SOURCE_MERGE));
                indexByName.Put(name, i);
            }

            Lucene.Index.MergePolicy.MergeSpecification spec = mp.FindForcedDeletesMerges(segmentInfos, mergeContext);
            AssertNotNull(spec);

            int[] seenCounts = new int[numSegments];
            foreach (Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
            {
                AssertTrue(merge.segments.IsEmpty() == false);
                int startIdx = indexByName[merge.segments[0].info.name];
                for (int j = 0; j < merge.segments.Count; j++)
                {
                    SegmentCommitInfo seg = merge.segments[j];
                    int idx = indexByName[seg.info.name];
                    AssertEquals("OneMerge must be contiguous", startIdx + j, idx);
                    AssertTrue("Zero-delete segment must not be merged", seg.GetDelCount() > 0);
                    seenCounts[idx]++;
                }

                if (merge.segments.Count > 1)
                {
                    AssertTrue(merge.segments.Count <= mp.GetMergeFactor());
                    long totalSize = 0;
                    long totalDocs = 0;
                    foreach (SegmentCommitInfo seg in merge.segments)
                    {
                        long segSize = mp.Size(seg, mergeContext);
                        long segDocs = mp.SizeDocs(seg, mergeContext);
                        AssertTrue(segSize <= mp.maxMergeSize - totalSize);
                        AssertTrue(segDocs <= mp.maxMergeDocs - totalDocs);
                        totalSize += segSize;
                        totalDocs += segDocs;
                    }
                }
            }

            for (int i = 0; i < numSegments; i++)
            {
                int expectedCount = segmentInfos.Info(i).GetDelCount() > 0 ? 1 : 0;
                AssertEquals("Segment " + i + " merge count mismatch", expectedCount, seenCounts[i]);
            }
        }
    }
}
