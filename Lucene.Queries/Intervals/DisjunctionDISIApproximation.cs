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
            cost += w.Cost;
        }

        this.cost = cost;
    }

    public override long Cost => cost;

    public override int DocID => subIterators.Top.Doc;

    public override int NextDoc()
    {
        DisiWrapper top = subIterators.Top;
        int doc = top.Doc;
        do
        {
            top.Doc = top.Approximation.NextDoc();
            top = subIterators.UpdateTop();
        }
        while (top.Doc == doc);
        return top.Doc;
    }

    public override int Advance(int target)
    {
        DisiWrapper top = subIterators.Top;
        do
        {
            top.Doc = top.Approximation.Advance(target);
            top = subIterators.UpdateTop();
        }
        while (top.Doc < target);
        return top.Doc;
    }
}
