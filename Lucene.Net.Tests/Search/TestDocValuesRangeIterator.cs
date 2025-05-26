using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestDocValuesRangeIterator : LuceneTestCase
{
    public virtual void TestSingleLevel()
    {
        DoTestBasics(false);
    }

    public virtual void TestMultipleLevels()
    {
        DoTestBasics(true);
    }

    private void DoTestBasics(bool doLevels)
    {
        long queryMin = 10;
        long queryMax = 20;
        // Test with both gaps and no-gaps in the ranges:
        NumericDocValues values = DocValues(queryMin, queryMax);
        NumericDocValues values2 = DocValues(queryMin, queryMax);
        AtomicBoolean twoPhaseCalled = new AtomicBoolean();
        TwoPhaseIterator twoPhase = TwoPhaseIterator(values, queryMin, queryMax, twoPhaseCalled);
        AtomicBoolean twoPhaseCalled2 = new AtomicBoolean();
        TwoPhaseIterator twoPhase2 = TwoPhaseIterator(values2, queryMin, queryMax, twoPhaseCalled2);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, doLevels);
        DocValuesSkipper skipper2 = DocValuesSkipper(queryMin, queryMax, doLevels);
        DocValuesRangeIterator rangeIterator = new DocValuesRangeIterator(twoPhase, skipper, queryMin, queryMax, false);
        DocValuesRangeIterator rangeIteratorWithGaps = new DocValuesRangeIterator(twoPhase2, skipper2, queryMin, queryMax, true);
        DocValuesRangeIterator.Approximation rangeApproximation = (DocValuesRangeIterator.Approximation)(rangeIterator.Approximation());
        DocValuesRangeIterator.Approximation rangeApproximationWithGaps = (DocValuesRangeIterator.Approximation)(rangeIteratorWithGaps.Approximation());
        AssertEquals(100, rangeApproximation.Advance(100));
        AssertEquals(100, rangeApproximationWithGaps.Advance(100));
        AssertEquals(DocValuesRangeIterator.Match.YES, rangeApproximation.match);
        AssertEquals(DocValuesRangeIterator.Match.MAYBE, rangeApproximationWithGaps.match);
        AssertEquals(255, rangeApproximation.upTo);
        if (doLevels)
        {
            AssertEquals(127, rangeApproximationWithGaps.upTo);
        }
        else
        {
            AssertEquals(255, rangeApproximationWithGaps.upTo);
        }

        AssertTrue(rangeIterator.Matches());
        AssertTrue(rangeIteratorWithGaps.Matches());
        // we did not advance doc values
        AssertTrue(values.DocID() < rangeApproximation.DocID());
        AssertEquals(values2.DocID(), rangeApproximationWithGaps.DocID()); // we _did_ advance doc values
        AssertFalse(twoPhaseCalled.Get());
        AssertTrue(twoPhaseCalled2.Get());
        twoPhaseCalled2.Set(false);
        AssertEquals(768, rangeApproximation.Advance(300));
        AssertEquals(768, rangeApproximationWithGaps.Advance(300));
        AssertEquals(DocValuesRangeIterator.Match.MAYBE, rangeApproximation.match);
        AssertEquals(DocValuesRangeIterator.Match.MAYBE, rangeApproximationWithGaps.match);
        if (doLevels)
        {
            AssertEquals(831, rangeApproximation.upTo);
            AssertEquals(831, rangeApproximationWithGaps.upTo);
        }
        else
        {
            AssertEquals(1023, rangeApproximation.upTo);
            AssertEquals(1023, rangeApproximationWithGaps.upTo);
        }

        for (int i = 0; i < 10; ++i)
        {
            AssertEquals(values.DocID(), rangeApproximation.DocID());
            AssertEquals(values2.DocID(), rangeApproximationWithGaps.DocID());
            AssertEquals(twoPhase.Matches(), rangeIterator.Matches());
            AssertEquals(twoPhase2.Matches(), rangeIteratorWithGaps.Matches());
            AssertTrue(twoPhaseCalled.Get());
            AssertTrue(twoPhaseCalled2.Get());
            twoPhaseCalled.Set(false);
            twoPhaseCalled2.Set(false);
            rangeApproximation.NextDoc();
            rangeApproximationWithGaps.NextDoc();
        }

        AssertEquals(1100, rangeApproximation.Advance(1099));
        AssertEquals(1100, rangeApproximationWithGaps.Advance(1099));
        AssertEquals(DocValuesRangeIterator.Match.IF_DOC_HAS_VALUE, rangeApproximation.match);
        AssertEquals(DocValuesRangeIterator.Match.MAYBE, rangeApproximationWithGaps.match);
        AssertEquals(1024 + 256 - 1, rangeApproximation.upTo);
        if (doLevels)
        {
            AssertEquals(1024 + 128 - 1, rangeApproximationWithGaps.upTo);
        }
        else
        {
            AssertEquals(1024 + 256 - 1, rangeApproximationWithGaps.upTo);
        }

        AssertEquals(values.DocID(), rangeApproximation.DocID());
        AssertEquals(values2.DocID(), rangeApproximationWithGaps.DocID());
        AssertTrue(rangeIterator.Matches());
        AssertTrue(rangeIteratorWithGaps.Matches());
        AssertFalse(twoPhaseCalled.Get());
        AssertTrue(twoPhaseCalled2.Get());
        twoPhaseCalled2.Set(false);
        AssertEquals(1024 + 768, rangeApproximation.Advance(1024 + 300));
        AssertEquals(1024 + 768, rangeApproximationWithGaps.Advance(1024 + 300));
        AssertEquals(DocValuesRangeIterator.Match.MAYBE, rangeApproximation.match);
        AssertEquals(DocValuesRangeIterator.Match.MAYBE, rangeApproximationWithGaps.match);
        if (doLevels)
        {
            AssertEquals(1024 + 831, rangeApproximation.upTo);
            AssertEquals(1024 + 831, rangeApproximationWithGaps.upTo);
        }
        else
        {
            AssertEquals(2047, rangeApproximation.upTo);
            AssertEquals(2047, rangeApproximationWithGaps.upTo);
        }

        for (int i = 0; i < 10; ++i)
        {
            AssertEquals(values.DocID(), rangeApproximation.DocID());
            AssertEquals(values2.DocID(), rangeApproximationWithGaps.DocID());
            AssertEquals(twoPhase.Matches(), rangeIterator.Matches());
            AssertEquals(twoPhase2.Matches(), rangeIteratorWithGaps.Matches());
            AssertTrue(twoPhaseCalled.Get());
            AssertTrue(twoPhaseCalled2.Get());
            twoPhaseCalled.Set(false);
            twoPhaseCalled2.Set(false);
            rangeApproximation.NextDoc();
            rangeApproximationWithGaps.NextDoc();
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, rangeApproximation.Advance(2048));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, rangeApproximationWithGaps.Advance(2048));
    }

    // Fake numeric doc values so that:
    // docs 0-256 all match
    // docs in 256-512 are all greater than queryMax
    // docs in 512-768 are all less than queryMin
    // docs in 768-1024 have some docs that match the range, others not
    // docs in 1024-2048 follow a similar pattern as docs in 0-1024 except that not all docs have a
    // value
    private static NumericDocValues DocValues(long queryMin, long queryMax)
    {
        return new AnonymousNumericDocValues(queryMin, queryMax);
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        internal int doc = -1;
        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target < 1024)
            {
                // dense up to 1024
                return doc = target;
            }
            else if (doc < 2047)
            {
                // 50% docs have a value up to 2048
                return doc = target + (target & 1);
            }
            else
            {
                return doc = DocIdSetIterator.NO_MORE_DOCS;
            }
        }

        public override long LongValue()
        {
            int d = doc % 1024;
            if (d < 128)
            {
                return (queryMin + queryMax) >> 1;
            }
            else if (d < 256)
            {
                return queryMax + 1;
            }
            else if (d < 512)
            {
                return queryMin - 1;
            }
            else
            {
                return (d / 2) % 3 switch
                {
                    0 => queryMin - 1,
                    1 => queryMax + 1,
                    2 => (queryMin + queryMax) >> 1,
                    _ => new InvalidOperationException()};
            }
        }

        public override long Cost()
        {
            return 42;
        }

        private readonly long queryMin;
        private readonly long queryMax;
        public AnonymousNumericDocValues(long queryMin, long queryMax)
        {
            this.queryMin = queryMin;
            this.queryMax = queryMax;
        }
    }

    private static TwoPhaseIterator TwoPhaseIterator(NumericDocValues values, long queryMin, long queryMax, AtomicBoolean twoPhaseCalled)
    {
        return new AnonymousTwoPhaseIterator(values, twoPhaseCalled, values, queryMin, queryMax);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            twoPhaseCalled.Set(true);
            long v = values.LongValue();
            return v >= queryMin && v <= queryMax;
        }

        public override float MatchCost()
        {
            // 2 comparisons
            return 2F;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
        private readonly AtomicBoolean twoPhaseCalled;
        private readonly NumericDocValues values;
        private readonly long queryMin;
        private readonly long queryMax;
        public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator values, AtomicBoolean twoPhaseCalled, NumericDocValues values, long queryMin, long queryMax) : base(values)
        {
            this.values = values;
            this.twoPhaseCalled = twoPhaseCalled;
            this.values = values;
            this.queryMin = queryMin;
            this.queryMax = queryMax;
        }
    }

    private static DocValuesSkipper DocValuesSkipper(long queryMin, long queryMax, bool doLevels)
    {
        return new AnonymousDocValuesSkipper(doLevels, queryMin, queryMax);
    }

    private sealed class AnonymousDocValuesSkipper : DocValuesSkipper
    {
        internal int doc = -1;
        public override void Advance(int target)
        {
            doc = target;
        }

        public override int NumLevels()
        {
            return doLevels ? 3 : 1;
        }

        public override int MinDocID(int level)
        {
            int rangeLog = 9 - NumLevels() + level;
            // the level is the log2 of the interval
            if (doc < 0)
            {
                return -1;
            }
            else if (doc >= 2048)
            {
                return DocIdSetIterator.NO_MORE_DOCS;
            }
            else
            {
                int mask = (1 << rangeLog) - 1;
                // prior multiple of 2^level
                return doc & ~mask;
            }
        }

        public override int MaxDocID(int level)
        {
            int rangeLog = 9 - NumLevels() + level;
            int minDocID = MinDocID(level);
            return minDocID switch
            {
                -1 => -1,
                DocIdSetIterator.NO_MORE_DOCS => DocIdSetIterator.NO_MORE_DOCS,
                _ => minDocID + (1 << rangeLog) - 1
            };
        }

        public override long MinValue(int level)
        {
            int d = doc % 1024;
            if (d < 128)
            {
                return queryMin;
            }
            else if (d < 256)
            {
                return queryMax + 1;
            }
            else if (d < 768)
            {
                return queryMin - 1;
            }
            else
            {
                return queryMin - 1;
            }
        }

        public override long MaxValue(int level)
        {
            int d = doc % 1024;
            if (d < 128)
            {
                return queryMax;
            }
            else if (d < 256)
            {
                return queryMax + 1;
            }
            else if (d < 768)
            {
                return queryMin - 1;
            }
            else
            {
                return queryMax + 1;
            }
        }

        public override int DocCount(int level)
        {
            int rangeLog = 9 - NumLevels() + level;
            if (doc < 1024)
            {
                return 1 << rangeLog;
            }
            else
            {
                // half docs have a value
                return 1 << rangeLog >> 1;
            }
        }

        public override long MinValue()
        {
            return long.MinValue;
        }

        public override long MaxValue()
        {
            return long.MaxValue;
        }

        public override int DocCount()
        {
            return 1024 + 1024 / 2;
        }

        private readonly bool doLevels;
        private readonly long queryMin;
        private readonly long queryMax;
        public AnonymousDocValuesSkipper(bool doLevels, long queryMin, long queryMax)
        {
            this.doLevels = doLevels;
            this.queryMin = queryMin;
            this.queryMax = queryMax;
        }
    }
}