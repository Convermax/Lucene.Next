using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// Wrapper used in <see cref="DisiPriorityQueue"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class DisiWrapper
{
    public readonly DocIdSetIterator iterator;
    // Same as `iterator` if `iterator` is an instance of PostingsEnum, null otherwise
    internal readonly PostingsEnum postingsEnum;
    public readonly Scorer scorer;
    public readonly Scorable scorable;
    public readonly long cost;
    // the match cost for two-phase iterators, 0 otherwise
    public readonly float matchCost;
    // the current doc, used for comparison
    public int doc;
    // reference to a next element, see #topList
    public DisiWrapper next;
    // An approximation of the iterator, or the iterator itself if it does not
    // support two-phase iteration
    public readonly DocIdSetIterator approximation;
    // A two-phase view of the iterator, or null if the iterator does not support
    // two-phase iteration
    public readonly TwoPhaseIterator twoPhaseView;
    // For WANDScorer
    internal long scaledMaxScore;
    // for MaxScoreBulkScorer
    internal float maxWindowScore;
    // for CombinedFieldQuery (BM25F)
    internal readonly float weight;
    public DisiWrapper(Scorer scorer, bool impacts) : this(scorer, impacts, 1F)
    {
    }

    internal DisiWrapper(Scorer scorer, bool impacts, float weight)
    {
        this.scorer = Objects.RequireNonNull(scorer);
        this.scorable = ScorerUtil.LikelyTermScorer(scorer);
        if (impacts)
        {
            this.iterator = ScorerUtil.LikelyImpactsEnum(scorer.GetEnumerator());
        }
        else
        {
            this.iterator = scorer.GetEnumerator();
        }

        this.postingsEnum = iterator is PostingsEnum pe ? pe : null;
        this.cost = iterator.Cost();
        this.doc = -1;
        this.twoPhaseView = scorer.TwoPhaseIterator();
        if (twoPhaseView != null)
        {
            approximation = twoPhaseView.approximation;
            matchCost = twoPhaseView.MatchCost();
        }
        else
        {
            approximation = iterator;
            matchCost = 0F;
        }

        this.weight = weight;
    }
}
