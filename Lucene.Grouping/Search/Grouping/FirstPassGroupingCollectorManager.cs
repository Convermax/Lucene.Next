namespace Lucene.Search.Grouping;

/// <summary>
/// <para>
/// A CollectorManager implementation for <see cref="FirstPassGroupingCollector{T}"/> that supports parallel
/// collection and merges results across segments.
/// </para>
/// <para>
/// Example usage:
/// </para>
/// <code>
/// IndexSearcher searcher = new IndexSearcher(reader);
/// Sort groupSort = Sort.RELEVANCE;
/// int topNGroups = 10;
///
/// FirstPassGroupingCollectorManager&lt;BytesRef&gt; manager =
///     new FirstPassGroupingCollectorManager&lt;&gt;(
///         () -&gt; new TermGroupSelector("category"),
///         groupSort,
///         0,
///         topNGroups);
///
/// Collection&lt;SearchGroup&lt;BytesRef&gt;&gt; searchGroups = searcher.search(query, manager);
///
/// // searchGroups can then be passed to a second pass collector manager like TopGroupsCollectorManager for full group results
/// </code>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FirstPassGroupingCollectorManager<T> : ICollectorManager<FirstPassGroupingCollector<T>, ICollection<SearchGroup<T>>>
{
    private readonly Func<GroupSelector<T>> groupSelectorFactory;
    private readonly Sort groupSort;
    private readonly int groupOffset;
    private readonly int topNGroups;
    private readonly bool ignoreDocsWithoutGroupField;

    /// <summary>
    /// Creates a new FirstPassGroupingCollectorManager.
    /// </summary>
    /// <param name="groupSelectorFactory">factory to create group selectors for each collector</param>
    /// <param name="groupSort">the sort to use for groups</param>
    /// <param name="groupOffset">The offset in the collected groups</param>
    /// <param name="topNGroups">the maximum number of groups to return, starting at <c>groupOffset</c></param>
    public FirstPassGroupingCollectorManager(Func<GroupSelector<T>> groupSelectorFactory, Sort groupSort, int groupOffset, int topNGroups) : this(groupSelectorFactory, groupSort, groupOffset, topNGroups, false)
    {
    }

    /// <summary>
    /// Creates a new FirstPassGroupingCollectorManager.
    /// </summary>
    /// <param name="groupSelectorFactory">factory to create group selectors for each collector</param>
    /// <param name="groupSort">the sort to use for groups</param>
    /// <param name="groupOffset">The offset in the collected groups</param>
    /// <param name="topNGroups">the maximum number of groups to return, starting at <c>groupOffset</c></param>
    /// <param name="ignoreDocsWithoutGroupField">whether to ignore documents without a group field</param>
    public FirstPassGroupingCollectorManager(Func<GroupSelector<T>> groupSelectorFactory, Sort groupSort, int groupOffset, int topNGroups, bool ignoreDocsWithoutGroupField)
    {
        if (groupOffset < 0)
        {
            throw new ArgumentException("groupOffset must be >= 0 (got " + groupOffset + ")");
        }

        if (topNGroups < 1)
        {
            throw new ArgumentException("topNGroups must be >= 1 (got " + topNGroups + ")");
        }

        this.groupSelectorFactory = groupSelectorFactory;
        this.groupSort = groupSort;
        this.groupOffset = groupOffset;
        this.topNGroups = topNGroups;
        this.ignoreDocsWithoutGroupField = ignoreDocsWithoutGroupField;
    }

    public virtual FirstPassGroupingCollector<T> NewCollector()
    {
        return new FirstPassGroupingCollector<T>(groupSelectorFactory(), groupSort, groupOffset + topNGroups, ignoreDocsWithoutGroupField);
    }

    public virtual ICollection<SearchGroup<T>> Reduce(ICollection<FirstPassGroupingCollector<T>> collectors)
    {
        IList<ICollection<SearchGroup<T>>> allGroups = new List<ICollection<SearchGroup<T>>>();
        foreach (FirstPassGroupingCollector<T> collector in collectors)
        {
            ICollection<SearchGroup<T>> groups = collector.GetTopGroups(0);
            if (groups != null)
            {
                allGroups.Add(groups);
            }
        }

        return SearchGroup<T>.Merge(allGroups, groupOffset, topNGroups, groupSort);
    }
}
