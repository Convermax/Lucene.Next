namespace Lucene.Search;

/// <summary>
/// <para>
/// A <see cref="ICollectorManager{T1, T2}"/> that wraps a delegate <see cref="ICollectorManager{T1, T2}"/> and caches all
/// collected documents (and optionally scores) per slice, so they can be replayed to a second-pass
/// <see cref="ICollectorManager{T1, T2}"/> without re-running the query.
/// </para>
/// <para>
/// One <see cref="CachingCollector"/> is created per slice. During <c>Replay</c>, each cached slice
/// is replayed into a fresh second-pass collector, and all second-pass collectors are reduced
/// together. This works correctly with both sequential and concurrent search.
/// </para>
/// <para>
/// Example usage:
/// </para>
/// <code>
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
/// </code>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class CachingCollectorManager<C, R> : ICollectorManager<CachingCollector, R> where C : ICollector
{
    private readonly ICollectorManager<C, R> @delegate;
    private readonly bool cacheScores;
    private readonly double? maxRAMMB;
    private readonly int? maxDocsToCache;

    // One CachingCollector per slice
    private readonly IList<CachingCollector> cachingCollectors = new List<CachingCollector>();

    /// <param name="delegate">the first-pass <see cref="ICollectorManager{T1, T2}"/></param>
    /// <param name="cacheScores">whether to cache scores in addition to document IDs</param>
    /// <param name="maxRAMMB">the maximum RAM in MB to use per slice cache, or null if using maxDocsToCache</param>
    /// <param name="maxDocsToCache">the maximum number of documents to cache per slice, or null if using
    /// maxRAMMB</param>
    public CachingCollectorManager(ICollectorManager<C, R> @delegate, bool cacheScores, double? maxRAMMB, int? maxDocsToCache)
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
    /// Returns <c>true</c> if the search has been run and all per-slice caches are intact (none
    /// overflowed their RAM/doc budget). Returns <c>false</c> if the search has not yet been run or
    /// any cache overflowed.
    /// </summary>
    public virtual bool IsCached()
    {
        return !cachingCollectors.IsEmpty() && cachingCollectors.Stream().AllMatch((c) => c.IsCached());
    }

    /// <summary>
    /// Replays each per-slice cache into a fresh second-pass collector, then reduces all results.
    /// </summary>
    /// <exception cref="InvalidOperationException">if <see cref="IsCached()"/> returns <c>false</c></exception>
    public virtual R2 Replay<C2, R2>(ICollectorManager<C2, R2> secondPassManager) where C2 : ICollector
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
