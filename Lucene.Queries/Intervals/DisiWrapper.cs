using Lucene.Search;

namespace Lucene.Queries.Intervals;

internal class DisiWrapper
{
    public readonly DocIdSetIterator Iterator;
    public readonly IntervalIterator Intervals;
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
    public DisiWrapper(IntervalIterator iterator)
    {
        this.Intervals = iterator;
        this.Iterator = iterator;
        this.Cost = iterator.Cost;
        this.Doc = -1;
        this.Approximation = iterator;
        this.MatchCost = iterator.MatchCost;
    }
}
