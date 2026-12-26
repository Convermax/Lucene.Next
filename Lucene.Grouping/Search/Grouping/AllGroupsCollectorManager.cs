namespace Lucene.Search.Grouping;

/// <summary>
/// A CollectorManager implementation for AllGroupsCollector.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class AllGroupsCollectorManager<T> : ICollectorManager<AllGroupsCollector<T>, ICollection<T>>
{
    private readonly Func<GroupSelector<T>> groupSelectorFactory;

    /// <summary>
    /// Creates a new AllGroupsCollectorManager.
    /// </summary>
    /// <param name="groupSelectorFactory">factory to create group selectors for each collector</param>
    public AllGroupsCollectorManager(Func<GroupSelector<T>> groupSelectorFactory)
    {
        this.groupSelectorFactory = groupSelectorFactory;
    }

    public virtual AllGroupsCollector<T> NewCollector()
    {
        return new AllGroupsCollector<T>(groupSelectorFactory());
    }

    public virtual ICollection<T> Reduce(ICollection<AllGroupsCollector<T>> collectors)
    {
        // Merge groups from all collectors
        HashSet<T> groups = new HashSet<T>();
        foreach (AllGroupsCollector<T> c in collectors)
        {
            groups.UnionWith(c.Groups);
        }

        return groups;
    }
}
