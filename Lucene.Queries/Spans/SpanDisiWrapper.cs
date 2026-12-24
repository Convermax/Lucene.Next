using Lucene.Search;

namespace Lucene.Queries.Spans;

/// <summary>
/// Wrapper used in <see cref="SpanDisiPriorityQueue"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class SpanDisiWrapper
{
    public readonly DocIdSetIterator iterator;
    public readonly long cost;
    // the match cost for two-phase iterators, 0 otherwise
    public readonly float matchCost;
    // the current doc, used for comparison
    public int doc;
    // reference to a next element, see #topList
    public SpanDisiWrapper next;
    // An approximation of the iterator, or the iterator itself if it does not
    // support two-phase iteration
    public readonly DocIdSetIterator approximation;
    // A two-phase view of the iterator, or null if the iterator does not support
    // two-phase iteration
    public readonly TwoPhaseIterator twoPhaseView;
    public readonly Spans spans;
    // last doc of approximation that did match
    public int lastApproxMatchDoc;
    // last doc of approximation that did not match
    public int lastApproxNonMatchDoc;
    public SpanDisiWrapper(Spans spans)
    {
        this.spans = spans;
        this.iterator = spans;
        this.cost = iterator.Cost();
        this.doc = -1;
        this.twoPhaseView = spans.AsTwoPhaseIterator();
        if (twoPhaseView != null)
        {
            approximation = twoPhaseView.Approximation();
            matchCost = twoPhaseView.MatchCost();
        }
        else
        {
            approximation = iterator;
            matchCost = 0F;
        }

        this.lastApproxNonMatchDoc = -2;
        this.lastApproxMatchDoc = -2;
    }
}
