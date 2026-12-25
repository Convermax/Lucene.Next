using Lucene.Search;

namespace Lucene.Misc.Search;

/// <summary>
/// <para>
/// A <see cref="ICollectorManager{T1, T2}"/> implementation for <see cref="DocValuesStatsCollector"/>.
/// </para>
/// <para>
/// Example usage:
/// </para>
/// <code>
/// IndexSearcher searcher = ...; // your IndexSearcher
/// DocValuesStatsCollectorManager&lt;Long, DocValuesStats.LongDocValuesStats&gt; manager =
///     new DocValuesStatsCollectorManager&lt;&gt;(() -&gt; new DocValuesStats.LongDocValuesStats("price"));
/// DocValuesStats.LongDocValuesStats stats = searcher.search(new MatchAllDocsQuery(), manager);
/// </code>
/// </summary>
/// <typeparam name="T">the type of the DocValues field value</typeparam>
/// <typeparam name="S">the type of <see cref="DocValuesStats{T}"/></typeparam>
public class DocValuesStatsCollectorManager<T, S> : ICollectorManager<DocValuesStatsCollector, S>
    where S : DocValuesStats<T>
{
    private readonly Func<S> statsSupplier;
    /// <summary>
    /// Creates a new DocValuesStatsCollectorManager.
    /// </summary>
    /// <param name = "statsSupplier">a supplier that creates new stats instances for each collector</param>
    public DocValuesStatsCollectorManager(Func<S> statsSupplier)
    {
        this.statsSupplier = statsSupplier;
    }

    public virtual DocValuesStatsCollector NewCollector()
    {
        return new DocValuesStatsCollector(statsSupplier.Get());
    }

    public virtual S Reduce(ICollection<DocValuesStatsCollector> collectors)
    {
        S merged = statsSupplier.Get();
        foreach (DocValuesStatsCollector collector in collectors)
        {
            S stats = (S)collector.GetStats();
            merged.Merge(stats);
        }

        return merged;
    }
}
