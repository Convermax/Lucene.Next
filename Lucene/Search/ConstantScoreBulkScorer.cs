using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Bulk scorer for no-score constant-score iterators that batches doc IDs via <see cref="DocIdSetIterator.IntoBitSet"/>.
/// </summary>
internal sealed class ConstantScoreBulkScorer : BulkScorer
{
    /// <summary>
    /// Plain iterators that are expected to match less than one doc out of this number are better
    /// collected one doc at a time: loading, collecting and clearing a window costs the same however
    /// few matches it has. This is 32 matches per window of <see cref="DenseConjunctionBulkScorer.WindowSize"/> docs.
    /// </summary>
    internal static readonly int SparseThresholdInverse = 128;

    private readonly Scorer scorer;
    private readonly DocIdSetIterator iterator;
    // When non-null, matches of the approximation must be confirmed via twoPhase#matches() /
    // twoPhase#intoBitSet rather than taken as-is.
    private readonly TwoPhaseIterator twoPhase;
    private readonly FixedBitSet windowMatches = new FixedBitSet(DenseConjunctionBulkScorer.WindowSize);
    internal ConstantScoreBulkScorer(float score, ScoreMode scoreMode, DocIdSetIterator iterator) : this(score, scoreMode, iterator, null)
    {
    }

    /// <summary>
    /// Variant that confirms the matches of a <see cref="TwoPhaseIterator"/>. It is worthwhile when the
    /// two-phase iterator overrides <see cref="TwoPhaseIterator.IntoBitSet"/> with a bulk implementation, so
    /// a single clause can be collected window-by-window instead of confirmed one doc at a time.
    /// </summary>
    internal ConstantScoreBulkScorer(float score, ScoreMode scoreMode, TwoPhaseIterator twoPhase) : this(score, scoreMode, twoPhase.approximation, twoPhase)
    {
    }

    private ConstantScoreBulkScorer(float score, ScoreMode scoreMode, DocIdSetIterator iterator, TwoPhaseIterator twoPhase)
    {
        if (scoreMode.NeedsScores)
        {
            throw new ArgumentException("ScoreMode must not need scores: " + scoreMode.Name());
        }

        if (twoPhase == null && TwoPhaseIterator.Unwrap(iterator) != null)
        {
            throw new ArgumentException("Iterator must not wrap a TwoPhaseIterator");
        }

        this.scorer = twoPhase == null ? new ConstantScoreScorer(score, scoreMode, iterator) : new ConstantScoreScorer(score, scoreMode, twoPhase);
        this.iterator = iterator;
        this.twoPhase = twoPhase;
    }

    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        collector.SetScorer(scorer);
        DocIdSetIterator competitiveIterator = collector.GetCompetitiveIterator();
        if (competitiveIterator != null)
        {
            ScoreIterator(collector, acceptDocs, iterator, twoPhase, competitiveIterator, min, max);
        }
        else if (ScoreIteratorIntoBitSet(collector, acceptDocs, iterator, min, max) == false)
        {
            return DocIdSetIterator.NoMoreDocs;
        }

        return iterator.DocID;
    }

    public override long Cost => iterator.Cost;

    private static void ScoreIterator(ILeafCollector collector, IBits acceptDocs, DocIdSetIterator iterator, TwoPhaseIterator twoPhase, DocIdSetIterator competitiveIterator, int min, int max)
    {
        if (competitiveIterator.DocID > min)
        {
            min = Math.Min(competitiveIterator.DocID, max);
        }

        if (iterator.DocID < min)
        {
            if (iterator.DocID == min - 1)
            {
                iterator.NextDoc();
            }
            else
            {
                iterator.Advance(min);
            }
        }

        for (int doc = iterator.DocID; doc < max;)
        {
            // invariant
            if (Asserts.Enabled && !(competitiveIterator.DocID <= doc))
                throw new InvalidOperationException("competitiveIterator.DocID()<=doc");
            if (competitiveIterator.DocID < doc)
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

    // False if the collector wants no more documents
    private bool ScoreIteratorIntoBitSet(ILeafCollector collector, IBits acceptDocs, DocIdSetIterator iterator, int min, int max)
    {
        if (iterator.DocID < min)
        {
            if (iterator.DocID == min - 1)
            {
                iterator.NextDoc();
            }
            else
            {
                iterator.Advance(min);
            }
        }

        IEndingCollector ending = IEndingCollector.Ask(collector);
        bool ended = false;
        for (int doc = iterator.DocID; doc < max && ended == false;)
        {
            int windowBase = doc;
            int windowMax = MathUtil.UnsignedMin(max, windowBase + DenseConjunctionBulkScorer.WindowSize);
            if (Asserts.Enabled && !windowMatches.ScanIsEmpty())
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
            doc = iterator.DocID;
            ended = ending != null && ending.HasEnded;
        }

        if (ending != null)
        {
            ending.CallerAsks = false;
        }

        return ended == false;
    }
}
