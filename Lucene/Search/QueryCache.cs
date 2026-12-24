namespace Lucene.Search;

public interface QueryCache
{
    /// <summary>
    /// Return a wrapper around the provided <code>weight</code> that will cache matching docs
    /// per-segment accordingly to the given <code>policy</code>. NOTE: The returned weight will only
    /// be equivalent if scores are not needed.
    /// </summary>
    /// <remarks>@seeCollector#scoreMode()</remarks>
    Weight DoCache(Weight weight, QueryCachingPolicy policy);
}
