using Lucene.Search;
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

namespace Lucene.Document;
public class TestRangeFilteredBulkScorer : LuceneTestCase
{
    public virtual void TestCollectRangeClipsToQueryInterval()
    {
        BulkScorer bs = NewBulkScorer(20, 80);
        var collector = new RangeRecordingCollector();
        int next = bs.Score(collector, null, 0, 100);
        AssertCollectedRanges(ListUtils.Of<int[]>(new int[] { 20, 80 }), collector.ranges);
        AssertTrue(next >= 100);
    }

    public virtual void TestScoreWhenWindowEndsBeforeRange()
    {
        BulkScorer bs = NewBulkScorer(50, 100);
        var collector = new RangeRecordingCollector();
        int next = bs.Score(collector, null, 0, 40);
        AssertTrue(collector.ranges.IsEmpty());
        AssertEquals(50, next);
    }

    public virtual void TestScoreWhenWindowStartsAtOrAfterRangeEnd()
    {
        BulkScorer bs = NewBulkScorer(10, 50);
        var collector = new RangeRecordingCollector();
        int next = bs.Score(collector, null, 55, 200);
        AssertTrue(collector.ranges.IsEmpty());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, next);
    }

    public virtual void TestEmptyScoringWindowInsideRange()
    {
        BulkScorer bs = NewBulkScorer(20, 80);
        var collector = new RangeRecordingCollector();
        int next = bs.Score(collector, null, 40, 40);
        AssertTrue(collector.ranges.IsEmpty());
        AssertEquals(40, next);
    }

    public virtual void TestCost()
    {
        AssertEquals(30L, NewBulkScorer(10, 40).Cost());
    }

    public virtual void TestCompetitiveIteratorRaisesMin()
    {
        BulkScorer bs = NewBulkScorer(10, 60);
        var collector = new RangeRecordingCollector();
        DocIdSetIterator competitive = DocIdSetIterator.Range(25, 100);
        AssertEquals(25, competitive.NextDoc());
        collector.SetCompetitiveIterator(competitive);
        int next = bs.Score(collector, null, 0, 100);
        AssertCollectedRanges(ListUtils.Of<int[]>(new int[] { 25, 60 }), collector.ranges);
        AssertTrue(next >= 100);
    }

    public virtual void TestAcceptDocsAllLiveMatchesNoAcceptDocs()
    {
        BulkScorer bs = NewBulkScorer(10, 40);
        var bits = new FixedBitSet(200);
        bits.Set(0, 200);
        var collector = new RangeRecordingCollector();
        int next = bs.Score(collector, bits, 0, 100);
        AssertCollectedRanges(ListUtils.Of<int[]>(new int[] { 10, 40 }), collector.ranges);
        AssertTrue(next >= 100);
    }

    public virtual void TestAcceptDocsSplitsAroundDeletedDoc()
    {
        BulkScorer bs = NewBulkScorer(10, 20);
        var bits = new FixedBitSet(30);
        bits.Set(10, 20);
        bits.Clear(15);
        var collector = new RangeRecordingCollector();
        bs.Score(collector, bits, 0, 100);
        AssertCollectedRanges(ListUtils.Of(new int[] { 10, 15 }, new int[] { 16, 20 }), collector.ranges);
    }

    public virtual void TestAcceptDocsNoDocsLiveInWindow()
    {
        BulkScorer bs = NewBulkScorer(10, 30);
        var bits = new FixedBitSet(50);
        var collector = new RangeRecordingCollector();
        int next = bs.Score(collector, bits, 0, 100);
        AssertTrue(collector.ranges.IsEmpty());
        AssertTrue(next >= 100);
    }

    private static RangeBulkScorer NewBulkScorer(int rangeMin, int rangeMaxExclusive)
    {
        var iterator = DocIdSetIterator.Range(rangeMin, rangeMaxExclusive);
        return new RangeBulkScorer(iterator, 1F, rangeMin, rangeMaxExclusive);
    }

    /// <summary>
    /// Records {@link LeafCollector#collectRange} calls as {@code [min inclusive, max exclusive)}.
    /// </summary>
    private class RangeRecordingCollector : LeafCollector
    {
        internal readonly IList<int[]> ranges = new List<int[]>();
        private DocIdSetIterator competitiveIterator;
        internal virtual void SetCompetitiveIterator(DocIdSetIterator competitiveIterator)
        {
            this.competitiveIterator = competitiveIterator;
        }

        public virtual void SetScorer(Scorable scorer)
        {
        }

        public virtual void Collect(int doc)
        {
            Fail("collect should not be used when testing collectRange path");
        }

        public virtual void CollectRange(int min, int max)
        {
            ranges.Add(new int[] { min, max });
        }

        public virtual DocIdSetIterator CompetitiveIterator()
        {
            return competitiveIterator;
        }
    }

    private static void AssertCollectedRanges(IList<int[]> expected, IList<int[]> actual)
    {
        AssertEquals(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            AssertArrayEquals(expected[i], actual[i]);
        }
    }
}