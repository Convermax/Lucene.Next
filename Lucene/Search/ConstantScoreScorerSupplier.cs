using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Specialization of <see cref="ScorerSupplier"/> for queries that produce constant scores.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class ConstantScoreScorerSupplier : ScorerSupplier
{
    /// <summary>
    /// Create a <see cref="ConstantScoreScorerSupplier"/> that matches all docs in [0, maxDoc).
    /// </summary>
    public static ConstantScoreScorerSupplier MatchAll(float score, ScoreMode scoreMode, int maxDoc)
    {
        return FromIterator(DocIdSetIterator.All(maxDoc), score, scoreMode, maxDoc);
    }

    /// <summary>
    /// Create a <see cref="ConstantScoreScorerSupplier"/> for the given iterator.
    /// </summary>
    public static ConstantScoreScorerSupplier FromIterator(DocIdSetIterator iterator, float score, ScoreMode scoreMode, int maxDoc)
    {
        return new AnonymousConstantScoreScorerSupplier(score, scoreMode, maxDoc, iterator);
    }

    private sealed class AnonymousConstantScoreScorerSupplier : ConstantScoreScorerSupplier
    {
        public override long Cost => iterator.Cost;

        public override DocIdSetIterator GetEnumerator(long leadCost)
        {
            return iterator;
        }

        private readonly DocIdSetIterator iterator;
        public AnonymousConstantScoreScorerSupplier(float score, ScoreMode scoreMode, int maxDoc, DocIdSetIterator iterator) : base(score, scoreMode, maxDoc)
        {
            this.iterator = iterator;
        }
    }

    private readonly ScoreMode scoreMode;
    private readonly float score;
    private readonly int maxDoc;
    /// <summary>
    /// Constructor, invoked by sub-classes.
    /// </summary>
    protected ConstantScoreScorerSupplier(float score, ScoreMode scoreMode, int maxDoc)
    {
        this.scoreMode = scoreMode;
        this.score = score;
        this.maxDoc = maxDoc;
    }

    /// <summary>
    /// Return an iterator given the cost of the leading clause.
    /// </summary>
    public abstract DocIdSetIterator GetEnumerator(long leadCost);
    public override Scorer Get(long leadCost)
    {
        DocIdSetIterator iterator = GetEnumerator(leadCost);
        TwoPhaseIterator twoPhase = TwoPhaseIterator.Unwrap(iterator);
        if (twoPhase == null)
        {
            return new ConstantScoreScorer(score, scoreMode, iterator);
        }
        else
        {
            return new ConstantScoreScorer(score, scoreMode, twoPhase);
        }
    }

    public override BulkScorer GetBulkScorer()
    {
        DocIdSetIterator iterator = GetEnumerator(long.MaxValue);
        TwoPhaseIterator twoPhase = TwoPhaseIterator.Unwrap(iterator);
        // Where only the best hits count, few are looked at. A set of bits goes into a window by the word, however few there are
        bool dense = iterator.Cost >= maxDoc / DenseConjunctionBulkScorer.DensityThresholdInverse || scoreMode == ScoreMode.TopScores && iterator is BitSetIterator;
        if (maxDoc >= DenseConjunctionBulkScorer.WindowSize / 2 && dense)
        {
            IList<DocIdSetIterator> iterators;
            IList<TwoPhaseIterator> twoPhases;
            if (twoPhase == null)
            {
                iterators = Collections.SingletonList(iterator);
                twoPhases = Collections.EmptyList<TwoPhaseIterator>();
            }
            else
            {
                iterators = Collections.EmptyList<DocIdSetIterator>();
                twoPhases = Collections.SingletonList(twoPhase);
            }

            return new DenseConjunctionBulkScorer(iterators, twoPhases, maxDoc, score);
        }
        else if (scoreMode.NeedsScores == false && (twoPhase != null || iterator.Cost >= maxDoc / ConstantScoreBulkScorer.SparseThresholdInverse))
        {
            // Collect window-by-window via intoBitSet. For a two-phase iterator this confirms matches in
            // its (possibly bulk) intoBitSet; the only overhead over a plain leap-frog is the reusable
            // window bit set, which buys batched live-docs masking and bulk collection in return. Plain
            // iterators that are expected to be sparse are collected one doc at a time instead.
            return twoPhase == null ? new ConstantScoreBulkScorer(score, scoreMode, iterator) : new ConstantScoreBulkScorer(score, scoreMode, twoPhase);
        }
        else
        {
            Scorer scorer = twoPhase == null ? new ConstantScoreScorer(score, scoreMode, iterator) : new ConstantScoreScorer(score, scoreMode, twoPhase);
            return new Weight.DefaultBulkScorer(scorer);
        }
    }
}
