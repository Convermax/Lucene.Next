using Lucene.Index;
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

namespace Lucene.Search;
public class TestSortedNumericDocValuesRangeIterator : BaseDocValuesSkipperTests
{
    private static readonly long QUERY_MIN = 10;
    private static readonly long QUERY_MAX = 20;
    /// <summary>
    /// Returns the two sorted values for a given doc. Block-level min/max values are consistent with
    /// the skipper from {@link BaseDocValuesSkipperTests#docValuesSkipper}.
    /// </summary>
    private static long[] DocValuePair(int doc, long queryMin, long queryMax)
    {
        int d = doc % 1024;
        long mid = (queryMin + queryMax) >> 1;
        if (d < 128)
        {
            return new long[]
            {
                queryMin,
                queryMax
            };
        }
        else if (d < 256)
        {
            return new long[]
            {
                queryMax + 1,
                queryMax + 1
            };
        }
        else if (d < 512)
        {
            return new long[]
            {
                queryMin - 1,
                queryMin - 1
            };
        }
        else
        {
            return ((d / 2) % 3) switch
            {
                0 => new long[]
                {
                    queryMin - 1,
                    queryMax + 1
                },
                1 => new long[]
                {
                    queryMin,
                    queryMax + 1
                },
                2 => new long[]
                {
                    queryMin - 1,
                    mid
                },
                _ => throw new InvalidOperationException()};
        }
    }

    private static bool ValueInRange(int doc)
    {
        long[] vals = DocValuePair(doc, QUERY_MIN, QUERY_MAX);
        foreach (long v in vals)
        {
            if (v >= QUERY_MIN && v <= QUERY_MAX)
            {
                return true;
            }
        }

        return false;
    }

    private static bool DocHasValue(int doc)
    {
        return doc < DENSE_END || (doc < 2048 && (doc & 1) == 0);
    }

    private static IList<int> ExpectedMatches()
    {
        IList<int> matches = new List<int>();
        for (int doc = 0; doc < 2048; doc++)
        {
            if (DocHasValue(doc) && ValueInRange(doc))
            {
                matches.Add(doc);
            }
        }

        return matches;
    }

    private static SortedNumericDocValues SortedNumericDocValues(long queryMin, long queryMax)
    {
        SortedNumericDocValues values = NewSortedNumericDocValues(queryMin, queryMax);
        // Enforce the forward-only iteration contracts like real sparse implementations rely on.
        return AssertingLeafReader.AssertingSortedNumericDocValues.Create(values, MAX_DOC);
    }

    private static SortedNumericDocValues NewSortedNumericDocValues(long queryMin, long queryMax)
    {
        return new AnonymousSortedNumericDocValues(queryMin, queryMax);
    }

    private sealed class AnonymousSortedNumericDocValues : SortedNumericDocValues
    {
        internal int doc = -1;
        internal int valueIdx = 0;
        public override bool AdvanceExact(int target)
        {
            doc = target;
            valueIdx = 0;
            return DocHasValue(target);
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
            valueIdx = 0;
            if (target >= 2048)
            {
                return doc = DocIdSetIterator.NO_MORE_DOCS;
            }
            else if (target < DENSE_END)
            {
                return doc = target;
            }
            else
            {
                int d = target + (target & 1);
                return doc = (d >= 2048) ? DocIdSetIterator.NO_MORE_DOCS : d;
            }
        }

        public override int DocValueCount()
        {
            return 2;
        }

        public override long NextValue()
        {
            long[] vals = DocValuePair(doc, queryMin, queryMax);
            return vals[valueIdx++];
        }

        public override long Cost()
        {
            return 42;
        }

        private readonly long queryMin;
        private readonly long queryMax;
        public AnonymousSortedNumericDocValues(long queryMin, long queryMax)
        {
            this.queryMin = queryMin;
            this.queryMax = queryMax;
        }
    }

    private static IList<int> CollectMatches(DocValuesRangeIterator iter)
    {
        IList<int> matches = new List<int>();
        DocIdSetIterator approx = iter.Approximation();
        while (approx.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            if (iter.Matches())
            {
                matches.Add(approx.DocID());
            }
        }

        return matches;
    }

    private DocValuesRangeIterator CreateIterator(bool multiLevel)
    {
        SortedNumericDocValues values = SortedNumericDocValues(QUERY_MIN, QUERY_MAX);
        DocValuesSkipper skipper = DocValuesSkipper(QUERY_MIN, QUERY_MAX, multiLevel);
        return DocValuesRangeIterator.ForRange(values, skipper, QUERY_MIN, QUERY_MAX);
    }

    private static FixedBitSet ExpectedBitSet()
    {
        FixedBitSet bitSet = new FixedBitSet(2048);
        foreach (int doc in ExpectedMatches())
        {
            bitSet.Set(doc);
        }

        return bitSet;
    }

    public virtual void TestCorrectResultsSingleLevel()
    {
        AssertEquals(ExpectedMatches(), CollectMatches(CreateIterator(false)));
    }

    public virtual void TestCorrectResultsMultipleLevels()
    {
        AssertEquals(ExpectedMatches(), CollectMatches(CreateIterator(true)));
    }

    public virtual void TestTwoPhaseIntoBitSetMatchesExpected()
    {
        DocValuesRangeIterator iterator = CreateIterator(true);
        AssertEquals(0, iterator.Approximation().NextDoc());
        FixedBitSet actual = new FixedBitSet(2048);
        iterator.IntoBitSet(2048, actual, 0);
        AssertEquals(ExpectedBitSet(), actual);
    }

    public virtual void TestDefaultRangeIntoBitSetMatchesExpected()
    {
        SortedNumericDocValues values = SortedNumericDocValues(QUERY_MIN, QUERY_MAX);
        FixedBitSet actual = new FixedBitSet(2048);
        values.RangeIntoBitSet(0, 2048, QUERY_MIN, QUERY_MAX, actual, 0);
        AssertEquals(ExpectedBitSet(), actual);
    }

    public virtual void TestMatchOnFirstValueInRange()
    {
        // Doc 512: (512/2)%3 = 1 → values [queryMin, queryMax+1]
        // First value is in range → immediate match.
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(512);
        AssertTrue(iter.Matches());
    }

    public virtual void TestMatchOnSecondValue()
    {
        // Doc 514: (514/2)%3 = 2 → values [queryMin-1, mid]
        // First value below range (skipped), second value in range → match.
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(514);
        AssertTrue(iter.Matches());
    }

    public virtual void TestNoMatchWhenValuesBracketRange()
    {
        // Doc 516: (516/2)%3 = 0 → values [queryMin-1, queryMax+1]
        // Values span below and above the range, but none falls within it.
        // The sorted-value optimization correctly rejects: first value < min
        // is skipped, second value >= min but > max → no match.
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(516);
        AssertFalse(iter.Matches());
    }

    public virtual void TestApproximationSkipsAboveRangeBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(512, approx.Advance(128));
    }

    public virtual void TestApproximationSkipsBelowRangeBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(512, approx.Advance(300));
    }

    public virtual void TestApproximationSkipsFromEndOfMatchingBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(100, approx.Advance(100));
        AssertEquals(512, approx.Advance(128));
    }

    public virtual void TestApproximationIteratesWithinMatchingBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(10, approx.Advance(10));
        AssertEquals(11, approx.NextDoc());
        AssertEquals(12, approx.NextDoc());
        AssertEquals(50, approx.Advance(50));
    }

    public virtual void TestApproximationSkipsSparseNonMatchingBlocks()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(1536, approx.Advance(1200));
    }

    public virtual void TestApproximationExhausted()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, approx.Advance(2048));
    }

    public virtual void TestYesMatchInDenseBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertTrue(iter.Matches());
    }

    public virtual void TestYesMatchDoesNotAdvanceDocValues()
    {
        SortedNumericDocValues values = SortedNumericDocValues(QUERY_MIN, QUERY_MAX);
        DocValuesSkipper skipper = DocValuesSkipper(QUERY_MIN, QUERY_MAX, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(values, skipper, QUERY_MIN, QUERY_MAX);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(100);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertTrue(values.DocID() < approx.DocID());
    }

    public virtual void TestMaybeMatchClassification()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(512);
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, approx.GetMatch());
    }

    public virtual void TestMaybeMatchChecksMultipleValues()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // d=512: case 1 → [queryMin, queryMax+1] → match on first value
        approx.Advance(512);
        AssertTrue(iter.Matches());
        // d=514: case 2 → [queryMin-1, mid] → match on second value
        approx.Advance(514);
        AssertTrue(iter.Matches());
        // d=515: case 2 → same pair → match on second value
        approx.Advance(515);
        AssertTrue(iter.Matches());
        // d=516: case 0 → [queryMin-1, queryMax+1] → no match (brackets range)
        approx.Advance(516);
        AssertFalse(iter.Matches());
    }

    public virtual void TestYesIfPresentInSparseBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(1088);
        AssertEquals(SkipBlockRangeIterator.Match.YES_IF_PRESENT, approx.GetMatch());
        // Even doc has a value → match
        AssertTrue(iter.Matches());
        approx.Advance(1089);
        AssertEquals(SkipBlockRangeIterator.Match.YES_IF_PRESENT, approx.GetMatch());
        // Odd doc has no value → no match
        AssertFalse(iter.Matches());
    }

    public virtual void TestDocIdRunEndYesBlockMultipleLevels()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertEquals(128, iter.DocIDRunEnd());
    }

    public virtual void TestDocIdRunEndExtendsFromMiddleOfBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(64);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertEquals(128, iter.DocIDRunEnd());
        approx.Advance(100);
        AssertEquals(128, iter.DocIDRunEnd());
    }

    public virtual void TestDocIdRunEndConsistentAcrossYesBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        for (int doc = 0; doc < 128; doc++)
        {
            approx.Advance(doc);
            AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
            AssertEquals("docIdRunEnd at doc " + doc + " should extend to level 1 boundary", 128, iter.DocIDRunEnd());
        }
    }

    public virtual void TestDocIdRunEndMaybeBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());

        // MAYBE block, match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(512);
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertEquals(512, iter.DocIDRunEnd());

        // MAYBE block, no match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(516);
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, approx.GetMatch());
        AssertFalse(iter.Matches());
        AssertEquals(516, iter.DocIDRunEnd());
    }

    public virtual void TestDocIdRunEndYesIfPresentBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // YES block in second repetition (dense up to DENSE_END=1088)
        approx.Advance(1024);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertEquals(1088, iter.DocIDRunEnd());
        // YES_IF_PRESENT block, match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(1088);
        AssertEquals(SkipBlockRangeIterator.Match.YES_IF_PRESENT, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertEquals(1088, iter.DocIDRunEnd());

        // YES_IF_PRESENT block, no match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(1089);
        AssertEquals(SkipBlockRangeIterator.Match.YES_IF_PRESENT, approx.GetMatch());
        AssertFalse(iter.Matches());
        AssertEquals(1089, iter.DocIDRunEnd());
    }

    public virtual void TestIntoBitSetAfterMatchesOnSparseRegion()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // Doc 1537 is in the sparse region, in a block with mixed values -> MAYBE
        approx.Advance(1537);
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, approx.GetMatch());
        AssertFalse(iter.Matches());
        FixedBitSet bitSet = new FixedBitSet(MAX_DOC);
        iter.IntoBitSet(MAX_DOC, bitSet, 0);
        FixedBitSet expected = new FixedBitSet(MAX_DOC);
        for (int doc = 1537; doc < MAX_DOC; doc++)
        {
            if (DocHasValue(doc) && ValueInRange(doc))
            {
                expected.Set(doc);
            }
        }

        AssertEquals(expected, bitSet);
    }
}