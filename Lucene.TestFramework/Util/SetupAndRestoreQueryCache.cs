using Lucene.Search;
using Lucene.Util;

namespace Lucene.Tests.Util;

/// <summary>
/// Replaces {@link IndexSearcher}'s default query cache and caching policy with a fresh cache and a
/// policy that randomly caches. The previous defaults are restored afterwards, so this callback can
/// be nested (suite level and test level).
/// </summary>
internal sealed class SetupAndRestoreQueryCache : IBeforeAfterCallback
{
    private IQueryCache previousCache;
    private IQueryCachingPolicy previousPolicy;
    private LRUQueryCache cache;

    public void Before()
    {
        previousCache = IndexSearcher.GetDefaultQueryCache();
        previousPolicy = IndexSearcher.GetDefaultQueryCachingPolicy();

        cache = new LRUQueryCache(10000, 1 << 25, (_) => true, float.PositiveInfinity);
        IndexSearcher.SetDefaultQueryCache(cache);
        IndexSearcher.SetDefaultQueryCachingPolicy(LuceneTestCaseParent.MAYBE_CACHE_POLICY);
    }

    public void After()
    {
        IndexSearcher.SetDefaultQueryCache(previousCache);
        IndexSearcher.SetDefaultQueryCachingPolicy(previousPolicy);
        if (cache != null)
        {
            cache.Clear();
        }

        IOUtils.Dispose(cache);
        cache = null;
    }
}
