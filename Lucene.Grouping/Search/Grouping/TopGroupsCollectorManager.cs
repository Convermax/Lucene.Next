namespace Lucene.Search.Grouping;

/// <summary>
/// A CollectorManager implementation for TopGroupsCollector.
/// </summary>
public class TopGroupsCollectorManager<T> : ICollectorManager<TopGroupsCollector<T>, TopGroups<T>>
{
    private readonly Func<GroupSelector<T>> groupSelectorFactory;
    private readonly ICollection<SearchGroup<T>> searchGroups;
    private readonly Sort groupSort;
    private readonly Sort sortWithinGroup;
    private readonly int withinGroupOffset;
    private readonly int maxDocsPerGroup;
    private readonly bool getMaxScores;
    private readonly TopGroups<T>.ScoreMergeMode scoreMergeMode;

    /// <summary>
    /// Creates a new TopGroupsCollectorManager.
    /// </summary>
    /// <param name="groupSelectorFactory">factory to create group selectors for each collector</param>
    /// <param name="searchGroups">the search groups from the first pass</param>
    /// <param name="groupSort">the sort to use for groups</param>
    /// <param name="sortWithinGroup">the sort to use within each group</param>
    /// <param name="withinGroupOffset">the offset within each group to start collecting documents</param>
    /// <param name="maxDocsPerGroup">the maximum number of documents per group</param>
    /// <param name="getMaxScores">whether to compute max scores</param>
    public TopGroupsCollectorManager(Func<GroupSelector<T>> groupSelectorFactory, ICollection<SearchGroup<T>> searchGroups, Sort groupSort, Sort sortWithinGroup, int withinGroupOffset, int maxDocsPerGroup, bool getMaxScores) : this(groupSelectorFactory, searchGroups, groupSort, sortWithinGroup, withinGroupOffset, maxDocsPerGroup, getMaxScores, TopGroups<T>.ScoreMergeMode.None)
    {
    }

    /// <summary>
    /// Creates a new TopGroupsCollectorManager.
    /// </summary>
    /// <param name="groupSelectorFactory">factory to create group selectors for each collector</param>
    /// <param name="searchGroups">the search groups from the first pass</param>
    /// <param name="groupSort">the sort to use for groups</param>
    /// <param name="sortWithinGroup">the sort to use within each group</param>
    /// <param name="withinGroupOffset">the offset within each group to start collecting documents</param>
    /// <param name="maxDocsPerGroup">the maximum number of documents per group</param>
    /// <param name="getMaxScores">whether to compute max scores</param>
    /// <param name="scoreMergeMode">the mode for merging scores across shards</param>
    public TopGroupsCollectorManager(Func<GroupSelector<T>> groupSelectorFactory, ICollection<SearchGroup<T>> searchGroups, Sort groupSort, Sort sortWithinGroup, int withinGroupOffset, int maxDocsPerGroup, bool getMaxScores, TopGroups<T>.ScoreMergeMode scoreMergeMode)
    {
        this.groupSelectorFactory = groupSelectorFactory;
        this.searchGroups = searchGroups;
        this.groupSort = groupSort;
        this.sortWithinGroup = sortWithinGroup;
        this.withinGroupOffset = withinGroupOffset;
        this.maxDocsPerGroup = maxDocsPerGroup;
        this.getMaxScores = getMaxScores;
        this.scoreMergeMode = scoreMergeMode;
    }

    public virtual TopGroupsCollector<T> NewCollector()
    {
        return new TopGroupsCollector<T>(groupSelectorFactory(), searchGroups, groupSort, sortWithinGroup, withinGroupOffset + maxDocsPerGroup, getMaxScores);
    }

    public virtual TopGroups<T> Reduce(ICollection<TopGroupsCollector<T>> collectors)
    {
        // Merge results from multiple collectors
        IList<TopGroups<T>> shardGroupsList = collectors.Stream().Map(c => c.GetTopGroups(0)).ToList();

        return TopGroups<T>.Merge(shardGroupsList, groupSort, sortWithinGroup, withinGroupOffset, maxDocsPerGroup, scoreMergeMode);
    }
}
