namespace Lucene.Search;

/// <summary>
/// A cache for queries.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="LRUQueryCache"/>
public interface IQueryCache
{
    /// <summary>
    /// Return a wrapper around the provided <c>weight</c> that will cache matching docs
    /// per-segment accordingly to the given <c>policy</c>. NOTE: The returned weight will only
    /// be equivalent if scores are not needed.
    /// </summary>
    /// <remarks>See <c>Collector.ScoreMode()</c></remarks>
    Weight DoCache(Weight weight, IQueryCachingPolicy policy);
}
