using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A base class for all collectors that return a <c>Lucene.Search.TopDocs</c> output. This collector allows easy
/// extension by providing a single constructor which accepts a <c>PriorityQueue</c> as well as
/// protected members for that priority queue and a counter of the number of total hits.<br/>
/// Extending classes can override any of the methods to provide their own implementation, as well as
/// avoid the use of the priority queue entirely by passing null to <c>TopDocsCollector(PriorityQueue)</c>. In that case however, you might want to consider overriding
/// all methods, in order to avoid a NullPointerException.
/// </summary>
public abstract class TopDocsCollector<T> : ICollector
    where T : ScoreDoc
{
    /// <summary>
    /// This is used in case topDocs() is called with illegal parameters, or there simply aren't
    /// (enough) results.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static readonly TopDocs EmptyTopdocs = new TopDocs(new TotalHits(0, TotalHitsRelation.EqualTo), new ScoreDoc[0]);
    /// <summary>
    /// The priority queue which holds the top documents. Note that different implementations of
    /// PriorityQueue give different meaning to 'top documents'. HitQueue for example aggregates the
    /// top scoring documents, while other PQ implementations may hold documents sorted by other
    /// criteria.
    /// </summary>
    protected internal readonly PriorityQueue<T> pq;
    /// <summary>
    /// The total number of documents that the collector encountered.
    /// </summary>
    protected internal int totalHits;
    /// <summary>
    /// Whether <c>TotalHits</c> is exact or a lower bound.
    /// </summary>
    protected TotalHitsRelation totalHitsRelation = TotalHitsRelation.EqualTo;
    protected TopDocsCollector(PriorityQueue<T> pq)
    {
        this.pq = pq;
    }

    /// <summary>
    /// Populates the results array with the ScoreDoc instances. This can be overridden in case a
    /// different ScoreDoc type should be returned.
    /// </summary>
    protected virtual void PopulateResults(ScoreDoc[] results, int howMany)
    {
        for (int i = howMany - 1; i >= 0; i--)
        {
            results[i] = pq.Pop();
        }
    }

    /// <summary>
    /// Returns a <see cref="Lucene.Search.TopDocs"/> instance containing the given results. If <c>results</c> is
    /// null it means there are no results to return, either because there were 0 calls to collect() or
    /// because the arguments to topDocs were invalid.
    /// </summary>
    protected virtual TopDocs NewTopDocs(ScoreDoc[] results, int start)
    {
        return results == null ? EmptyTopdocs : new TopDocs(new TotalHits(totalHits, totalHitsRelation), results);
    }

    /// <summary>
    /// The total number of documents that matched this query.
    /// </summary>
    public virtual int TotalHits => totalHits;

    /// <summary>
    /// The number of valid PQ entries
    /// </summary>
    protected virtual int TopDocsSize
    {
        get
        {
            // In case pq was populated with sentinel values, there might be less
            // results than pq.size(). Therefore return all results until either
            // pq.size() or totalHits.
            return Math.Min(totalHits, pq.Count);
        }
    }

    /// <summary>
    /// Returns the top docs that were collected by this collector.
    /// </summary>
    public virtual TopDocs GetTopDocs()
    {
        // In case pq was populated with sentinel values, there might be less
        // results than pq.size(). Therefore return all results until either
        // pq.size() or totalHits.
        return GetTopDocs(0, TopDocsSize);
    }

    /// <summary>
    /// Returns the documents in the range [start .. pq.size()) that were collected by this collector.
    /// Note that if <c>start &gt;= pq.size()</c>, an empty TopDocs is returned.<br/>
    /// This method is convenient to call if the application always asks for the last results, starting
    /// from the last 'page'.<br/>
    /// <b>NOTE:</b> you cannot call this method more than once for each search execution. If you need
    /// to call it more than once, passing each time a different <c>start</c>, you should call
    /// <see cref="GetTopDocs()"/> and work with the returned <see cref="Lucene.Search.TopDocs"/> object, which will contain all
    /// the results this search execution collected.
    /// </summary>
    public virtual TopDocs GetTopDocs(int start)
    {
        // In case pq was populated with sentinel values, there might be less
        // results than pq.size(). Therefore return all results until either
        // pq.size() or totalHits.
        return GetTopDocs(start, TopDocsSize);
    }

    /// <summary>
    /// Returns the documents in the range [start .. start+howMany) that were collected by this
    /// collector. Note that if <c>start &gt;= pq.size()</c>, an empty TopDocs is returned, and if
    /// pq.size() - start &lt; howMany, then only the available documents in [start .. pq.size()) are
    /// returned.<br/>
    /// This method is useful to call in case pagination of search results is allowed by the search
    /// application, as well as it attempts to optimize the memory used by allocating only as much as
    /// requested by howMany.<br/>
    /// <b>NOTE:</b> you cannot call this method more than once for each search execution. If you need
    /// to call it more than once, passing each time a different range, you should call <see cref="GetTopDocs()"/> and work with the returned <see cref="Lucene.Search.TopDocs"/> object, which will contain all the
    /// results this search execution collected.
    /// </summary>
    public virtual TopDocs GetTopDocs(int start, int howMany)
    {
        // In case pq was populated with sentinel values, there might be less
        // results than pq.size(). Therefore return all results until either
        // pq.size() or totalHits.
        int size = TopDocsSize;
        if (howMany < 0)
        {
            throw new ArgumentException("Number of hits requested must be greater than 0 but value was " + howMany);
        }

        if (start < 0)
        {
            throw new ArgumentException("Expected value of starting position is between 0 and " + size + ", got " + start);
        }

        if (start >= size || howMany == 0)
        {
            return NewTopDocs(null, start);
        }

        // We know that start < pqsize, so just fix howMany.
        howMany = Math.Min(size - start, howMany);
        ScoreDoc[] results = new ScoreDoc[howMany];
        // Prune the least competitive hits until we reach the requested range.
        // Note that this loop will usually not be executed, since the common usage
        // should be that the caller asks for the last howMany results. However it's
        // needed here for completeness.
        PruneLeastCompetitiveHitsTo(start + howMany);
        // Get the requested results from pq.
        PopulateResults(results, howMany);
        return NewTopDocs(results, start);
    }

    /// <summary>
    /// Prune the least competitive hits until the number of candidates is less than or equal to <c>keep</c>. This is typically called before <see cref="PopulateResults"/> to ensure we are at right pos.
    /// </summary>
    protected virtual void PruneLeastCompetitiveHitsTo(int keep)
    {
        for (int i = pq.Count - keep; i > 0; i--)
        {
            pq.Pop();
        }
    }

    public abstract ILeafCollector GetLeafCollector(LeafReaderContext context);
    public abstract ScoreMode ScoreMode { get; }
}

public interface IDocCollectorBase
{
    int TotalHits { get; }
    TopDocs GetTopDocs(int start);
    TopDocs GetTopDocs(int start, int howMany);
    ILeafCollector GetLeafCollector(LeafReaderContext context);
}
