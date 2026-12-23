using Lucene.Index;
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
public class TestDocValuesRangeIterator : BaseDocValuesSkipperTests
{
    private static readonly long QUERY_MIN = 10;
    private static readonly long QUERY_MAX = 20;
    private static bool ValueInRange(int doc)
    {
        int d = doc % 1024;
        long value;
        if (d < 128)
        {
            value = (QUERY_MIN + QUERY_MAX) >> 1;
        }
        else if (d < 256)
        {
            value = QUERY_MAX + 1;
        }
        else if (d < 512)
        {
            value = QUERY_MIN - 1;
        }
        else
        {
            value = ((d / 2) % 3) switch
            {
                0 => QUERY_MIN - 1,
                1 => QUERY_MAX + 1,
                2 => (QUERY_MIN + QUERY_MAX) >> 1,
                _ => throw new InvalidOperationException()};
        }

        return value >= QUERY_MIN && value <= QUERY_MAX;
    }

    private static bool DocHasValue(int doc)
    {
        return doc < DENSE_END || (doc < 2048 && (doc & 1) == 0);
    }

    /// <summary>
    /// Compute expected matching docs. With the corrected aggregating skipper, YES and YES_IF_PRESENT
    /// blocks only contain docs whose values are genuinely within the query range, so the expected
    /// matches are simply all docs that have a value in range.
    /// </summary>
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
        NumericDocValues values = DocValues(QUERY_MIN, QUERY_MAX);
        DocValuesSkipper skipper = DocValuesSkipper(QUERY_MIN, QUERY_MAX, multiLevel);
        return DocValuesRangeIterator.ForRange(values, skipper, QUERY_MIN, QUERY_MAX);
    }

    public virtual void TestCorrectResultsSingleLevel()
    {
        AssertEquals(ExpectedMatches(), CollectMatches(CreateIterator(false)));
    }

    public virtual void TestCorrectResultsMultipleLevels()
    {
        AssertEquals(ExpectedMatches(), CollectMatches(CreateIterator(true)));
    }

    public virtual void TestApproximationSkipsAboveRangeBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // Docs 128-511 are in blocks above or below the query range.
        // The first MAYBE block starts at 512 (where mixed values begin).
        AssertEquals(512, approx.Advance(128));
    }

    public virtual void TestApproximationSkipsBelowRangeBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // Docs 256-511 are below range; skip to the first MAYBE block at 512.
        AssertEquals(512, approx.Advance(300));
    }

    public virtual void TestApproximationSkipsFromEndOfMatchingBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        AssertEquals(100, approx.Advance(100));
        // Advancing past the last YES block boundary at 127 should skip to 512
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
        // In the sparse region (1024-2047), docs 1152-1535 are in non-matching
        // blocks (above-range then below-range), so they should be skipped.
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
        NumericDocValues values = DocValues(QUERY_MIN, QUERY_MAX);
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
        // Docs 512+ are in blocks with mixed values -> MAYBE
        approx.Advance(512);
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, approx.GetMatch());
    }

    public virtual void TestMaybeMatchChecksValues()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        approx.Advance(512);
        // d=512: (512/2)%3 = 1 -> value above range
        AssertFalse(iter.Matches());
        // d=514: (514/2)%3 = 2 -> value in range
        approx.Advance(514);
        AssertTrue(iter.Matches());
        // d=515: (515/2)%3 = 2 -> value in range
        approx.Advance(515);
        AssertTrue(iter.Matches());
        // d=516: (516/2)%3 = 0 -> value below range
        approx.Advance(516);
        AssertFalse(iter.Matches());
    }

    public virtual void TestYesIfPresentInSparseBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // Sparse block with values in range: all values match but not all docs
        // have a value, so the block is classified YES_IF_PRESENT.
        approx.Advance(1088);
        AssertEquals(SkipBlockRangeIterator.Match.YES_IF_PRESENT, approx.GetMatch());
        // Even doc has a value -> match
        AssertTrue(iter.Matches());
        approx.Advance(1089);
        AssertEquals(SkipBlockRangeIterator.Match.YES_IF_PRESENT, approx.GetMatch());
        // Odd doc has no value -> no match
        AssertFalse(iter.Matches());
    }

    public virtual void TestDocIdRunEndYesBlockMultipleLevels()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // 3 levels: level 0 blocks are 64 docs wide.
        // At doc 0: level 0 block is 0-63 (YES). Level 1 block 0-127 also has
        // all values in range, so docIdRunEnd extends to 128. But level 2 block
        // 0-255 includes docs 128-255 with values above range, so the
        // containment check fails and the run stops at the level 1 boundary.
        approx.Advance(0);
        AssertEquals(SkipBlockRangeIterator.Match.YES, approx.GetMatch());
        AssertEquals(128, iter.DocIDRunEnd());
    }

    public virtual void TestDocIdRunEndExtendsFromMiddleOfBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
        // At doc 64: level 0 block is 64-127, level 1 is 0-127 (all in range).
        // Level 2 is 0-255 which includes above-range values -> stop at level 1.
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
        // With 3 levels, docs 0-127 are in YES blocks (two level-0 blocks:
        // 0-63 and 64-127). Both extend to the level 1 boundary at 128, but
        // not further (level 2 includes above-range docs 128-255).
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
        // MAYBE block, no match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(512);
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, approx.GetMatch());
        AssertFalse(iter.Matches());
        AssertEquals(512, iter.DocIDRunEnd());

        // MAYBE block, match: docIDRunEnd returns docID to signal an empty run.
        approx.Advance(514);
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, approx.GetMatch());
        AssertTrue(iter.Matches());
        AssertEquals(514, iter.DocIDRunEnd());
    }

    public virtual void TestDocIdRunEndYesIfPresentBlock()
    {
        DocValuesRangeIterator iter = CreateIterator(true);
        SkipBlockRangeIterator approx = (SkipBlockRangeIterator)(iter.Approximation());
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
        FixedBitSet bitSet = new FixedBitSet(2048);
        iter.IntoBitSet(2048, bitSet, 0);
        FixedBitSet expected = new FixedBitSet(2048);
        for (int doc = 1537; doc < 2048; doc++)
        {
            if (DocHasValue(doc) && ValueInRange(doc))
            {
                expected.Set(doc);
            }
        }

        AssertEquals(expected, bitSet);
    }
}