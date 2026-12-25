namespace Lucene.Search;

/// <summary>
/// A composite <see cref="ICollectorManager{T1, T2}"/> which wraps a set of <see cref="ICollectorManager{T1, T2}"/> instances,
/// akin to how <see cref="MultiCollector"/> wraps <c>Collector</c> instances.
/// </summary>
public class MultiCollectorManager : ICollectorManager<ICollector, object[]>
{
    private readonly ICollectorManager<ICollector, object>[] collectorManagers;
    public MultiCollectorManager(params ICollectorManager<ICollector, object>[] collectorManagers)
    {
        if (collectorManagers.Length < 1)
        {
            throw new ArgumentException("There must be at least one collector manager");
        }

        foreach (ICollectorManager<ICollector, object> collectorManager in collectorManagers)
        {
            if (collectorManager == null)
            {
                throw new ArgumentException("Collector managers should all be non-null");
            }
        }

        this.collectorManagers = (ICollectorManager<ICollector, object>[])collectorManagers;
    }

    public virtual ICollector NewCollector()
    {
        ICollector[] collectors = new ICollector[collectorManagers.Length];
        for (int i = 0; i < collectorManagers.Length; i++)
        {
            collectors[i] = collectorManagers[i].NewCollector();
        }

        return MultiCollector.Wrap(collectors);
    }

    public object[] Reduce(ICollection<ICollector> reducibleCollectors)
    {
        int size = reducibleCollectors.Count;
        object[] results = new object[collectorManagers.Length];
        for (int i = 0; i < collectorManagers.Length; i++)
        {
            IList<ICollector> reducibleCollector = new List<ICollector>(size);
            foreach (ICollector collector in reducibleCollectors)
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
