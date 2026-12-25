using static Lucene.Search.Weight;

namespace Lucene.Search;

/// <summary>
/// A supplier of <see cref="Scorer"/>. This allows to get an estimate of the cost before building the
/// <see cref="Scorer"/>.
/// </summary>
public abstract class ScorerSupplier
{
    /// <summary>
    /// Get the <see cref="Scorer"/>. This may not return <c>null</c> and must be called at most once.
    /// </summary>
    /// <param name="leadCost">Cost of the scorer that will be used in order to lead iteration. This can be
    ///     interpreted as an upper bound of the number of times that <see cref="DocIdSetIterator.NextDoc"/>,
    ///     <see cref="DocIdSetIterator.Advance"/> and <see cref="TwoPhaseIterator.Matches"/> will be called. Under
    ///     doubt, pass <c>long.MaxValue</c>, which will produce a <see cref="Scorer"/> that has good
    ///     iteration capabilities.</param>
    public abstract Scorer Get(long leadCost);
    /// <summary>
    /// Optional method: Get a scorer that is optimized for bulk-scoring. The default implementation
    /// iterates matches from the <see cref="Scorer"/> but some queries can have more efficient approaches
    /// for matching all hits.
    /// </summary>
    public virtual BulkScorer GetBulkScorer()
    {
        return new DefaultBulkScorer(Get(long.MaxValue));
    }

    /// <summary>
    /// Get an estimate of the <see cref="Scorer"/> that would be returned by <see cref="Get"/>. This may be a
    /// costly operation, so it should only be called if necessary.
    /// </summary>
    /// <seealso cref="DocIdSetIterator.Cost"/>
    public abstract long Cost { get; }
    /// <summary>
    /// Inform this <see cref="ScorerSupplier"/> that its returned scorers produce scores that get passed to
    /// the collector, as opposed to partial scores that then need to get combined (e.g. summed up).
    /// Note that this method also gets called if scores are not requested, e.g. because the score mode
    /// is <see cref="ScoreMode.CompleteNoScores"/>, so implementations should look at both the score mode
    /// and this boolean to know whether to prepare for reacting to <c>Scorer.SetMinCompetitiveScore(float)</c> calls.
    /// </summary>
    public virtual void SetTopLevelScoringClause()
    {
    }

    public Scorer this[long leadCost]
    {
        get
        {
            return Get(leadCost);
        }
    }
}
