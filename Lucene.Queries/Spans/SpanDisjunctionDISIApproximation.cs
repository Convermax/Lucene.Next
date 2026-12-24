using Lucene.Search;

namespace Lucene.Queries.Spans;

/// <summary>
/// A <see cref="DocIdSetIterator"/> which is a disjunction of the approximations of the provided
/// iterators.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal class SpanDisjunctionDISIApproximation : DocIdSetIterator
{
    internal readonly SpanDisiPriorityQueue subIterators;
    internal readonly long cost;
    public SpanDisjunctionDISIApproximation(SpanDisiPriorityQueue subIterators)
    {
        this.subIterators = subIterators;
        long cost = 0;
        foreach (SpanDisiWrapper w in subIterators)
        {
            cost += w.cost;
        }

        this.cost = cost;
    }

    public override long Cost()
    {
        return cost;
    }

    public override int DocID()
    {
        return subIterators.Top().doc;
    }

    public override int NextDoc()
    {
        SpanDisiWrapper top = subIterators.Top();
        int doc = top.doc;
        do
        {
            top.doc = top.approximation.NextDoc();
            top = subIterators.UpdateTop();
        }
        while (top.doc == doc);
        return top.doc;
    }

    public override int Advance(int target)
    {
        SpanDisiWrapper top = subIterators.Top();
        do
        {
            top.doc = top.approximation.Advance(target);
            top = subIterators.UpdateTop();
        }
        while (top.doc < target);
        return top.doc;
    }
}
