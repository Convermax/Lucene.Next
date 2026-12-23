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
/// <summary>
/// A {@link CollectorManager} that wraps a delegate {@link CollectorManager} and caches all
/// collected documents (and optionally scores) per slice, so they can be replayed to a second-pass
/// {@link CollectorManager} without re-running the query.
///
/// <p>One {@link CachingCollector} is created per slice. During {@link #replay}, each cached slice
/// is replayed into a fresh second-pass collector, and all second-pass collectors are reduced
/// together. This works correctly with both sequential and concurrent search.
///
/// <p>Example usage:
///
/// <pre class="prettyprint">
/// CachingCollectorManager&lt;C1, R1&gt; caching = new CachingCollectorManager&lt;&gt;(
///     firstPassManager, cacheScores, maxRAMMB, null);
/// R1 firstResult = searcher.search(query, caching);
///
/// if (caching.isCached()) {
///   R2 secondResult = caching.replay(secondPassManager);
/// } else {
///   // cache overflowed — re-run the query
///   R2 secondResult = searcher.search(query, secondPassManager);
/// }
/// </pre>
/// </summary>
/// <remarks>@lucene.experimental</remarks>
public class CachingCollectorManager<C, R> : CollectorManager<CachingCollector, R> where C : Collector
{
    private readonly CollectorManager<C, R> @delegate;
    private readonly bool cacheScores;
    private readonly double? maxRAMMB;
    private readonly int? maxDocsToCache;

    // One CachingCollector per slice
    private readonly IList<CachingCollector> cachingCollectors = new List<CachingCollector>();

    /// <param name = "delegate">the first-pass {@link CollectorManager}</param>
    /// <param name = "cacheScores">whether to cache scores in addition to document IDs</param>
    /// <param name = "maxRAMMB">the maximum RAM in MB to use per slice cache, or null if using maxDocsToCache</param>
    /// <param name = "maxDocsToCache">the maximum number of documents to cache per slice, or null if using
    /// maxRAMMB</param>
    public CachingCollectorManager(CollectorManager<C, R> @delegate, bool cacheScores, double? maxRAMMB, int? maxDocsToCache)
    {
        if (maxRAMMB == null && maxDocsToCache == null || maxRAMMB != null && maxDocsToCache != null)
        {
            throw new ArgumentException("Exactly one of maxRAMMB or maxDocsToCache must be set");
        }

        this.@delegate = @delegate;
        this.cacheScores = cacheScores;
        this.maxRAMMB = maxRAMMB;
        this.maxDocsToCache = maxDocsToCache;
    }

    public virtual CachingCollector NewCollector()
    {
        C collector = @delegate.NewCollector();
        CachingCollector cache = maxDocsToCache != null ? CachingCollector.Create(collector, cacheScores, maxDocsToCache.Value) : CachingCollector.Create(collector, cacheScores, maxRAMMB.Value);
        cachingCollectors.Add(cache);
        return cache;
    }

    public virtual R Reduce(ICollection<CachingCollector> collectors)
    {
        IList<C> originals = new List<C>(collectors.Count);
        foreach (CachingCollector cache in collectors)
        {
            originals.Add((C)cache.@in);
        }

        return @delegate.Reduce(originals);
    }

    /// <summary>
    /// Returns {@code true} if the search has been run and all per-slice caches are intact (none
    /// overflowed their RAM/doc budget). Returns {@code false} if the search has not yet been run or
    /// any cache overflowed.
    /// </summary>
    public virtual bool IsCached()
    {
        return !cachingCollectors.IsEmpty() && cachingCollectors.Stream().AllMatch((c) => c.IsCached());
    }

    /// <summary>
    /// Replays each per-slice cache into a fresh second-pass collector, then reduces all results.
    /// </summary>
    /// <exception cref = "IllegalStateException">if {@link #isCached()} returns {@code false}</exception>
    public virtual R2 Replay<C2, R2>(CollectorManager<C2, R2> secondPassManager) where C2 : Collector
    {
        if (!IsCached())
        {
            throw new InvalidOperationException("cache is not available; re-run the query instead");
        }

        IList<C2> secondCollectors = new List<C2>(cachingCollectors.Count);
        foreach (CachingCollector cache in cachingCollectors)
        {
            C2 secondCollector = secondPassManager.NewCollector();
            cache.Replay(secondCollector);
            secondCollectors.Add(secondCollector);
        }

        return secondPassManager.Reduce(secondCollectors);
    }
}
