namespace Lucene.Search;

/// <summary>
/// <para>
/// A policy defining which filters should be cached.
/// </para>
/// <para>
/// Implementations of this class must be thread-safe.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="UsageTrackingQueryCachingPolicy"/>
/// <seealso cref="LRUQueryCache"/>
public interface IQueryCachingPolicy
{
    /// <summary>
    /// Callback that is called every time that a cached filter is used. This is typically useful if
    /// the policy wants to track usage statistics in order to make decisions.
    /// </summary>
    void OnUse(Query query);
    /// <summary>
    /// Whether the given <see cref="Query"/> is worth caching. This method will be called by the <see cref="IQueryCache"/> to know whether to cache. It will first attempt to load a <see cref="DocIdSet"/> from the
    /// cache. If it is not cached yet and this method returns <c>true</c> then a cache entry
    /// will be generated. Otherwise an uncached scorer will be returned.
    /// </summary>
    bool ShouldCache(Query query);
}
