using Lucene.Search;

namespace Lucene.Queries.Intervals;

internal abstract class ConjunctionIntervalIterator : IntervalIterator
{
    internal readonly DocIdSetIterator approximation;
    internal readonly IReadOnlyList<IntervalIterator> subIterators;
    internal readonly float cost;
    internal ConjunctionIntervalIterator(IReadOnlyList<IntervalIterator> subIterators)
    {
        this.approximation = ConjunctionUtils.IntersectIterators(subIterators);
        this.subIterators = subIterators;
        float costsum = 0;
        foreach (IntervalIterator it in subIterators)
        {
            costsum += it.MatchCost();
        }

        this.cost = costsum;
    }

    public override int DocID()
    {
        return approximation.DocID();
    }

    public override int NextDoc()
    {
        int doc = approximation.NextDoc();
        if (doc != NO_MORE_DOCS)
        {
            Reset();
        }

        return doc;
    }

    public override int Advance(int target)
    {
        int doc = approximation.Advance(target);
        if (doc != NO_MORE_DOCS)
        {
            Reset();
        }

        return doc;
    }

    protected abstract void Reset();
    public override long Cost()
    {
        return approximation.Cost();
    }

    public override float MatchCost()
    {
        return cost;
    }
}
