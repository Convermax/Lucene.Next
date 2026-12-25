using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

public class TestDocValuesOrdinalRangeIterator : BaseDocValuesSkipperTests
{
    private static readonly long QueryMin = 10;
    private static readonly long QueryMax = 20;
    private static bool DocHasValue(int doc)
    {
        return doc < DenseEnd || (doc < 2048 && (doc & 1) == 0);
    }

    private static IList<int> CollectMatches(DocValuesRangeIterator iter)
    {
        IList<int> matches = new List<int>();
        DocIdSetIterator approx = iter.Approximation();
        while (approx.NextDoc() != DocIdSetIterator.NoMoreDocs)
        {
            if (iter.Matches())
            {
                matches.Add(approx.DocID());
            }
        }

        return matches;
    }

    /// <summary>
    /// Drives {@link DocValuesRangeIterator#intoBitSet} over the whole doc space and asserts the bulk
    /// result matches the documents a per-doc {@link TwoPhaseIterator#matches()} linear scan would
    /// produce (the {@code expected} list, computed independently from the mock's ordinals).
    /// </summary>
    private static void AssertIntoBitSetMatchesLinearScan(DocValuesRangeIterator iter, IList<int> expectedMatches)
    {
        DocIdSetIterator approx = iter.Approximation();
        AssertEquals(0, approx.NextDoc());
        FixedBitSet actual = new FixedBitSet(2048);
        iter.IntoBitSet(2048, actual, 0);
        // intoBitSet must leave the approximation on the first doc >= upTo (exhausted here).
        AssertEquals(DocIdSetIterator.NoMoreDocs, approx.DocID());
        FixedBitSet expected = new FixedBitSet(2048);
        foreach (int doc in expectedMatches)
        {
            expected.Set(doc);
        }

        AssertEquals(expected.Cardinality(), actual.Cardinality());
        expected.Xor(actual);
        AssertEquals(0, expected.Cardinality());
    }

    private static int SingleOrdinal(int doc, long queryMin, long queryMax)
    {
        int d = doc % 1024;
        if (d < 128)
        {
            return (int)((queryMin + queryMax) >> 1);
        }
        else if (d < 256)
        {
            return (int)(queryMax + 1);
        }
        else if (d < 512)
        {
            return (int)(queryMin - 1);
        }
        else
        {
            return ((d / 2) % 3) switch
            {
                0 => (int)(queryMin - 1),
                1 => (int)(queryMax + 1),
                2 => (int)((queryMin + queryMax) >> 1),
                _ => throw new InvalidOperationException()
            };
        }
    }

    private static bool SingleOrdInRange(int doc)
    {
        int ord = SingleOrdinal(doc, QueryMin, QueryMax);
        return ord >= QueryMin && ord <= QueryMax;
    }

    private static IList<int> ExpectedSingleOrdMatches()
    {
        IList<int> matches = new List<int>();
        for (int doc = 0; doc < 2048; doc++)
        {
            if (DocHasValue(doc) && SingleOrdInRange(doc))
            {
                matches.Add(doc);
            }
        }

        return matches;
    }

    private static SortedDocValues SortedDocValues(long queryMin, long queryMax)
    {
        return new AnonymousSortedDocValues(queryMin, queryMax);
    }

    private sealed class AnonymousSortedDocValues : SortedDocValues
    {
        internal int doc = -1;
        public override int OrdValue()
        {
            return SingleOrdinal(doc, queryMin, queryMax);
        }

        public override BytesRef LookupOrd(int ord)
        {
            throw new NotSupportedException();
        }

        public override int GetValueCount()
        {
            return (int)(queryMax + 10);
        }

        public override bool AdvanceExact(int target)
        {
            if (DocHasValue(target))
            {
                doc = target;
                return true;
            }

            doc = target;
            return false;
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
            if (target >= 2048)
            {
                return doc = DocIdSetIterator.NoMoreDocs;
            }
            else if (target < DenseEnd)
            {
                return doc = target;
            }
            else
            {
                int d = target + (target & 1);
                return doc = (d >= 2048) ? DocIdSetIterator.NoMoreDocs : d;
            }
        }

        public override long Cost()
        {
            return 42;
        }

        private readonly long queryMin;
        private readonly long queryMax;
        public AnonymousSortedDocValues(long queryMin, long queryMax)
        {
            this.queryMin = queryMin;
            this.queryMax = queryMax;
        }
    }

    private DocValuesRangeIterator CreateSortedDocValuesIterator(bool multiLevel)
    {
        SortedDocValues values = SortedDocValues(QueryMin, QueryMax);
        DocValuesSkipper skipper = DocValuesSkipper(QueryMin, QueryMax, multiLevel);
        return DocValuesRangeIterator.ForOrdinalRange(values, skipper, QueryMin, QueryMax);
    }

    public virtual void TestSortedDocValuesCorrectResultsSingleLevel()
    {
        AssertEquals(ExpectedSingleOrdMatches(), CollectMatches(CreateSortedDocValuesIterator(false)));
    }

    public virtual void TestSortedDocValuesCorrectResultsMultipleLevels()
    {
        AssertEquals(ExpectedSingleOrdMatches(), CollectMatches(CreateSortedDocValuesIterator(true)));
    }

    public virtual void TestSortedDocValuesApproximationSkips()
    {
        DocValuesRangeIterator iter = CreateSortedDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        AssertEquals(512, approx.Advance(128));
        AssertEquals(1536, approx.Advance(1200));
        AssertEquals(DocIdSetIterator.NoMoreDocs, approx.Advance(2048));
    }

    public virtual void TestSortedDocValuesYesMatch()
    {
        DocValuesRangeIterator iter = CreateSortedDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.Yes, approx.GetMatch());
        AssertTrue(iter.Matches());
    }

    public virtual void TestSortedDocValuesMaybeMatch()
    {
        DocValuesRangeIterator iter = CreateSortedDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        approx.Advance(512);
        AssertEquals(SkipBlockRangeIterator.Match.Maybe, approx.GetMatch());
        // d=512: (512/2)%3 = 1 → ord above range
        AssertFalse(iter.Matches());
        // d=514: (514/2)%3 = 2 → ord in range
        approx.Advance(514);
        AssertTrue(iter.Matches());
        // d=516: (516/2)%3 = 0 → ord below range
        approx.Advance(516);
        AssertFalse(iter.Matches());
    }

    public virtual void TestSortedDocValuesYesIfPresent()
    {
        DocValuesRangeIterator iter = CreateSortedDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        approx.Advance(1088);
        AssertEquals(SkipBlockRangeIterator.Match.YesIfPresent, approx.GetMatch());
        AssertTrue(iter.Matches());
        approx.Advance(1089);
        AssertFalse(iter.Matches());
    }

    public virtual void TestSortedDocValuesDocIdRunEnd()
    {
        DocValuesRangeIterator iter = CreateSortedDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        approx.Advance(0);
        AssertEquals(128, iter.DocIDRunEnd());
        approx.Advance(64);
        AssertEquals(128, iter.DocIDRunEnd());

        // MAYBE block, no match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(512);
        AssertFalse(iter.Matches());
        AssertEquals(512, iter.DocIDRunEnd());

        // MAYBE block, match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(514);
        AssertTrue(iter.Matches());
        AssertEquals(514, iter.DocIDRunEnd());

        // YES block in second repetition (dense up to DenseEnd=1088)
        approx.Advance(1024);
        AssertEquals(SkipBlockRangeIterator.Match.Yes, approx.GetMatch());
        AssertEquals(1088, iter.DocIDRunEnd());
        // YesIfPresent block, match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(1088);
        AssertEquals(SkipBlockRangeIterator.Match.YesIfPresent, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertEquals(1088, iter.DocIDRunEnd());

        // YesIfPresent block, no match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(1089);
        AssertEquals(SkipBlockRangeIterator.Match.YesIfPresent, approx.GetMatch());
        AssertFalse(iter.Matches());
        AssertEquals(1089, iter.DocIDRunEnd());
    }

    public virtual void TestSortedDocValuesIntoBitSetMatchesLinearScan()
    {
        AssertIntoBitSetMatchesLinearScan(CreateSortedDocValuesIterator(true), ExpectedSingleOrdMatches());
    }

    // ==========================================================================
    // SortedSetDocValues (multi-valued ordinals)
    // ==========================================================================
    /// <summary>
    /// Returns the two sorted ordinals for a given doc. Same block-level min/max as the single-valued
    /// case, but with multi-value behaviors:
    ///
    /// <ul>
    ///   <li>Case 0 (mixed region): ords bracket the range — no match
    ///   <li>Case 1 (mixed region): first ord in range — immediate match
    ///   <li>Case 2 (mixed region): only second ord in range — match via iteration
    /// </ul>
    /// </summary>
    private static long[] OrdinalPair(int doc, long queryMin, long queryMax)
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
                _ => throw new InvalidOperationException()
            };
        }
    }

    private static bool MultiOrdInRange(int doc)
    {
        long[] ords = OrdinalPair(doc, QueryMin, QueryMax);
        foreach (long ord in ords)
        {
            if (ord >= QueryMin && ord <= QueryMax)
            {
                return true;
            }
        }

        return false;
    }

    private static IList<int> ExpectedMultiOrdMatches()
    {
        IList<int> matches = new List<int>();
        for (int doc = 0; doc < 2048; doc++)
        {
            if (DocHasValue(doc) && MultiOrdInRange(doc))
            {
                matches.Add(doc);
            }
        }

        return matches;
    }

    private static SortedSetDocValues SortedSetDocValues(long queryMin, long queryMax)
    {
        return new AnonymousSortedSetDocValues(queryMin, queryMax);
    }

    private sealed class AnonymousSortedSetDocValues : SortedSetDocValues
    {
        internal int doc = -1;
        internal int ordIdx = 0;
        public override long NextOrd()
        {
            long[] ords = OrdinalPair(doc, queryMin, queryMax);
            return ords[ordIdx++];
        }

        public override int DocValueCount()
        {
            return 2;
        }

        public override BytesRef LookupOrd(long ord)
        {
            throw new NotSupportedException();
        }

        public override long GetValueCount()
        {
            return queryMax + 10;
        }

        public override bool AdvanceExact(int target)
        {
            if (DocHasValue(target))
            {
                doc = target;
                return true;
            }

            doc = target;
            return false;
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
            ordIdx = 0;
            if (target >= 2048)
            {
                return doc = DocIdSetIterator.NoMoreDocs;
            }
            else if (target < DenseEnd)
            {
                return doc = target;
            }
            else
            {
                int d = target + (target & 1);
                return doc = (d >= 2048) ? DocIdSetIterator.NoMoreDocs : d;
            }
        }

        public override long Cost()
        {
            return 42;
        }

        private readonly long queryMin;
        private readonly long queryMax;
        public AnonymousSortedSetDocValues(long queryMin, long queryMax)
        {
            this.queryMin = queryMin;
            this.queryMax = queryMax;
        }
    }

    private DocValuesRangeIterator CreateSortedSetDocValuesIterator(bool multiLevel)
    {
        SortedSetDocValues values = SortedSetDocValues(QueryMin, QueryMax);
        DocValuesSkipper skipper = DocValuesSkipper(QueryMin, QueryMax, multiLevel);
        return DocValuesRangeIterator.ForOrdinalRange(values, skipper, QueryMin, QueryMax);
    }

    public virtual void TestSortedSetDocValuesCorrectResultsSingleLevel()
    {
        AssertEquals(ExpectedMultiOrdMatches(), CollectMatches(CreateSortedSetDocValuesIterator(false)));
    }

    public virtual void TestSortedSetDocValuesCorrectResultsMultipleLevels()
    {
        AssertEquals(ExpectedMultiOrdMatches(), CollectMatches(CreateSortedSetDocValuesIterator(true)));
    }

    public virtual void TestSortedSetMatchOnFirstOrdinal()
    {
        // Doc 512: (512/2)%3 = 1 → ords [queryMin, queryMax+1]
        // First ordinal is in range → immediate match.
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        approx.Advance(512);
        AssertTrue(iter.Matches());
    }

    public virtual void TestSortedSetMatchOnSecondOrdinal()
    {
        // Doc 514: (514/2)%3 = 2 → ords [queryMin-1, mid]
        // First ordinal below range, second ordinal in range → match.
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        approx.Advance(514);
        AssertTrue(iter.Matches());
    }

    public virtual void TestSortedSetNoMatchWhenOrdinalsBracketRange()
    {
        // Doc 516: (516/2)%3 = 0 → ords [queryMin-1, queryMax+1]
        // Ordinals span below and above range, but none falls within it.
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        approx.Advance(516);
        AssertFalse(iter.Matches());
    }

    public virtual void TestSortedSetApproximationSkipsAboveRange()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        AssertEquals(512, approx.Advance(128));
    }

    public virtual void TestSortedSetApproximationSkipsBelowRange()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        AssertEquals(512, approx.Advance(300));
    }

    public virtual void TestSortedSetApproximationSkipsSparseNonMatching()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        AssertEquals(1536, approx.Advance(1200));
    }

    public virtual void TestSortedSetApproximationExhausted()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        AssertEquals(DocIdSetIterator.NoMoreDocs, approx.Advance(2048));
    }

    public virtual void TestSortedSetYesMatch()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.Yes, approx.GetMatch());
        AssertTrue(iter.Matches());
    }

    public virtual void TestSortedSetYesMatchDoesNotAdvanceDocValues()
    {
        SortedSetDocValues values = SortedSetDocValues(QueryMin, QueryMax);
        DocValuesSkipper skipper = DocValuesSkipper(QueryMin, QueryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForOrdinalRange(values, skipper, QueryMin, QueryMax);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        approx.Advance(100);
        AssertEquals(SkipBlockRangeIterator.Match.Yes, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertTrue(values.DocID() < approx.DocID());
    }

    public virtual void TestSortedSetMaybeMatchChecksMultipleOrdinals()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        // d=512: case 1 → [queryMin, queryMax+1] → match on first ordinal
        approx.Advance(512);
        AssertEquals(SkipBlockRangeIterator.Match.Maybe, approx.GetMatch());
        AssertTrue(iter.Matches());
        // d=514: case 2 → [queryMin-1, mid] → match on second ordinal
        approx.Advance(514);
        AssertTrue(iter.Matches());
        // d=516: case 0 → [queryMin-1, queryMax+1] → no match (brackets range)
        approx.Advance(516);
        AssertFalse(iter.Matches());
    }

    public virtual void TestSortedSetYesIfPresent()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        approx.Advance(1088);
        AssertEquals(SkipBlockRangeIterator.Match.YesIfPresent, approx.GetMatch());
        AssertTrue(iter.Matches());
        approx.Advance(1089);
        AssertFalse(iter.Matches());
    }

    public virtual void TestSortedSetDocIdRunEnd()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)iter.Approximation();
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.Yes, approx.GetMatch());
        AssertEquals(128, iter.DocIDRunEnd());
        approx.Advance(64);
        AssertEquals(128, iter.DocIDRunEnd());

        // MAYBE block, match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(512);
        AssertEquals(SkipBlockRangeIterator.Match.Maybe, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertEquals(512, iter.DocIDRunEnd());

        // MAYBE block, no match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(516);
        AssertEquals(SkipBlockRangeIterator.Match.Maybe, approx.GetMatch());
        AssertFalse(iter.Matches());
        AssertEquals(516, iter.DocIDRunEnd());

        // YES block in second repetition (dense up to DenseEnd=1088)
        approx.Advance(1024);
        AssertEquals(SkipBlockRangeIterator.Match.Yes, approx.GetMatch());
        AssertEquals(1088, iter.DocIDRunEnd());
        // YesIfPresent block, match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(1088);
        AssertEquals(SkipBlockRangeIterator.Match.YesIfPresent, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertEquals(1088, iter.DocIDRunEnd());

        // YesIfPresent block, no match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(1089);
        AssertEquals(SkipBlockRangeIterator.Match.YesIfPresent, approx.GetMatch());
        AssertFalse(iter.Matches());
        AssertEquals(1089, iter.DocIDRunEnd());
    }

    public virtual void TestSortedSetDocValuesIntoBitSetMatchesLinearScan()
    {
        AssertIntoBitSetMatchesLinearScan(CreateSortedSetDocValuesIterator(true), ExpectedMultiOrdMatches());
    }
}
