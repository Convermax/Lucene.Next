using J2N;
using Lucene.Search;

namespace Lucene.Misc.Search;

public class DocValuesStatsCollectorManager<T, S> : CollectorManager<DocValuesStatsCollector, S>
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
            S stats = (S)(collector.GetStats());
            merged.Merge(stats);
        }

        return merged;
    }
}
