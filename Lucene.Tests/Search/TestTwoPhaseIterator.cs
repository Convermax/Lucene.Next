using Lucene.Tests.Util;
using static Lucene.Tests.Search.RandomApproximationQuery;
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

/// <summary>
/// Tests the default (non-overridden) {@link TwoPhaseIterator#applyMask} implementation, using
/// {@link RandomTwoPhaseView} as a generic two-phase iterator whose approximation is a random
/// superset of the true matches -- exactly the shape {@code applyMask} must handle correctly without
/// any subclass-specific bulk optimization. {@link RandomTwoPhaseView} itself asserts that {@code
/// matches()} is never called on an unpositioned doc and never called twice for the same doc, so
/// these tests also validate that the default implementation drives the two-phase protocol
/// correctly, not just that it produces the right bits.
/// </summary>
public class TestTwoPhaseIterator : LuceneTestCase
{
    private static FixedBitSet RandomBitSet(Random rng, int numDocs, double density)
    {
        FixedBitSet bitSet = new FixedBitSet(numDocs);
        for (int d = 0; d < numDocs; d++)
        {
            if (rng.NextDouble() < density)
            {
                bitSet.Set(d);
            }
        }

        return bitSet;
    }

    /// <summary>
    /// The default applyMask must match a linear scan restricted to the initial candidates, across
    /// random true-match and candidate densities.
    /// </summary>
    public virtual void TestApplyMaskMatchesLinearScanRestrictedToCandidates()
    {
        Random rng = Random();
        for (int iter = 0; iter < 20; iter++)
        {
            int numDocs = TestUtil.NextInt(rng, 100, 5000);
            double matchDensity = rng.NextDouble();
            double candidateDensity = rng.NextDouble();

            FixedBitSet trueMatches = RandomBitSet(rng, numDocs, matchDensity);
            FixedBitSet candidates = RandomBitSet(rng, numDocs, candidateDensity);

            FixedBitSet expected = candidates.Clone();
            expected.And(trueMatches);

            TwoPhaseIterator twoPhase = new RandomTwoPhaseView(rng, new BitSetIterator(trueMatches, trueMatches.ApproximateCardinality()));
            FixedBitSet actual = candidates.Clone();
            twoPhase.ApplyMask(numDocs, actual, 0);

            AssertEquals("applyMask must match linear scan restricted to candidates (numDocs=" + numDocs + ", matchDensity=" + matchDensity + ", candidateDensity=" + candidateDensity + ")", expected, actual);
        }
    }

    /// <summary>
    /// The default applyMask must never set a bit that wasn't already a candidate.
    /// </summary>
    public virtual void TestApplyMaskNeverSetsBitsOutsideInitialCandidates()
    {
        Random rng = Random();
        int numDocs = TestUtil.NextInt(rng, 100, 5000);
        FixedBitSet trueMatches = RandomBitSet(rng, numDocs, rng.NextDouble());
        FixedBitSet candidates = RandomBitSet(rng, numDocs, rng.NextDouble());
        FixedBitSet originalCandidates = candidates.Clone();

        TwoPhaseIterator twoPhase = new RandomTwoPhaseView(rng, new BitSetIterator(trueMatches, trueMatches.ApproximateCardinality()));
        twoPhase.ApplyMask(numDocs, candidates, 0);

        FixedBitSet extra = candidates.Clone();
        extra.AndNot(originalCandidates);
        AssertEquals("applyMask must never set a bit that wasn't already a candidate", 0, extra.Cardinality());
    }

    /// <summary>
    /// applyMask must correctly clear candidates that the approximation doesn't even cover (i.e. a
    /// candidate bit for a doc where approximation().advance() lands past it), without ever calling
    /// matches() for such a doc. RandomTwoPhaseView's approximation is a superset of the true matches
    /// with random extra false-positive positions, so a dense candidate set exercises this alongside
    /// genuine confirmations.
    /// </summary>
    public virtual void TestApplyMaskHandlesCandidatesNotReachedByApproximation()
    {
        Random rng = Random();
        int numDocs = TestUtil.NextInt(rng, 100, 5000);
        // Sparse true matches so most candidates fall in gaps the approximation may skip over.
        FixedBitSet trueMatches = RandomBitSet(rng, numDocs, 0.01);
        FixedBitSet candidates = new FixedBitSet(numDocs);
        candidates.Set(0, numDocs); // every doc is a candidate

        FixedBitSet expected = candidates.Clone();
        expected.And(trueMatches);

        TwoPhaseIterator twoPhase = new RandomTwoPhaseView(rng, new BitSetIterator(trueMatches, trueMatches.ApproximateCardinality()));
        twoPhase.ApplyMask(numDocs, candidates, 0);

        AssertEquals(expected, candidates);
    }

    /// <summary>
    /// applyMask must leave the approximation positioned at or beyond upTo, mirroring intoBitSet.
    /// </summary>
    public virtual void TestApplyMaskAdvancesApproximationToUpTo()
    {
        Random rng = Random();
        int numDocs = TestUtil.NextInt(rng, 100, 5000);
        FixedBitSet trueMatches = RandomBitSet(rng, numDocs, rng.NextDouble());
        FixedBitSet candidates = RandomBitSet(rng, numDocs, rng.NextDouble());

        TwoPhaseIterator twoPhase = new RandomTwoPhaseView(rng, new BitSetIterator(trueMatches, trueMatches.ApproximateCardinality()));
        twoPhase.ApplyMask(numDocs, candidates, 0);

        AssertTrue("approximation must be positioned at or beyond upTo after applyMask, but was " + twoPhase.Approximation().DocID(), twoPhase.Approximation().DocID() >= numDocs);
    }

    /// <summary>
    /// The bitSet passed to applyMask may be larger than the requested window ({@code upTo - offset})
    /// -- DenseConjunctionBulkScorer's windowMatches is a fixed WINDOW_SIZE bitset reused across
    /// windows that are often smaller than that. applyMask must not confirm, clear, or otherwise touch
    /// bits at or beyond upTo, even though they're addressable in bitSet.
    /// </summary>
    public virtual void TestApplyMaskDoesNotTouchBitsAtOrBeyondUpTo()
    {
        Random rng = Random();
        int bitSetLength = TestUtil.NextInt(rng, 200, 5000);
        int upTo = TestUtil.NextInt(rng, 10, bitSetLength - 10); // strictly smaller than bitSetLength

        FixedBitSet trueMatches = RandomBitSet(rng, bitSetLength, rng.NextDouble());
        FixedBitSet candidates = RandomBitSet(rng, bitSetLength, rng.NextDouble());

        // Guarantee at least one candidate at or beyond upTo that is a false positive (a candidate
        // that is NOT a true match): a buggy implementation that processes bits beyond upTo would
        // observably clear it, since matches() correctly returns false for it.
        int falsePositiveDoc = TestUtil.NextInt(rng, upTo, bitSetLength - 1);
        trueMatches.Clear(falsePositiveDoc);
        candidates.Set(falsePositiveDoc);

        FixedBitSet original = candidates.Clone();

        FixedBitSet expectedBelowUpTo = candidates.Clone();
        expectedBelowUpTo.And(trueMatches);

        TwoPhaseIterator twoPhase = new RandomTwoPhaseView(rng, new BitSetIterator(trueMatches, trueMatches.ApproximateCardinality()));
        twoPhase.ApplyMask(upTo, candidates, 0);

        for (int d = 0; d < upTo; d++)
        {
            AssertEquals("bit " + d + " is below upTo and must match linear scan", expectedBelowUpTo.Get(d), candidates.Get(d));
        }

        for (int d = upTo; d < bitSetLength; d++)
        {
            AssertEquals("bit " + d + " is at or beyond upTo and must not be touched by applyMask", original.Get(d), candidates.Get(d));
        }
    }

    /// <summary>
    /// applyMask must be correct when the mask represents a window offset from doc 0, mirroring how
    /// DenseConjunctionBulkScorer calls it once per window.
    /// </summary>
    public virtual void TestApplyMaskWithNonZeroOffset()
    {
        Random rng = Random();
        int numDocs = TestUtil.NextInt(rng, 1000, 5000);
        int windowBase = TestUtil.NextInt(rng, 1, numDocs - 500);
        int windowSize = TestUtil.NextInt(rng, 1, Math.Min(500, numDocs - windowBase));
        int windowMax = windowBase + windowSize;

        FixedBitSet trueMatches = RandomBitSet(rng, numDocs, rng.NextDouble());
        FixedBitSet windowCandidates = RandomBitSet(rng, windowSize, rng.NextDouble());

        FixedBitSet expected = new FixedBitSet(windowSize);
        for (int i = 0; i < windowSize; i++)
        {
            if (windowCandidates.Get(i) && trueMatches.Get(windowBase + i))
            {
                expected.Set(i);
            }
        }

        TwoPhaseIterator twoPhase = new RandomTwoPhaseView(rng, new BitSetIterator(trueMatches, trueMatches.ApproximateCardinality()));
        twoPhase.Approximation().Advance(windowBase);

        FixedBitSet actual = windowCandidates.Clone();
        twoPhase.ApplyMask(windowMax, actual, windowBase);

        AssertEquals(expected, actual);
    }
}
