using Lucene.Search;

namespace Lucene.Queries.Intervals;

internal class DisiWrapper
{
    public readonly DocIdSetIterator iterator;
    public readonly IntervalIterator intervals;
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
    public DisiWrapper(IntervalIterator iterator)
    {
        this.intervals = iterator;
        this.iterator = iterator;
        this.cost = iterator.Cost();
        this.doc = -1;
        this.approximation = iterator;
        this.matchCost = iterator.MatchCost();
    }
}
