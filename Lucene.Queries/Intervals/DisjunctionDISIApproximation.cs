using Lucene.Search;

namespace Lucene.Queries.Intervals;

/// <summary>
/// A <see cref="DocIdSetIterator"/> which is a disjunction of the approximations of the provided
/// iterators.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal class DisjunctionDISIApproximation : DocIdSetIterator
{
    internal readonly DisiPriorityQueue subIterators;
    internal readonly long cost;
    public DisjunctionDISIApproximation(DisiPriorityQueue subIterators)
    {
        this.subIterators = subIterators;
        long cost = 0;
        foreach (DisiWrapper w in subIterators)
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
        DisiWrapper top = subIterators.Top();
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
        DisiWrapper top = subIterators.Top();
        do
        {
            top.doc = top.approximation.Advance(target);
            top = subIterators.UpdateTop();
        }
        while (top.doc < target);
        return top.doc;
    }
}
