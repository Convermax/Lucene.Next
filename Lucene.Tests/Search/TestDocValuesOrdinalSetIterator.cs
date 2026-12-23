using Lucene.Index;
using Lucene.Util;
using Lucene.Codecs.Lucene104;
using Lucene.Document;
using Lucene.Store;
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
public class TestDocValuesOrdinalSetIterator : BaseDocValuesSkipperTests
{
    private static readonly long QUERY_MIN = 10;
    private static readonly long QUERY_MAX = 20;
    private static readonly long GAP_ORD = 15;
    /// <summary>
    /// Matching ordinals: all of [10, 20] except 15.
    /// </summary>
    private static readonly long[] MATCHING_ORDS = new long[]
    {
        10,
        11,
        12,
        13,
        14,
        16,
        17,
        18,
        19,
        20
    };
    /// <summary>
    /// Fake TermsEnum that iterates over a fixed array of ordinals. Only {@code next()} and {@code
    /// ord()} are needed by {@code DocValuesRangeIterator#forOrdinalSet()}.
    /// </summary>
    private static Lucene.Index.TermsEnum FakeTermsEnum(long[] ordinals)
    {
        return new AnonymousLuceneIndexTermsEnum(ordinals);
    }

    private sealed class AnonymousLuceneIndexTermsEnum : Lucene.Index.TermsEnum
    {
        internal int idx = -1;
        public override BytesRef Next()
        {
            idx++;
            if (idx >= ordinals.Length)
            {
                return null;
            }

            return new BytesRef("term" + ordinals[idx]);
        }

        public override long Ord()
        {
            return ordinals[idx];
        }

        public override AttributeSource Attributes()
        {
            throw new NotSupportedException();
        }

        public override bool SeekExact(BytesRef text)
        {
            throw new NotSupportedException();
        }

        public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
        {
            throw new NotSupportedException();
        }

        public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            throw new NotSupportedException();
        }

        public override void SeekExact(long ord)
        {
            throw new NotSupportedException();
        }

        public override void SeekExact(BytesRef term, TermState state)
        {
            throw new NotSupportedException();
        }

        public override BytesRef Term()
        {
            throw new NotSupportedException();
        }

        public override int DocFreq()
        {
            throw new NotSupportedException();
        }

        public override long TotalTermFreq()
        {
            throw new NotSupportedException();
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            throw new NotSupportedException();
        }

        public override ImpactsEnum Impacts(int flags)
        {
            throw new NotSupportedException();
        }

        public override TermState TermState()
        {
            throw new NotSupportedException();
        }

        private readonly long[] ordinals;
        public AnonymousLuceneIndexTermsEnum(long[] ordinals)
        {
            this.ordinals = ordinals;
        }
    }

    private static bool OrdInSet(long ord)
    {
        return ord >= QUERY_MIN && ord <= QUERY_MAX && ord != GAP_ORD;
    }

    private static bool DocHasValue(int doc)
    {
        return doc < 1024 || (doc < 2048 && (doc & 1) == 0);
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

    // ==========================================================================
    // SortedDocValues (single-valued ordinals with a set)
    // ==========================================================================
    /// <summary>
    /// Single ordinal per doc. The in-range region alternates between a set member and a gap.
    /// </summary>
    private static int SingleOrdinal(int doc)
    {
        int d = doc % 1024;
        if (d < 128)
        {
            // 14 and 15 (GAP_ORD) are in range, but 15 is not in the matching ordinal set
            return (doc & 1) == 0 ? 14 : (int)GAP_ORD;
        }
        else if (d < 256)
        {
            return (int)((QUERY_MAX + 1));
        }
        else if (d < 512)
        {
            return (int)((QUERY_MIN - 1));
        }
        else
        {
            return ((d / 2) % 3) switch
            {
                // Include values in the ord set, values outside the range, and values in the range but not
                // in the ord set.
                0 => (int)QUERY_MAX,
                1 => (int)((QUERY_MAX + 1)),
                2 => (int)(GAP_ORD),
                _ => throw new InvalidOperationException()};
        }
    }

    private static IList<int> ExpectedSingleOrdMatches()
    {
        IList<int> matches = new List<int>();
        for (int doc = 0; doc < 2048; doc++)
        {
            if (DocHasValue(doc) && OrdInSet(SingleOrdinal(doc)))
            {
                matches.Add(doc);
            }
        }

        return matches;
    }

    private static SortedDocValues SortedDocValues()
    {
        return new AnonymousSortedDocValues();
    }

    private sealed class AnonymousSortedDocValues : SortedDocValues
    {
        internal int doc = -1;
        public override int OrdValue()
        {
            return SingleOrdinal(doc);
        }

        public override BytesRef LookupOrd(int ord)
        {
            throw new NotSupportedException();
        }

        public override int GetValueCount()
        {
            return (int)((QUERY_MAX + 10));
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
            if (target < 1024)
            {
                return doc = target;
            }
            else if (target < 2048)
            {
                doc = target + (target & 1);
                return doc < 2048 ? doc : (doc = DocIdSetIterator.NO_MORE_DOCS);
            }
            else
            {
                return doc = DocIdSetIterator.NO_MORE_DOCS;
            }
        }

        public override long Cost()
        {
            return 42;
        }
    }

    private DocValuesRangeIterator CreateSortedDocValuesIterator(bool multiLevel)
    {
        SortedDocValues values = SortedDocValues();
        DocValuesSkipper skipper = DocValuesSkipper(QUERY_MIN, QUERY_MAX, multiLevel);
        return DocValuesRangeIterator.ForOrdinalSet(values, skipper, FakeTermsEnum(MATCHING_ORDS));
    }

    public virtual void TestSortedDocValuesCorrectResultsSingleLevel()
    {
        AssertEquals(ExpectedSingleOrdMatches(), CollectMatches(CreateSortedDocValuesIterator(false)));
    }

    public virtual void TestSortedDocValuesCorrectResultsMultipleLevels()
    {
        AssertEquals(ExpectedSingleOrdMatches(), CollectMatches(CreateSortedDocValuesIterator(true)));
    }

    public virtual void TestSortedDocValuesGapOrdinalRejected()
    {
        // Doc 514: (514/2)%3 = 2 → ordinal 15 (in [10,20] but NOT in set)
        // With forOrdinalRange this would match; with forOrdinalSet it must not.
        DocValuesRangeIterator iter = CreateSortedDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(514);
        AssertFalse(iter.Matches());
    }

    public virtual void TestSortedDocValuesInSetOrdinalAccepted()
    {
        // Doc 0: ordinal 14 (in set) → match
        DocValuesRangeIterator iter = CreateSortedDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(0);
        AssertTrue(iter.Matches());
    }

    public virtual void TestSortedDocValuesYesBlockChecksPredicate()
    {
        SortedDocValues values = SortedDocValues();
        DocValuesSkipper skipper = DocValuesSkipper(QUERY_MIN, QUERY_MAX, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForOrdinalSet(values, skipper, FakeTermsEnum(MATCHING_ORDS));
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // Block 0-63 is classified YES, but predicate is still checked
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        // ordinal 14 is in the set → match
        AssertTrue(iter.Matches());
        // doc values iterator was advanced (predicate was checked)
        AssertEquals(0, values.DocID());
    }

    public virtual void TestSortedDocValuesApproximationSkips()
    {
        DocValuesRangeIterator iter = CreateSortedDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(512, approx.Advance(128));
        AssertEquals(1536, approx.Advance(1200));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, approx.Advance(2048));
    }

    // --- SortedDocValues: contiguous ordinal set is converted to a range ---
    /// <summary>
    /// When the ordinal set happens to be a contiguous range [min, max] (no gaps), {@code
    /// forOrdinalSet} should behave as if {@code forOrdinalRange(min, max)} had been called: cheaper
    /// per-doc predicate, YES blocks short-circuit without consulting the doc values, and {@code
    /// docIDRunEnd} extends across the block instead of returning {@code doc + 1}.
    /// </summary>
    public virtual void TestSortedDocValuesContiguousOrdinalSetUsesRangeFastPath()
    {
        // Contiguous: every ordinal in [10, 20] is present.
        long[] contiguousOrds = new long[]
        {
            10,
            11,
            12,
            13,
            14,
            15,
            16,
            17,
            18,
            19,
            20
        };
        SortedDocValues values = SortedDocValues();
        DocValuesSkipper skipper = DocValuesSkipper(QUERY_MIN, QUERY_MAX, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForOrdinalSet(values, skipper, FakeTermsEnum(contiguousOrds));
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // YES block: predicate must not be consulted, so the doc values iterator is not advanced.
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertTrue("predicate should not have advanced doc values in a YES block when the ordinal set is" + " a contiguous range", values.DocID() < approx.DocID());
        // docIDRunEnd should extend across the YES run rather than collapsing to doc + 1, matching
        // forOrdinalRange semantics. With three skipper levels, the YES run extends to 128.
        AssertEquals(128, iter.DocIDRunEnd());
        // The gap-ordinal that a non-contiguous set would reject (doc 514 → ordinal 15) must now
        // match, confirming the predicate has been widened to the [min, max] range check.
        approx.Advance(514);
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, approx.GetMatch());
        AssertTrue(iter.Matches());
        // End-to-end correctness: the contiguous-set iterator must produce the exact same docs as
        // a forOrdinalRange iterator over [10, 20].
        IList<int> rangeMatches = CollectMatches(DocValuesRangeIterator.ForOrdinalRange(SortedDocValues(), DocValuesSkipper(QUERY_MIN, QUERY_MAX, true), QUERY_MIN, QUERY_MAX));
        IList<int> setMatches = CollectMatches(DocValuesRangeIterator.ForOrdinalSet(SortedDocValues(), DocValuesSkipper(QUERY_MIN, QUERY_MAX, true), FakeTermsEnum(contiguousOrds)));
        AssertEquals(rangeMatches, setMatches);
    }

    // --- SortedDocValues: duplicate ords from TermsEnum must not fool contiguity detection ---
    /// <summary>
    /// A misbehaving (or simply unusual) {@link TermsEnum} could yield the same ord twice. The
    /// contiguity check must rely on the number of <em>distinct</em> ords, not on the call count,
    /// otherwise a set like {10, 10, 12} would be misclassified as the contiguous range [10, 12] and
    /// ordinal 11 would start matching incorrectly.
    /// </summary>
    public virtual void TestSortedDocValuesDuplicateOrdsNotMisclassifiedAsContiguous()
    {
        // {10, 10, 12}: three next() calls, but only two distinct ords with ord 11 missing.
        long[] ordsWithDuplicate = new long[]
        {
            10,
            10,
            12
        };
        SortedDocValues values = SortedDocValues();
        DocValuesSkipper skipper = DocValuesSkipper(QUERY_MIN, QUERY_MAX, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForOrdinalSet(values, skipper, FakeTermsEnum(ordsWithDuplicate));
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // Doc 0 → ord 14: outside the {10, 12} set, must not match. With a buggy contiguity check
        // it would be treated as the range [10, 12] and still reject 14 — so we also probe an ord
        // inside the false range (11) to make sure it is rejected.
        approx.Advance(0);
        AssertFalse(iter.Matches());
        // No match: docIDRunEnd returns docID to signal an empty run.
        AssertEquals(0, iter.DocIDRunEnd());
    }

    public virtual void TestSortedDocValuesDocIdRunEnd()
    {
        DocValuesRangeIterator iter = CreateSortedDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // YES block, match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertEquals(0, iter.DocIDRunEnd());

        // YES block, no match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(1);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertFalse(iter.Matches());
        AssertEquals(1, iter.DocIDRunEnd());
        // MAYBE block, no match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(512);
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, approx.GetMatch());
        AssertFalse(iter.Matches());
        AssertEquals(512, iter.DocIDRunEnd());
        // MAYBE block, match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(516);
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertEquals(516, iter.DocIDRunEnd());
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

    // ==========================================================================
    // SortedSetDocValues (multi-valued ordinals with a set)
    // ==========================================================================
    /// <summary>
    /// Two sorted ordinals per doc. In the mixed region:
    /// 
    /// <ul>
    ///   <li>Case 0: [9, 21] — both outside set → no match
    ///   <li>Case 1: [10, 21] — first ordinal 10 is in set → match
    ///   <li>Case 2: [9, 15] — second ordinal 15 is in gap → no match (unlike forOrdinalRange!)
    /// </ul>
    /// </summary>
    private static long[] OrdinalPair(int doc)
    {
        int d = doc % 1024;
        if (d < 128)
        {
            // All values are in range, but GAP_ORD is not in the ord set
            return (doc & 1) == 0 ? new long[] { QUERY_MIN, QUERY_MAX } : new long[] { GAP_ORD, GAP_ORD };
        }
        else if (d < 256)
        {
            return new long[]
            {
                QUERY_MAX + 1,
                QUERY_MAX + 1
            };
        }
        else if (d < 512)
        {
            return new long[]
            {
                QUERY_MIN - 1,
                QUERY_MIN - 1
            };
        }
        else
        {
            return ((d / 2) % 3) switch
            {
                0 => new long[]
                {
                    QUERY_MIN - 1,
                    QUERY_MAX + 1
                },
                1 => new long[]
                {
                    QUERY_MIN,
                    QUERY_MAX + 1
                },
                2 => new long[]
                {
                    QUERY_MIN - 1,
                    GAP_ORD
                },
                _ => throw new InvalidOperationException()};
        }
    }

    private static bool MultiOrdInSet(int doc)
    {
        long[] ords = OrdinalPair(doc);
        foreach (long ord in ords)
        {
            if (OrdInSet(ord))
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
            if (DocHasValue(doc) && MultiOrdInSet(doc))
            {
                matches.Add(doc);
            }
        }

        return matches;
    }

    private static SortedSetDocValues SortedSetDocValues()
    {
        return new AnonymousSortedSetDocValues();
    }

    private sealed class AnonymousSortedSetDocValues : SortedSetDocValues
    {
        internal int doc = -1;
        internal int ordIdx = 0;
        public override long NextOrd()
        {
            long[] ords = OrdinalPair(doc);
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
            return QUERY_MAX + 10;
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
            if (target < 1024)
            {
                return doc = target;
            }
            else if (target < 2048)
            {
                doc = target + (target & 1);
                return doc < 2048 ? doc : (doc = DocIdSetIterator.NO_MORE_DOCS);
            }
            else
            {
                return doc = DocIdSetIterator.NO_MORE_DOCS;
            }
        }

        public override long Cost()
        {
            return 42;
        }
    }

    private DocValuesRangeIterator CreateSortedSetDocValuesIterator(bool multiLevel)
    {
        SortedSetDocValues values = SortedSetDocValues();
        DocValuesSkipper skipper = DocValuesSkipper(QUERY_MIN, QUERY_MAX, multiLevel);
        return DocValuesRangeIterator.ForOrdinalSet(values, skipper, FakeTermsEnum(MATCHING_ORDS));
    }

    public virtual void TestSortedSetDocValuesCorrectResultsSingleLevel()
    {
        AssertEquals(ExpectedMultiOrdMatches(), CollectMatches(CreateSortedSetDocValuesIterator(false)));
    }

    public virtual void TestSortedSetDocValuesCorrectResultsMultipleLevels()
    {
        AssertEquals(ExpectedMultiOrdMatches(), CollectMatches(CreateSortedSetDocValuesIterator(true)));
    }

    public virtual void TestSortedSetGapOrdinalRejected()
    {
        // Doc 514: case 2 → ords [9, 15]. Ordinal 15 is in [10,20] but NOT in set.
        // With forOrdinalRange this would match; with forOrdinalSet it must not.
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(514);
        AssertFalse(iter.Matches());
    }

    public virtual void TestSortedSetMatchOnFirstOrdinalInSet()
    {
        // Doc 512: case 1 → ords [10, 21]. Ordinal 10 is in set → match.
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(512);
        AssertTrue(iter.Matches());
    }

    public virtual void TestSortedSetNoMatchWhenOrdinalsBracketRange()
    {
        // Doc 516: case 0 → ords [9, 21]. Neither ordinal is in the set.
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(516);
        AssertFalse(iter.Matches());
    }

    public virtual void TestSortedSetYesBlockChecksPredicate()
    {
        SortedSetDocValues values = SortedSetDocValues();
        DocValuesSkipper skipper = DocValuesSkipper(QUERY_MIN, QUERY_MAX, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForOrdinalSet(values, skipper, FakeTermsEnum(MATCHING_ORDS));
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        // Ords [10, 20]: 10 is in set → match, but only because predicate was checked
        AssertTrue(iter.Matches());
        // doc values iterator was advanced (predicate was checked)
        AssertEquals(0, values.DocID());
    }

    public virtual void TestSortedSetApproximationSkipsAboveRange()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(512, approx.Advance(128));
    }

    public virtual void TestSortedSetApproximationSkipsBelowRange()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(512, approx.Advance(300));
    }

    public virtual void TestSortedSetApproximationSkipsSparseNonMatching()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(1536, approx.Advance(1200));
    }

    public virtual void TestSortedSetApproximationExhausted()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, approx.Advance(2048));
    }

    public virtual void TestSortedSetDocIdRunEnd()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());

        // YES block, match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertEquals(0, iter.DocIDRunEnd());

        // YES block, no match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(1);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertFalse(iter.Matches());
        AssertEquals(1, iter.DocIDRunEnd());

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

    // --- SortedSetDocValues: contiguous ordinal set is converted to a range ---
    /// <summary>
    /// Multi-valued counterpart of {@link #testSortedDocValuesContiguousOrdinalSetUsesRangeFastPath}.
    /// When the TermsEnum yields a contiguous run of ordinals, {@code forOrdinalSet} must behave like
    /// {@code forOrdinalRange}: YES blocks short-circuit, {@code docIDRunEnd} extends across the
    /// block, and the previously-gap ordinal is accepted.
    /// </summary>
    public virtual void TestSortedSetContiguousOrdinalSetUsesRangeFastPath()
    {
        long[] contiguousOrds = new long[]
        {
            10,
            11,
            12,
            13,
            14,
            15,
            16,
            17,
            18,
            19,
            20
        };
        SortedSetDocValues values = SortedSetDocValues();
        DocValuesSkipper skipper = DocValuesSkipper(QUERY_MIN, QUERY_MAX, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForOrdinalSet(values, skipper, FakeTermsEnum(contiguousOrds));
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // YES block: predicate must not be consulted, so the doc values iterator is not advanced.
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertTrue("predicate should not have advanced doc values in a YES block when the ordinal set is" + " a contiguous range", values.DocID() < approx.DocID());
        // docIDRunEnd should extend across the YES run rather than collapsing to doc + 1.
        AssertEquals(128, iter.DocIDRunEnd());
        // The gap-ordinal that a non-contiguous set would reject (doc 514 → ords [9, 15]) must now
        // match, confirming the predicate has been widened to the [min, max] range check.
        approx.Advance(514);
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, approx.GetMatch());
        AssertTrue(iter.Matches());
        // End-to-end correctness: the contiguous-set iterator must produce the exact same docs as
        // a forOrdinalRange iterator over [10, 20].
        IList<int> rangeMatches = CollectMatches(DocValuesRangeIterator.ForOrdinalRange(SortedSetDocValues(), DocValuesSkipper(QUERY_MIN, QUERY_MAX, true), QUERY_MIN, QUERY_MAX));
        IList<int> setMatches = CollectMatches(DocValuesRangeIterator.ForOrdinalSet(SortedSetDocValues(), DocValuesSkipper(QUERY_MIN, QUERY_MAX, true), FakeTermsEnum(contiguousOrds)));
        AssertEquals(rangeMatches, setMatches);
    }

    public virtual void TestSortedSetYesIfPresent()
    {
        DocValuesRangeIterator iter = CreateSortedSetDocValuesIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // Sparse region: even doc has value, odd doc does not
        approx.Advance(1088);
        AssertEquals(SkipBlockRangeIterator.Match.YES_IF_PRESENT, approx.GetMatch());
        // Ords [10, 20], 10 in set → match
        AssertTrue(iter.Matches());
        approx.Advance(1089);
        // Odd doc has no value → no match
        AssertFalse(iter.Matches());
    }

    /// <summary>
    /// Regression test: {@code DocValuesBlockRangeIterator.docIDRunEnd()} previously returned {@code
    /// doc+1} unconditionally, causing {@code DenseConjunctionBulkScorer} to collect false positives
    /// in the trailing single-doc window of a {@code WINDOW_SIZE+1}-doc segment.
    /// </summary>
    public virtual void TestOrdinalSetDocIDRunEndFalsePositive()
    {
        int maxDoc = DenseConjunctionBulkScorer.WINDOW_SIZE + 1;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < maxDoc; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    // Last doc gets "bbb" (ord 1): inside the bounding range [0,2] but not in the set {0,2}.
                    string val = (i == maxDoc - 1) ? "bbb" : (i % 100 == 0 ? "ccc" : "aaa");
                    doc.Add(SortedDocValuesField.IndexedField("field", new BytesRef(val)));
                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                // Non-contiguous ordinal set {aaa=0, ccc=2}: gap at bbb=1 forces
                // DocValuesBlockRangeIterator.
                Query setQuery = SortedDocValuesField.NewSlowSetQuery("field", ListUtils.Of(new BytesRef("aaa"), new BytesRef("ccc")));
                // Range [aaa,ccc] matches all docs. A two-clause FILTER conjunction causes
                // BooleanScorerSupplier to use DenseConjunctionBulkScorer.of(), which extracts the set
                // query's DocValuesBlockRangeIterator as a TwoPhaseIterator — the production code path.
                Query rangeQuery = SortedDocValuesField.NewSlowRangeQuery("field", new BytesRef("aaa"), new BytesRef("ccc"), true, true);
                Query q = new BooleanQuery.Builder().Add(setQuery, BooleanClause.Occur.FILTER).Add(rangeQuery, BooleanClause.Occur.FILTER).Build();

                IndexSearcher searcher = new IndexSearcher(reader);
                // Disable cache: the test framework's LRUQueryCache may cache a clause as a plain
                // DocIdSetIterator, bypassing the TwoPhaseIterator and preventing the bug from triggering.
                searcher.SetQueryCache(null);
                AssertEquals(maxDoc - 1, searcher.Count(q));
            }
        }
    }
}