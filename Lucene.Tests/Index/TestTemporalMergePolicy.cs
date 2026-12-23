using Lucene.Codecs;
using Lucene.Document;
using Lucene.Store;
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
public class TestTemporalMergePolicy : LuceneTestCase
{
    public virtual void TestSkipsMergeWhenCompactionRatioNotMet()
    {
        TemporalMergePolicy policy = BuildPolicy();
        policy.SetMinThreshold(2).SetMaxThreshold(4).SetCompactionRatio(2.0D);
        SegmentCommitInfo large = NewSegment("large", 1000);
        SegmentCommitInfo smallOne = NewSegment("small1", 100);
        SegmentCommitInfo smallTwo = NewSegment("small2", 100);
        Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange> ranges = new Dictionary<SegmentCommitInfo, TemporalMergePolicy.SegmentDateRange>();
        ranges.Put(large, new TemporalMergePolicy.SegmentDateRange(0, 3000));
        ranges.Put(smallOne, new TemporalMergePolicy.SegmentDateRange(0, 2000));
        ranges.Put(smallTwo, new TemporalMergePolicy.SegmentDateRange(0, 1000));
        IDictionary<long, IList<SegmentCommitInfo>> buckets = new TreeMap<long, IList<SegmentCommitInfo>>();
        buckets.Put(0L, DummyArrays.AsList(large, smallOne, smallTwo));
        MergePolicy.MergeSpecification spec = policy.FindMergeCandidates(buckets, ranges);
        AssertNull("Merge should wait for more small segments to accumulate", spec);
    }

    public virtual void TestMergesSubsetWhenRatioSatisfied()
    {
        TemporalMergePolicy policy = BuildPolicy();
        policy.SetMinThreshold(2).SetMaxThreshold(3).SetCompactionRatio(1.6D);
        SegmentCommitInfo segA = NewSegment("segA", 400);
        SegmentCommitInfo segB = NewSegment("segB", 200);
        SegmentCommitInfo segC = NewSegment("segC", 200);
        SegmentCommitInfo segD = NewSegment("segD", 200);
        SegmentCommitInfo segE = NewSegment("segE", 200);
        IList<SegmentCommitInfo> segments = DummyArrays.AsList(segA, segB, segC, segD, segE);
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
        AssertEquals(2, spec.merges.Count);
        AssertEquals(3, spec.merges[0].segments.Count);
        AssertEquals(2, spec.merges[1].segments.Count);
    }

    public virtual void TestForcedMergeReducesSegments()
    {
        TemporalMergePolicy policy = BuildPolicy().DisableExponentialBuckets().SetBaseTimeInSeconds(10);
        SegmentInfos infos = new SegmentInfos(Lucene.Util.Version.LATEST.major);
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
        AssertFalse(spec.merges.IsEmpty());
        AssertEquals(1, spec.merges.Count);
        AssertEquals(3, spec.merges.GetFirst().segments.Count);
    }

    public virtual void TestForcedDeletesMergesRespectThreshold()
    {
        TemporalMergePolicy policy = BuildPolicy().SetForceMergeDeletesPctAllowed(5.0D).DisableExponentialBuckets().SetBaseTimeInSeconds(10);
        SegmentInfos infos = new SegmentInfos(Lucene.Util.Version.LATEST.major);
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
        AssertEquals(1, spec.merges.Count);
        AssertEquals(2, spec.merges.GetFirst().segments.Count);
    }

    public virtual void TestForcedMergeKeepsWindowsDisjoint()
    {
        TemporalMergePolicy policy = BuildPolicy().DisableExponentialBuckets().SetBaseTimeInSeconds(10);
        SegmentInfos infos = new SegmentInfos(Lucene.Util.Version.LATEST.major);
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
        AssertEquals("one merge per window", 2, spec.merges.Count);
        HashSet<HashSet<SegmentCommitInfo>> actual = new HashSet<HashSet<SegmentCommitInfo>>(new HashSetComparer<SegmentCommitInfo>());
        foreach (MergePolicy.OneMerge merge in spec.merges)
        {
            actual.Add(new HashSet<SegmentCommitInfo>(merge.segments));
        }

        HashSet<HashSet<SegmentCommitInfo>> expected = new HashSet<HashSet<SegmentCommitInfo>>(new HashSetComparer<SegmentCommitInfo>());
        expected.Add(new HashSet<SegmentCommitInfo>(DummyArrays.AsList(segA1, segA2)));
        expected.Add(new HashSet<SegmentCommitInfo>(DummyArrays.AsList(segB1, segB2)));
        AssertEquals(expected, actual);
    }

    public virtual void TestForcedDeletesKeepWindowsDisjoint()
    {
        TemporalMergePolicy policy = BuildPolicy().SetForceMergeDeletesPctAllowed(5.0D).DisableExponentialBuckets().SetBaseTimeInSeconds(10);
        SegmentInfos infos = new SegmentInfos(Lucene.Util.Version.LATEST.major);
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
        AssertEquals(1, spec.merges.Count);
        IList<SegmentCommitInfo> mergedSegments = spec.merges.GetFirst().segments;
        AssertEquals(2, mergedSegments.Count);
        AssertTrue(mergedSegments.Contains(segA1));
        AssertTrue(mergedSegments.Contains(segA2));
    }

    private TemporalMergePolicy BuildPolicy()
    {
        return new TemporalMergePolicy().SetTemporalField("ts");
    }

    private SegmentCommitInfo NewSegment(string name, int maxDoc)
    {
        string segmentName = name.StartsWith("_") ? name.ToLowerCase(Locale.ROOT) : "_" + name.ToLowerCase(Locale.ROOT);
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(new ByteBuffersDirectory(), Lucene.Util.Version.LATEST, Lucene.Util.Version.LATEST, segmentName, maxDoc, false, true, Codec.GetDefault(), Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.Singleton(IndexFileNames.SegmentFileName(segmentName, "", "si")));
        return new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
    }

    public virtual void TestMergesWorkWithUncommittedSegments()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        TemporalMergePolicy policy = new TemporalMergePolicy().SetTemporalField("timestamp_tl").SetBaseTimeInSeconds(3600).SetMinThreshold(3).SetMaxThreshold(4).SetCompactionRatio(1.0);
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
        config.SetMergePolicy(policy);
        config.SetMaxBufferedDocs(10);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        long nowMillis = 1769540949799L;
        long nowMicros = nowMillis * 1000;
        for (int segment = 0; segment < 4; segment++)
        {
            for (int doc = 0; doc < 10; doc++)
            {
                Lucene.Document.Document d = new Lucene.Document.Document();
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
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        int finalSegmentCount = reader.Leaves().Count;
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
        AssertTrue("Temporal merging should work on uncommitted segments (Codec approach)", finalSegmentCount < 4);
    }

    private TemporalMergePolicy.SegmentDateRange Range(long maxMillis)
    {
        return new TemporalMergePolicy.SegmentDateRange(0, maxMillis);
    }

    private record StubMergeContext(IDictionary<SegmentCommitInfo, int> deleteCounts, ISet<SegmentCommitInfo> mergingSegments) : MergePolicy.MergeContext
    {
        internal StubMergeContext() : this(Collections.EmptyMap<SegmentCommitInfo, int>(), Collections.EmptySet<SegmentCommitInfo>())
        {
        }

        internal StubMergeContext(IDictionary<SegmentCommitInfo, int> deleteCounts) : this(deleteCounts, Collections.EmptySet<SegmentCommitInfo>())
        {
        }

        public virtual int NumDeletesToMerge(SegmentCommitInfo info)
        {
            return deleteCounts.GetOrDefault(info, 0);
        }

        public virtual int NumDeletedDocs(SegmentCommitInfo info)
        {
            return NumDeletesToMerge(info);
        }

        public virtual InfoStream GetInfoStream()
        {
            return InfoStream.NO_OUTPUT;
        }

        public virtual ISet<SegmentCommitInfo> GetMergingSegments()
        {
            return mergingSegments;
        }
    }
}