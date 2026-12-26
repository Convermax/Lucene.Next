namespace Lucene.Search.Grouping;

/// <summary>
/// A <see cref="ICollectorManager{T1, T2}"/> implementation for <see cref="DistinctValuesCollector{T, R}"/> that supports
/// parallel collection and merges results by taking the union of distinct values per group across
/// segments.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DistinctValuesCollectorManager<T, R> : ICollectorManager<DistinctValuesCollector<T, R>, IList<DistinctValuesCollector<T, R>.GroupCount>>
{
    private readonly Func<GroupSelector<T>> groupSelectorFactory;
    private readonly ICollection<SearchGroup<T>> searchGroups;
    private readonly Func<GroupSelector<R>> valueSelectorFactory;

    /// <summary>
    /// Creates a new DistinctValuesCollectorManager.
    /// </summary>
    /// <param name="groupSelectorFactory">factory to create group selectors for each collector</param>
    /// <param name="searchGroups">the search groups from the first pass</param>
    /// <param name="valueSelectorFactory">factory to create value selectors for each collector</param>
    public DistinctValuesCollectorManager(Func<GroupSelector<T>> groupSelectorFactory, ICollection<SearchGroup<T>> searchGroups, Func<GroupSelector<R>> valueSelectorFactory)
    {
        this.groupSelectorFactory = groupSelectorFactory;
        this.searchGroups = searchGroups;
        this.valueSelectorFactory = valueSelectorFactory;
    }

    public virtual DistinctValuesCollector<T, R> NewCollector()
    {
        return new DistinctValuesCollector<T, R>(groupSelectorFactory(), searchGroups, valueSelectorFactory());
    }

    public virtual IList<DistinctValuesCollector<T, R>.GroupCount> Reduce(ICollection<DistinctValuesCollector<T, R>> collectors)
    {
        IList<IList<DistinctValuesCollector<T, R>.GroupCount>> allGroupsList = new List<IList<DistinctValuesCollector<T, R>.GroupCount>>();
        foreach (DistinctValuesCollector<T, R> collector in collectors)
        {
            allGroupsList.Add(collector.Groups);
        }

        if (allGroupsList.IsEmpty())
        {
            return ListUtils.Of<DistinctValuesCollector<T, R>.GroupCount>();
        }
        // Merge by taking the union of uniqueValues for each group across all collectors.
        // All collectors share the same searchGroups so position j in each list is the same group.
        IList<DistinctValuesCollector<T, R>.GroupCount> first = allGroupsList[0];
        IList<DistinctValuesCollector<T, R>.GroupCount> merged = new List<DistinctValuesCollector<T, R>.GroupCount>(first.Count);
        for (int j = 0; j < first.Count; j++)
        {
            HashSet<R> union = new HashSet<R>(first[j].UniqueValues);
            for (int i = 1; i < allGroupsList.Count; i++)
            {
                if (Asserts.Enabled && !(allGroupsList[i].Count == first.Count))
                    throw new InvalidOperationException("allGroupsList[i].Count==first.Count");
                union.AddAll(allGroupsList[i][j].UniqueValues);
            }

            merged.Add(new DistinctValuesCollector<T, R>.GroupCount(first[j].GroupValue, union));
        }

        return merged;
    }
}
