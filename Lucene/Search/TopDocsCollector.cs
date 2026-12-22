using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
public abstract class TopDocsCollector<T> : Collector
    where T: ScoreDoc
{
    /// <summary>
    /// This is used in case topDocs() is called with illegal parameters, or there simply aren't
    /// (enough) results.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static readonly TopDocs EMPTY_TOPDOCS = new TopDocs(new TotalHits(0, TotalHits.Relation.EQUAL_TO), new ScoreDoc[0]);
    /// <summary>
    /// The priority queue which holds the top documents. Note that different implementations of
    /// PriorityQueue give different meaning to 'top documents'. HitQueue for example aggregates the
    /// top scoring documents, while other PQ implementations may hold documents sorted by other
    /// criteria.
    /// </summary>
    public readonly PriorityQueue<T> pq;
    /// <summary>
    /// The total number of documents that the collector encountered.
    /// </summary>
    public int totalHits;
    /// <summary>
    /// Whether {@link #totalHits} is exact or a lower bound.
    /// </summary>
    protected TotalHits.Relation totalHitsRelation = TotalHits.Relation.EQUAL_TO;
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
    /// Returns a {@link TopDocs} instance containing the given results. If <code>results</code> is
    /// null it means there are no results to return, either because there were 0 calls to collect() or
    /// because the arguments to topDocs were invalid.
    /// </summary>
    protected virtual TopDocs NewTopDocs(ScoreDoc[] results, int start)
    {
        return results == null ? EMPTY_TOPDOCS : new TopDocs(new TotalHits(totalHits, totalHitsRelation), results);
    }

    /// <summary>
    /// The total number of documents that matched this query.
    /// </summary>
    public virtual int GetTotalHits()
    {
        return totalHits;
    }

    /// <summary>
    /// The number of valid PQ entries
    /// </summary>
    protected virtual int TopDocsSize()
    {
        // In case pq was populated with sentinel values, there might be less
        // results than pq.size(). Therefore return all results until either
        // pq.size() or totalHits.
        return Math.Min(totalHits, pq.Size());
    }

    /// <summary>
    /// Returns the top docs that were collected by this collector.
    /// </summary>
    public virtual TopDocs TopDocs()
    {
        // In case pq was populated with sentinel values, there might be less
        // results than pq.size(). Therefore return all results until either
        // pq.size() or totalHits.
        return TopDocs(0, TopDocsSize());
    }

    /// <summary>
    /// Returns the documents in the range [start .. pq.size()) that were collected by this collector.
    /// Note that if {@code start >= pq.size()}, an empty TopDocs is returned.<br>
    /// This method is convenient to call if the application always asks for the last results, starting
    /// from the last 'page'.<br>
    /// <b>NOTE:</b> you cannot call this method more than once for each search execution. If you need
    /// to call it more than once, passing each time a different <code>start</code>, you should call
    /// {@link #topDocs()} and work with the returned {@link TopDocs} object, which will contain all
    /// the results this search execution collected.
    /// </summary>
    public virtual TopDocs TopDocs(int start)
    {
        // In case pq was populated with sentinel values, there might be less
        // results than pq.size(). Therefore return all results until either
        // pq.size() or totalHits.
        return TopDocs(start, TopDocsSize());
    }

    /// <summary>
    /// Returns the documents in the range [start .. start+howMany) that were collected by this
    /// collector. Note that if {@code start >= pq.size()}, an empty TopDocs is returned, and if
    /// pq.size() - start &lt; howMany, then only the available documents in [start .. pq.size()) are
    /// returned.<br>
    /// This method is useful to call in case pagination of search results is allowed by the search
    /// application, as well as it attempts to optimize the memory used by allocating only as much as
    /// requested by howMany.<br>
    /// <b>NOTE:</b> you cannot call this method more than once for each search execution. If you need
    /// to call it more than once, passing each time a different range, you should call {@link
    /// #topDocs()} and work with the returned {@link TopDocs} object, which will contain all the
    /// results this search execution collected.
    /// </summary>
    public virtual TopDocs TopDocs(int start, int howMany)
    {
        // In case pq was populated with sentinel values, there might be less
        // results than pq.size(). Therefore return all results until either
        // pq.size() or totalHits.
        int size = TopDocsSize();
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
    /// Prune the least competitive hits until the number of candidates is less than or equal to {@code
    /// keep}. This is typically called before {@link #populateResults} to ensure we are at right pos.
    /// </summary>
    protected virtual void PruneLeastCompetitiveHitsTo(int keep)
    {
        for (int i = pq.Size() - keep; i > 0; i--)
        {
            pq.Pop();
        }
    }

    public abstract Lucene.Search.LeafCollector GetLeafCollector(Lucene.Index.LeafReaderContext context);
    public abstract Lucene.Search.ScoreMode ScoreMode();
}

public interface IDocCollectorBase
{
    int GetTotalHits();
    TopDocs TopDocs(int start);
    TopDocs TopDocs(int start, int howMany);
    Lucene.Search.LeafCollector GetLeafCollector(Lucene.Index.LeafReaderContext context);
}