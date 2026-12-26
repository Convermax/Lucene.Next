using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestTemporalMergePolicy : LuceneTestCase
{
    public virtual void TestSkipsMergeWhenCompactionRatioNotMet()
    {
        TemporalMergePolicy policy = BuildPolicy();
        policy.MinThreshold = 2;
        policy.MaxThreshold = 4;
        policy.CompactionRatio = 2.0D;
        SegmentCommitInfo large = NewSegment("large", 1000);
        SegmentCommitInfo smallOne = NewSegment("small1", 100);
        SegmentCommitInfo smallTwo = NewSegment("small2", 100);
        Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange> ranges = new Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange>();
        ranges.Put(large, new TemporalMergePolicy.SegmentDateRange(0, 3000));
        ranges.Put(smallOne, new TemporalMergePolicy.SegmentDateRange(0, 2000));
        ranges.Put(smallTwo, new TemporalMergePolicy.SegmentDateRange(0, 1000));
        IDictionary<long, IList<SegmentCommitInfo>> buckets = new TreeMap<long, IList<SegmentCommitInfo>>();
        buckets.Put(0L, Arrays.AsList(large, smallOne, smallTwo));
        MergePolicy.MergeSpecification spec = policy.FindMergeCandidates(buckets, ranges);
        AssertNull("Merge should wait for more small segments to accumulate", spec);
    }

    public virtual void TestMergesSubsetWhenRatioSatisfied()
    {
        TemporalMergePolicy policy = BuildPolicy();
        policy.MinThreshold = 2;
        policy.MaxThreshold = 3;
        policy.CompactionRatio = 1.6D;
        SegmentCommitInfo segA = NewSegment("segA", 400);
        SegmentCommitInfo segB = NewSegment("segB", 200);
        SegmentCommitInfo segC = NewSegment("segC", 200);
        SegmentCommitInfo segD = NewSegment("segD", 200);
        SegmentCommitInfo segE = NewSegment("segE", 200);
        IList<SegmentCommitInfo> segments = Arrays.AsList(segA, segB, segC, segD, segE);
        Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange> ranges = new Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange>();
        long timestamp = 5000;
        foreach (SegmentCommitInfo segment in segments)
        {
            ranges.Put(segment, new TemporalMergePolicy.SegmentDateRange(timestamp - 100, timestamp));
            timestamp -= 100;
        }

        IDictionary<long, IList<SegmentCommitInfo>> buckets = new TreeMap<long, IList<SegmentCommitInfo>>();
        buckets.Put(0L, segments);
        MergePolicy.MergeSpecification spec = policy.FindMergeCandidates(buckets, ranges);
        AssertNotNull(spec);
        AssertEquals(2, spec.Merges.Count);
        AssertEquals(3, spec.Merges[0].Segments.Count);
        AssertEquals(2, spec.Merges[1].Segments.Count);
    }

    public virtual void TestForcedMergeReducesSegments()
    {
        TemporalMergePolicy policy = BuildPolicy().DisableExponentialBuckets();
        policy.BaseTimeInSeconds = 10;
        SegmentInfos infos = new SegmentInfos(Version.Latest.Major);
        SegmentCommitInfo segA = NewSegment("forceA", 400);
        SegmentCommitInfo segB = NewSegment("forceB", 300);
        SegmentCommitInfo segC = NewSegment("forceC", 200);
        infos.Add(segA);
        infos.Add(segB);
        infos.Add(segC);
        Dictionary<SegmentCommitInfo, bool> segmentsToMerge = new Dictionary<SegmentCommitInfo, bool>();
        segmentsToMerge.Put(segA, true);
        segmentsToMerge.Put(segB, true);
        segmentsToMerge.Put(segC, true);
        Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange> ranges = new Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange>();
        ranges.Put(segA, Range(10000));
        ranges.Put(segB, Range(11000));
        ranges.Put(segC, Range(12000));
        policy.SetSegmentDateRangeOverrides(ranges);
        MergePolicy.MergeSpecification spec = policy.FindForcedMerges(infos, 1, segmentsToMerge, new StubMergeContext());
        AssertNotNull(spec);
        AssertFalse(spec.Merges.IsEmpty());
        AssertEquals(1, spec.Merges.Count);
        AssertEquals(3, spec.Merges.GetFirst().Segments.Count);
    }

    public virtual void TestForcedDeletesMergesRespectThreshold()
    {
        TemporalMergePolicy policy = BuildPolicy();
        policy.ForceMergeDeletesPctAllowed = 5.0D;
        policy.DisableExponentialBuckets();
        policy.BaseTimeInSeconds = 10;
        SegmentInfos infos = new SegmentInfos(Version.Latest.Major);
        SegmentCommitInfo segA = NewSegment("delA", 100);
        SegmentCommitInfo segB = NewSegment("delB", 100);
        SegmentCommitInfo segC = NewSegment("delC", 100);
        infos.Add(segA);
        infos.Add(segB);
        infos.Add(segC);
        Dictionary<SegmentCommitInfo, int> deletes = new Dictionary<SegmentCommitInfo, int>();
        deletes.Put(segA, 10);
        deletes.Put(segB, 1);
        deletes.Put(segC, 20);
        Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange> ranges = new Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange>();
        ranges.Put(segA, Range(10000));
        ranges.Put(segB, Range(11000));
        ranges.Put(segC, Range(12000));
        policy.SetSegmentDateRangeOverrides(ranges);
        MergePolicy.MergeSpecification spec = policy.FindForcedDeletesMerges(infos, new StubMergeContext(deletes));
        AssertNotNull(spec);
        AssertEquals(1, spec.Merges.Count);
        AssertEquals(2, spec.Merges.GetFirst().Segments.Count);
    }

    public virtual void TestForcedMergeKeepsWindowsDisjoint()
    {
        TemporalMergePolicy policy = BuildPolicy().DisableExponentialBuckets();
        policy.BaseTimeInSeconds = 10;
        SegmentInfos infos = new SegmentInfos(Version.Latest.Major);
        SegmentCommitInfo segA1 = NewSegment("bucketA1", 100);
        SegmentCommitInfo segA2 = NewSegment("bucketA2", 100);
        SegmentCommitInfo segB1 = NewSegment("bucketB1", 100);
        SegmentCommitInfo segB2 = NewSegment("bucketB2", 100);
        infos.Add(segA1);
        infos.Add(segA2);
        infos.Add(segB1);
        infos.Add(segB2);
        Dictionary<SegmentCommitInfo, bool> segmentsToMerge = new Dictionary<SegmentCommitInfo, bool>();
        segmentsToMerge.Put(segA1, true);
        segmentsToMerge.Put(segA2, true);
        segmentsToMerge.Put(segB1, true);
        segmentsToMerge.Put(segB2, true);
        Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange> ranges = new Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange>();
        ranges.Put(segA1, Range(5000));
        ranges.Put(segA2, Range(6000));
        ranges.Put(segB1, Range(25000));
        ranges.Put(segB2, Range(26000));
        policy.SetSegmentDateRangeOverrides(ranges);
        MergePolicy.MergeSpecification spec = policy.FindForcedMerges(infos, 1, segmentsToMerge, new StubMergeContext());
        AssertNotNull(spec);
        AssertEquals("one merge per window", 2, spec.Merges.Count);
        HashSet<HashSet<SegmentCommitInfo>> actual = new HashSet<HashSet<SegmentCommitInfo>>(new HashSetComparer<SegmentCommitInfo>());
        foreach (MergePolicy.OneMerge merge in spec.Merges)
        {
            actual.Add(new HashSet<SegmentCommitInfo>(merge.Segments));
        }

        HashSet<HashSet<SegmentCommitInfo>> expected = new HashSet<HashSet<SegmentCommitInfo>>(new HashSetComparer<SegmentCommitInfo>());
        expected.Add(new HashSet<SegmentCommitInfo>(Arrays.AsList(segA1, segA2)));
        expected.Add(new HashSet<SegmentCommitInfo>(Arrays.AsList(segB1, segB2)));
        AssertEquals(expected, actual);
    }

    public virtual void TestForcedDeletesKeepWindowsDisjoint()
    {
        TemporalMergePolicy policy = BuildPolicy();
        policy.ForceMergeDeletesPctAllowed = 5.0D;
        policy.DisableExponentialBuckets();
        policy.BaseTimeInSeconds = 10;
        SegmentInfos infos = new SegmentInfos(Version.Latest.Major);
        SegmentCommitInfo segA1 = NewSegment("delA1", 100);
        SegmentCommitInfo segA2 = NewSegment("delA2", 100);
        SegmentCommitInfo segB1 = NewSegment("delB1", 100);
        infos.Add(segA1);
        infos.Add(segA2);
        infos.Add(segB1);
        Dictionary<SegmentCommitInfo, int> deletes = new Dictionary<SegmentCommitInfo, int>();
        deletes.Put(segA1, 20);
        deletes.Put(segA2, 15);
        deletes.Put(segB1, 12);
        Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange> ranges = new Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange>();
        ranges.Put(segA1, Range(5000));
        ranges.Put(segA2, Range(6000));
        ranges.Put(segB1, Range(25000));
        policy.SetSegmentDateRangeOverrides(ranges);
        MergePolicy.MergeSpecification spec = policy.FindForcedDeletesMerges(infos, new StubMergeContext(deletes));
        AssertNotNull(spec);
        AssertEquals(1, spec.Merges.Count);
        IList<SegmentCommitInfo> mergedSegments = spec.Merges.GetFirst().Segments;
        AssertEquals(2, mergedSegments.Count);
        AssertTrue(mergedSegments.Contains(segA1));
        AssertTrue(mergedSegments.Contains(segA2));
    }

    private TemporalMergePolicy BuildPolicy()
    {
        return new TemporalMergePolicy() { TemporalField = "ts" };
    }

    private SegmentCommitInfo NewSegment(string name, int maxDoc)
    {
        string segmentName = name.StartsWith("_") ? name.ToLowerCase(Locale.Root) : "_" + name.ToLowerCase(Locale.Root);
        SegmentInfo info = new SegmentInfo(new ByteBuffersDirectory(), Version.Latest, Version.Latest, segmentName, maxDoc, false, true, Codec.Default, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.Singleton(IndexFileNames.SegmentFileName(segmentName, "", "si")));
        return new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
    }

    public virtual void TestMergesWorkWithUncommittedSegments()
    {
        Directory dir = new ByteBuffersDirectory();
        TemporalMergePolicy policy = new TemporalMergePolicy()
        {
            TemporalField = "timestamp_tl",
            BaseTimeInSeconds = 3600,
            MinThreshold = 3,
            MaxThreshold = 4,
            CompactionRatio = 1.0
        };
        IndexWriterConfig config = new IndexWriterConfig();
        config.MergePolicy = policy;
        config.MaxBufferedDocs = 10;
        IndexWriter writer = new IndexWriter(dir, config);
        long nowMillis = 1769540949799L;
        long nowMicros = nowMillis * 1000;
        for (int segment = 0; segment < 4; segment++)
        {
            for (int doc = 0; doc < 10; doc++)
            {
                Document d = new Document();
                long timestamp = nowMicros + (doc * 1000000L);
                d.Add(new LongPoint("timestamp_tl", timestamp));
                d.Add(new NumericDocValuesField("timestamp_tl", timestamp));
                writer.AddDocument(d);
            }

            // Flush to create segment but DON'T commit
            writer.Flush();
        }

        // Force a merge check - this will use TemporalMergePolicy.findMerges()
        // which calls extractSegmentDateRanges() to read uncommitted segments
        writer.MaybeMerge();
        writer.ForceMerge(1, true);
        writer.Commit();
        DirectoryReader reader = DirectoryReader.Open(dir);
        int finalSegmentCount = reader.Leaves.Count;
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
        AssertTrue("Temporal merging should work on uncommitted segments (Codec approach)", finalSegmentCount < 4);
    }

    private TemporalMergePolicy.SegmentDateRange Range(long maxMillis)
    {
        return new TemporalMergePolicy.SegmentDateRange(0, maxMillis);
    }

    private record StubMergeContext(IDictionary<SegmentCommitInfo, int> DeleteCounts, ISet<SegmentCommitInfo> MergingSegments) : MergePolicy.IMergeContext
    {
        internal StubMergeContext() : this(Collections.EmptyMap<SegmentCommitInfo, int>(), Collections.EmptySet<SegmentCommitInfo>())
        {
        }

        internal StubMergeContext(IDictionary<SegmentCommitInfo, int> deleteCounts) : this(deleteCounts, Collections.EmptySet<SegmentCommitInfo>())
        {
        }

        public virtual int GetNumDeletesToMerge(SegmentCommitInfo info)
        {
            return DeleteCounts.GetOrDefault(info, 0);
        }

        public virtual int GetNumDeletedDocs(SegmentCommitInfo info)
        {
            return GetNumDeletesToMerge(info);
        }

        public virtual InfoStream InfoStream => InfoStream.NoOutput;
    }
}
