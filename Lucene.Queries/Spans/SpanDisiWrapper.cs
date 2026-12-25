using Lucene.Search;

namespace Lucene.Queries.Spans;

/// <summary>
/// Wrapper used in <see cref="SpanDisiPriorityQueue"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class SpanDisiWrapper
{
    public readonly DocIdSetIterator Iterator;
    public readonly long Cost;
    // the match cost for two-phase iterators, 0 otherwise
    public readonly float MatchCost;
    // the current doc, used for comparison
    public int Doc;
    // reference to a next element, see #topList
    public SpanDisiWrapper Next;
    // An approximation of the iterator, or the iterator itself if it does not
    // support two-phase iteration
    public readonly DocIdSetIterator Approximation;
    // A two-phase view of the iterator, or null if the iterator does not support
    // two-phase iteration
    public readonly TwoPhaseIterator TwoPhaseView;
    public readonly Spans Spans;
    // last doc of approximation that did match
    public int LastApproxMatchDoc;
    // last doc of approximation that did not match
    public int LastApproxNonMatchDoc;
    public SpanDisiWrapper(Spans spans)
    {
        this.Spans = spans;
        this.Iterator = spans;
        this.Cost = Iterator.Cost;
        this.Doc = -1;
        this.TwoPhaseView = spans.AsTwoPhaseIterator();
        if (TwoPhaseView != null)
        {
            Approximation = TwoPhaseView.Approximation;
            MatchCost = TwoPhaseView.MatchCost;
        }
        else
        {
            Approximation = Iterator;
            MatchCost = 0F;
        }

        this.LastApproxNonMatchDoc = -2;
        this.LastApproxMatchDoc = -2;
    }
}
