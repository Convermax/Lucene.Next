using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A Scorer for OR like queries, counterpart of <c>ConjunctionScorer</c>.
/// </summary>
internal sealed class DisjunctionSumScorer : DisjunctionScorer
{
    private readonly IList<Scorer> scorers;
    /// <summary>
    /// Construct a <c>DisjunctionScorer</c>.
    /// </summary>
    /// <param name="subScorers">Array of at least two subscorers.</param>
    internal DisjunctionSumScorer(IList<Scorer> subScorers, ScoreMode scoreMode, long leadCost) : base(subScorers, scoreMode, leadCost)
    {
        this.scorers = subScorers;
    }

    protected override float Score(DisiWrapper topList)
    {
        double score = 0;
        for (DisiWrapper w = topList; w != null; w = w.next)
        {
            score += w.scorable.Score();
        }

        return (float)score;
    }

    public override int AdvanceShallow(int target)
    {
        int min = DocIdSetIterator.NO_MORE_DOCS;
        foreach (Scorer scorer in scorers)
        {
            if (scorer.DocID() <= target)
            {
                min = Math.Min(min, scorer.AdvanceShallow(target));
            }
        }

        return min;
    }

    public override float GetMaxScore(int upTo)
    {
        double maxScore = 0;
        foreach (Scorer scorer in scorers)
        {
            if (scorer.DocID() <= upTo)
            {
                maxScore += scorer.GetMaxScore(upTo);
            }
        }

        return (float)MathUtil.SumUpperBound(maxScore, scorers.Count);
    }
}
