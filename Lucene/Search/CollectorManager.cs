namespace Lucene.Search;

/// <summary>
/// <para>
/// A manager of collectors. This class is useful to parallelize execution of search requests and has
/// two main methods:
/// </para>
/// <list type="bullet">
/// <item><description><c>NewCollector()</c> which must return a NEW collector which will be used to collect a
///       certain set of leaves.</description></item>
/// <item><description><c>Reduce(ICollection)</c> which will be used to reduce the results of individual
///       collections into a meaningful result. This method is only called after all leaves have been
///       fully collected.</description></item>
/// </list>
/// <para>
/// <b>Note:</b> Multiple <see cref="ILeafCollector"/>s may be requested for the same <see cref="Lucene.Index.LeafReaderContext"/> via <c>Collector.GetLeafCollector(LeafReaderContext)</c> across the different
/// <c>Collector</c>s returned by <c>NewCollector()</c>. Any computation or logic that needs to
/// happen once per segment requires specific handling in the collector manager implementation,
/// because the collection of an entire segment may be split across threads.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="IndexSearcher.Search(Query, int)"/>
public interface ICollectorManager<C, out T>
{
    /// <summary>
    /// Return a new <c>Collector</c>. This must return a different instance on each call.
    /// </summary>
    C NewCollector();
    /// <summary>
    /// Reduce the results of individual collectors into a meaningful result. For instance a <see cref="TopDocsCollector{T}"/> would compute the <see cref="TopDocsCollector{T}.GetTopDocs()">top docs</see> of each
    /// collector and then merge them using <see cref="TopDocs.Merge(int, TopDocs[])"/>. This method must be
    /// called after collection is finished on all provided collectors.
    /// </summary>
    T Reduce(ICollection<C> collectors);
}
