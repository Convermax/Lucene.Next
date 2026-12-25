using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// Wrapper used in <see cref="DisiPriorityQueue"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class DisiWrapper
{
    public readonly DocIdSetIterator Iterator;
    // Same as `iterator` if `iterator` is an instance of PostingsEnum, null otherwise
    internal readonly PostingsEnum postingsEnum;
    public readonly Scorer Scorer;
    public readonly Scorable Scorable;
    public readonly long Cost;
    // the match cost for two-phase iterators, 0 otherwise
    public readonly float MatchCost;
    // the current doc, used for comparison
    public int Doc;
    // reference to a next element, see #topList
    public DisiWrapper Next;
    // An approximation of the iterator, or the iterator itself if it does not
    // support two-phase iteration
    public readonly DocIdSetIterator Approximation;
    // A two-phase view of the iterator, or null if the iterator does not support
    // two-phase iteration
    public readonly TwoPhaseIterator TwoPhaseView;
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
        this.Scorer = Objects.RequireNonNull(scorer);
        this.Scorable = ScorerUtil.LikelyTermScorer(scorer);
        if (impacts)
        {
            this.Iterator = ScorerUtil.LikelyImpactsEnum(scorer.GetIterator());
        }
        else
        {
            this.Iterator = scorer.GetIterator();
        }

        this.postingsEnum = Iterator is PostingsEnum pe ? pe : null;
        this.Cost = Iterator.Cost;
        this.Doc = -1;
        this.TwoPhaseView = scorer.GetTwoPhaseIterator();
        if (TwoPhaseView != null)
        {
            Approximation = TwoPhaseView.approximation;
            MatchCost = TwoPhaseView.MatchCost;
        }
        else
        {
            Approximation = Iterator;
            MatchCost = 0F;
        }

        this.weight = weight;
    }
}
