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
internal sealed class ConstantScoreBulkScorer : BulkScorer
{
    /// <summary>
    /// Plain iterators that are expected to match less than one doc out of this number are better
    /// collected one doc at a time: loading, collecting and clearing a window costs the same however
    /// few matches it has. This is 32 matches per window of {@link
    /// DenseConjunctionBulkScorer#WINDOW_SIZE} docs.
    /// </summary>
    internal static readonly int SPARSE_THRESHOLD_INVERSE = 128;

    private readonly Scorer scorer;
    private readonly DocIdSetIterator iterator;
    // When non-null, matches of the approximation must be confirmed via twoPhase#matches() /
    // twoPhase#intoBitSet rather than taken as-is.
    private readonly TwoPhaseIterator twoPhase;
    private readonly FixedBitSet windowMatches = new FixedBitSet(DenseConjunctionBulkScorer.WINDOW_SIZE);
    internal ConstantScoreBulkScorer(float score, ScoreMode scoreMode, DocIdSetIterator iterator) : this(score, scoreMode, iterator, null)
    {
    }

    /// <summary>
    /// Variant that confirms the matches of a {@link TwoPhaseIterator}. It is worthwhile when the
    /// two-phase iterator overrides {@link TwoPhaseIterator#intoBitSet} with a bulk implementation, so
    /// a single clause can be collected window-by-window instead of confirmed one doc at a time.
    /// </summary>
    internal ConstantScoreBulkScorer(float score, ScoreMode scoreMode, TwoPhaseIterator twoPhase) : this(score, scoreMode, twoPhase.approximation, twoPhase)
    {
    }

    private ConstantScoreBulkScorer(float score, ScoreMode scoreMode, DocIdSetIterator iterator, TwoPhaseIterator twoPhase)
    {
        if (scoreMode.NeedsScores())
        {
            throw new ArgumentException("ScoreMode must not need scores: " + scoreMode);
        }

        if (twoPhase == null && TwoPhaseIterator.Unwrap(iterator) != null)
        {
            throw new ArgumentException("Iterator must not wrap a TwoPhaseIterator");
        }

        this.scorer = twoPhase == null ? new ConstantScoreScorer(score, scoreMode, iterator) : new ConstantScoreScorer(score, scoreMode, twoPhase);
        this.iterator = iterator;
        this.twoPhase = twoPhase;
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        collector.SetScorer(scorer);
        DocIdSetIterator competitiveIterator = collector.CompetitiveIterator();
        if (competitiveIterator != null)
        {
            ScoreIterator(collector, acceptDocs, iterator, twoPhase, competitiveIterator, min, max);
        }
        else
        {
            ScoreIteratorIntoBitSet(collector, acceptDocs, iterator, min, max);
        }

        return iterator.DocID();
    }

    public override long Cost()
    {
        return iterator.Cost();
    }

    private static void ScoreIterator(LeafCollector collector, Bits acceptDocs, DocIdSetIterator iterator, TwoPhaseIterator twoPhase, DocIdSetIterator competitiveIterator, int min, int max)
    {
        if (competitiveIterator.DocID() > min)
        {
            min = Math.Min(competitiveIterator.DocID(), max);
        }

        if (iterator.DocID() < min)
        {
            if (iterator.DocID() == min - 1)
            {
                iterator.NextDoc();
            }
            else
            {
                iterator.Advance(min);
            }
        }

        for (int doc = iterator.DocID(); doc < max;)
        {
            // invariant
            if (Asserts.Enabled && !(competitiveIterator.DocID() <= doc))
                throw new InvalidOperationException("competitiveIterator.DocID()<=doc");
            if (competitiveIterator.DocID() < doc)
            {
                int competitiveNext = competitiveIterator.Advance(doc);
                if (competitiveNext != doc)
                {
                    doc = iterator.Advance(competitiveNext);
                    continue;
                }
            }

            if ((acceptDocs == null || acceptDocs[doc]) && (twoPhase == null || twoPhase.Matches()))
            {
                collector.Collect(doc);
            }

            doc = iterator.NextDoc();
        }
    }

    private void ScoreIteratorIntoBitSet(LeafCollector collector, Bits acceptDocs, DocIdSetIterator iterator, int min, int max)
    {
        if (iterator.DocID() < min)
        {
            if (iterator.DocID() == min - 1)
            {
                iterator.NextDoc();
            }
            else
            {
                iterator.Advance(min);
            }
        }

        for (int doc = iterator.DocID(); doc < max;)
        {
            int windowBase = doc;
            int windowMax = MathUtil.UnsignedMin(max, windowBase + DenseConjunctionBulkScorer.WINDOW_SIZE);
            if (Asserts.Enabled && !(windowMatches.ScanIsEmpty()))
                throw new InvalidOperationException("windowMatches.ScanIsEmpty()");
            if (twoPhase == null)
            {
                iterator.IntoBitSet(windowMax, windowMatches, windowBase);
            }
            else
            {
                twoPhase.IntoBitSet(windowMax, windowMatches, windowBase);
            }

            if (acceptDocs != null)
            {
                acceptDocs.ApplyMask(windowMatches, windowBase);
            }

            collector.Collect(new BitSetDocIdStream(windowMatches, windowBase));
            windowMatches.Clear();
            doc = iterator.DocID();
        }
    }
}