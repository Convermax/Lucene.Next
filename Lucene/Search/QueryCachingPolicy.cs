namespace Lucene.Search;

public interface QueryCachingPolicy
{
    /// <summary>
    /// Callback that is called every time that a cached filter is used. This is typically useful if
    /// the policy wants to track usage statistics in order to make decisions.
    /// </summary>
    void OnUse(Query query);
    /// <summary>
    /// Whether the given {@link Query} is worth caching. This method will be called by the {@link
    /// QueryCache} to know whether to cache. It will first attempt to load a {@link DocIdSet} from the
    /// cache. If it is not cached yet and this method returns <code>true</code> then a cache entry
    /// will be generated. Otherwise an uncached scorer will be returned.
    /// </summary>
    bool ShouldCache(Query query);
}
