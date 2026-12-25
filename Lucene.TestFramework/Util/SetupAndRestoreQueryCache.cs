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
        previousCache = IndexSearcher.DefaultQueryCache;
        previousPolicy = IndexSearcher.DefaultQueryCachingPolicy;

        cache = new LRUQueryCache(10000, 1 << 25, (_) => true, float.PositiveInfinity);
        IndexSearcher.DefaultQueryCache = cache;
        IndexSearcher.DefaultQueryCachingPolicy = LuceneTestCaseParent.MaybeCachePolicy;
    }

    public void After()
    {
        IndexSearcher.DefaultQueryCache = previousCache;
        IndexSearcher.DefaultQueryCachingPolicy = previousPolicy;
        if (cache != null)
        {
            cache.Clear();
        }

        IOUtils.Dispose(cache);
        cache = null;
    }
}
