namespace Lucene.Search;

/// <summary>
/// A composite <see cref="CollectorManager{T1, T2}"/> which wraps a set of <see cref="CollectorManager{T1, T2}"/> instances,
/// akin to how <see cref="MultiCollector"/> wraps <c>Collector</c> instances.
/// </summary>
public class MultiCollectorManager : CollectorManager<Collector, object[]>
{
    private readonly CollectorManager<Collector, object>[] collectorManagers;
    public MultiCollectorManager(params CollectorManager<Collector, object>[] collectorManagers)
    {
        if (collectorManagers.Length < 1)
        {
            throw new ArgumentException("There must be at least one collector manager");
        }

        foreach (CollectorManager<Collector, object> collectorManager in collectorManagers)
        {
            if (collectorManager == null)
            {
                throw new ArgumentException("Collector managers should all be non-null");
            }
        }

        this.collectorManagers = (CollectorManager<Collector, object>[])collectorManagers;
    }

    public virtual Collector NewCollector()
    {
        Collector[] collectors = new Collector[collectorManagers.Length];
        for (int i = 0; i < collectorManagers.Length; i++)
        {
            collectors[i] = collectorManagers[i].NewCollector();
        }

        return MultiCollector.Wrap(collectors);
    }

    public object[] Reduce(ICollection<Collector> reducibleCollectors)
    {
        int size = reducibleCollectors.Count;
        object[] results = new object[collectorManagers.Length];
        for (int i = 0; i < collectorManagers.Length; i++)
        {
            IList<Collector> reducibleCollector = new List<Collector>(size);
            foreach (Collector collector in reducibleCollectors)
            {
                // MultiCollector will not actually wrap the collector if only one is provided, so we
                // check the instance type here:
                if (collector is MultiCollector mc)
                {
                    reducibleCollector.Add(mc.GetCollectors()[i]);
                }
                else
                {
                    reducibleCollector.Add(collector);
                }
            }

            results[i] = collectorManagers[i].Reduce(reducibleCollector);
        }

        return results;
    }
}
