using Lucene.Queries.Function;
using Lucene.Util;
using Lucene.Util.Mutable;

namespace Lucene.Search.Grouping;

/// <summary>
/// Convenience class to perform grouping in a non distributed environment.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class GroupingSearch
{
    private readonly Func<GroupSelector> grouperFactory;
    private readonly Query groupEndDocs;

    private Sort groupSort = Sort.Relevance;
    private Sort sortWithinGroup = Sort.Relevance;

    private int groupDocsOffset;
    private int groupDocsLimit = 1;
    private bool includeMaxScore = true;

    private double? maxCacheRAMMB;
    private int? maxDocsToCache;
    private bool cacheScores;
    private bool allGroups;
    private bool allGroupHeads;
    private bool ignoreDocsWithoutGroupField;

    private object matchingGroups;
    private IBits matchingGroupHeads;

    /// <summary>
    /// Constructs a <c>GroupingSearch</c> instance that groups documents by index terms using
    /// DocValues. The group field can only have one token per document. This means that the field must
    /// not be analysed.
    /// </summary>
    /// <param name="groupField">The name of the field to group by.</param>
    public GroupingSearch(string groupField) : this(() => new TermGroupSelector(groupField), null)
    {
    }

    /// <summary>
    /// Constructs a <c>GroupingSearch</c> instance that groups documents using a <see cref="GroupSelector"/> factory.
    /// </summary>
    /// <param name="grouperFactory">a factory that creates fresh <see cref="GroupSelector"/> instances</param>
    public GroupingSearch(Func<GroupSelector> grouperFactory) : this(grouperFactory, null)
    {
    }

    /// <summary>
    /// Constructs a <c>GroupingSearch</c> instance that groups documents by function using a
    /// <see cref="ValueSource"/> instance.
    /// </summary>
    /// <param name="groupFunction">The function to group by specified as <see cref="ValueSource"/></param>
    /// <param name="valueSourceContext">The context of the specified groupFunction</param>
    public GroupingSearch(ValueSource groupFunction, Dictionary<object, object> valueSourceContext) : this(() => new ValueSourceGroupSelector(groupFunction, valueSourceContext), null)
    {
    }

    /// <summary>
    /// Constructor for grouping documents by doc block. This constructor can only be used when
    /// documents belonging in a group are indexed in one block.
    /// </summary>
    /// <param name="groupEndDocs">The query that marks the last document in all doc blocks</param>
    public GroupingSearch(Query groupEndDocs) : this(null, groupEndDocs)
    {
    }

    private GroupingSearch(Func<GroupSelector> grouperFactory, Query groupEndDocs)
    {
        this.grouperFactory = grouperFactory;
        this.groupEndDocs = groupEndDocs;
    }

    /// <summary>
    /// Executes a grouped search. Both the first pass and second pass are executed on the specified
    /// searcher.
    /// </summary>
    /// <param name="searcher">The <see cref="Lucene.Search.IndexSearcher"/> instance to execute the
    ///     grouped search on.</param>
    /// <param name="query">The query to execute with the grouping</param>
    /// <param name="groupOffset">The group offset</param>
    /// <param name="groupLimit">The number of groups to return from the specified group offset</param>
    /// <returns>the grouped result as a <see cref="TopGroups{T}"/> instance</returns>
    /// <exception cref="IOException">If any I/O related errors occur</exception>
    public virtual TopGroups<T> Search<T>(IndexSearcher searcher, Query query, int groupOffset, int groupLimit)
    {
        if (grouperFactory != null)
        {
            return GroupByFieldOrFunction<T>(searcher, query, groupOffset, groupLimit);
        }
        else if (groupEndDocs != null)
        {
            return GroupByDocBlock<T>(searcher, query, groupOffset, groupLimit);
        }
        else
        {
            throw new InvalidOperationException("Either groupField, groupFunction or groupEndDocs must be set."); // This can't happen...
        }
    }

    protected virtual TopGroups<T> GroupByFieldOrFunction<T>(IndexSearcher searcher, Query query, int groupOffset, int groupLimit)
    {
        Func<GroupSelector<T>> typedGrouperFactory = () => (GroupSelector<T>)grouperFactory();
        FirstPassGroupingCollectorManager<T> firstPassManager = new FirstPassGroupingCollectorManager<T>(typedGrouperFactory, groupSort, groupOffset, groupLimit, ignoreDocsWithoutGroupField);
        IList<ICollectorManager<ICollector, object>> firstRoundManagers = new List<ICollectorManager<ICollector, object>>();
        firstRoundManagers.Add(WrapManager(firstPassManager));
        AllGroupsCollectorManager<T> allGroupsManager;
        if (allGroups)
        {
            allGroupsManager = new AllGroupsCollectorManager<T>(typedGrouperFactory);
            firstRoundManagers.Add(WrapManager(allGroupsManager));
        }

        AllGroupHeadsCollectorManager<T> allGroupHeadsManager;
        if (allGroupHeads)
        {
            allGroupHeadsManager = new AllGroupHeadsCollectorManager<T>(typedGrouperFactory, sortWithinGroup);
            firstRoundManagers.Add(WrapManager(allGroupHeadsManager));
        }

        ICollectorManager<ICollector, object[]> firstRoundManager = new MultiCollectorManager(firstRoundManagers.ToArray());

        CachingCollectorManager<ICollector, object[]> cachingManager = null;
        object[] firstRoundResults;
        if (maxCacheRAMMB != null || maxDocsToCache != null)
        {
            cachingManager = new CachingCollectorManager<ICollector, object[]>(firstRoundManager, cacheScores, maxCacheRAMMB, maxDocsToCache);
            firstRoundResults = searcher.Search(query, cachingManager);
        }
        else
        {
            firstRoundResults = searcher.Search(query, firstRoundManager);
        }

        int resultIdx = 0;
        ICollection<SearchGroup<T>> topSearchGroups = (ICollection<SearchGroup<T>>)firstRoundResults[resultIdx++];

        matchingGroups = allGroups ? firstRoundResults[resultIdx++] : Collections.EmptyList<T>();

        if (allGroupHeads)
        {
            AllGroupHeadsCollectorManager<T>.GroupHeadsResult headsResult = (AllGroupHeadsCollectorManager<T>.GroupHeadsResult)firstRoundResults[resultIdx];
            matchingGroupHeads = headsResult.RetrieveGroupHeads(searcher.IndexReader.MaxDoc);
        }
        else
        {
            matchingGroupHeads = new IBits.MatchNoBits(searcher.IndexReader.MaxDoc);
        }

        if (topSearchGroups.IsEmpty())
        {
            return new TopGroups<T>(new SortField[0], new SortField[0], 0, 0, new GroupDocs<T>[0], float.NaN);
        }

        TopGroupsCollectorManager<T> secondPassManager = new TopGroupsCollectorManager<T>(typedGrouperFactory, topSearchGroups, groupSort, sortWithinGroup, groupDocsOffset, groupDocsLimit, includeMaxScore);

        TopGroups<T> secondResult;
        if (cachingManager != null && cachingManager.IsCached)
        {
            secondResult = cachingManager.Replay(secondPassManager);
        }
        else
        {
            secondResult = searcher.Search(query, secondPassManager);
        }

        if (allGroups)
        {
            return new TopGroups<T>(secondResult, ((ICollection<T>)matchingGroups).Count);
        }
        else
        {
            return secondResult;
        }
    }

    protected virtual TopGroups<T> GroupByDocBlock<T>(IndexSearcher searcher, Query query, int groupOffset, int groupLimit)
    {
        Query endDocsQuery = searcher.Rewrite(this.groupEndDocs);
        Weight groupEndDocs = searcher.CreateWeight(endDocsQuery, ScoreMode.CompleteNoScores, 1);
        BlockGroupingCollectorManager<T> bcm = new BlockGroupingCollectorManager<T>(groupSort, groupOffset, groupLimit, groupSort.NeedsScores || sortWithinGroup.NeedsScores, groupEndDocs, sortWithinGroup, groupDocsOffset, groupDocsOffset + groupDocsLimit);

        return searcher.Search(query, bcm);
    }

    /// <summary>
    /// Enables caching for the second pass search. The cache will not grow over a specified limit in
    /// MB. The cache is filled during the first pass searched and then replayed during the second pass
    /// searched. If the cache grows beyond the specified limit, then the cache is purged and not used
    /// in the second pass search.
    /// </summary>
    /// <param name="maxCacheRAMMB">The maximum amount in MB the cache is allowed to hold</param>
    /// <param name="cacheScores">Whether to cache the scores</param>
    /// <returns><c>this</c></returns>
    public virtual GroupingSearch SetCachingInMB(double maxCacheRAMMB, bool cacheScores)
    {
        this.maxCacheRAMMB = maxCacheRAMMB;
        this.maxDocsToCache = null;
        this.cacheScores = cacheScores;
        return this;
    }

    /// <summary>
    /// Enables caching for the second pass search. The cache will not contain more than the maximum
    /// specified documents. The cache is filled during the first pass searched and then replayed
    /// during the second pass searched. If the cache grows beyond the specified limit, then the cache
    /// is purged and not used in the second pass search.
    /// </summary>
    /// <param name="maxDocsToCache">The maximum number of documents the cache is allowed to hold</param>
    /// <param name="cacheScores">Whether to cache the scores</param>
    /// <returns><c>this</c></returns>
    public virtual GroupingSearch SetCaching(int maxDocsToCache, bool cacheScores)
    {
        this.maxDocsToCache = maxDocsToCache;
        this.maxCacheRAMMB = null;
        this.cacheScores = cacheScores;
        return this;
    }

    /// <summary>
    /// Disables any enabled cache.
    /// </summary>
    /// <returns><c>this</c></returns>
    public virtual GroupingSearch DisableCaching()
    {
        this.maxCacheRAMMB = null;
        this.maxDocsToCache = null;
        return this;
    }

    /// <summary>
    /// Specifies how groups are sorted. Defaults to <see cref="Sort.Relevance"/>.
    /// </summary>
    /// <param name="groupSort">The sort for the groups.</param>
    /// <returns><c>this</c></returns>
    public virtual GroupingSearch SetGroupSort(Sort groupSort)
    {
        this.groupSort = groupSort;
        return this;
    }

    /// <summary>
    /// Specified how documents inside a group are sorted. Defaults to <see cref="Sort.Relevance"/>.
    /// </summary>
    /// <param name="sortWithinGroup">The sort for documents inside a group</param>
    /// <returns><c>this</c></returns>
    public virtual GroupingSearch SetSortWithinGroup(Sort sortWithinGroup)
    {
        this.sortWithinGroup = sortWithinGroup;
        return this;
    }

    /// <summary>
    /// Specifies the offset for documents inside a group.
    /// </summary>
    /// <param name="groupDocsOffset">The offset for documents inside a</param>
    /// <returns><c>this</c></returns>
    public virtual GroupingSearch SetGroupDocsOffset(int groupDocsOffset)
    {
        this.groupDocsOffset = groupDocsOffset;
        return this;
    }

    /// <summary>
    /// Specifies the number of documents to return inside a group from the specified groupDocsOffset.
    /// </summary>
    /// <param name="groupDocsLimit">The number of documents to return inside a group</param>
    /// <returns><c>this</c></returns>
    public virtual GroupingSearch SetGroupDocsLimit(int groupDocsLimit)
    {
        this.groupDocsLimit = groupDocsLimit;
        return this;
    }

    /// <summary>
    /// Whether to include the score of the most relevant document per group.
    /// </summary>
    /// <param name="includeMaxScore">Whether to include the score of the most relevant document per group</param>
    /// <returns><c>this</c></returns>
    public virtual GroupingSearch SetIncludeMaxScore(bool includeMaxScore)
    {
        this.includeMaxScore = includeMaxScore;
        return this;
    }

    /// <summary>
    /// <para>
    /// Whether to also compute all groups matching the query. This can be used to determine the number
    /// of groups, which can be used for accurate pagination.
    /// </para>
    /// <para>
    /// When grouping by doc block the number of groups are automatically included in the <see cref="TopGroups{T}"/> and this option doesn't have any influence.
    /// </para>
    /// </summary>
    /// <param name="allGroups">to also compute all groups matching the query</param>
    /// <returns><c>this</c></returns>
    public virtual GroupingSearch SetAllGroups(bool allGroups)
    {
        this.allGroups = allGroups;
        return this;
    }

    /// <summary>
    /// If <see cref="SetAllGroups(bool)"/> was set to <c>true</c> then all matching groups are
    /// returned, otherwise an empty collection is returned.
    /// </summary>
    /// <typeparam name="T">The group value type. This can be a <see cref="BytesRef"/> or a <see cref="MutableValue"/>
    ///     instance. If grouping by doc block this the group value is always <c>null</c>.</typeparam>
    /// <returns>all matching groups are returned, or an empty collection</returns>
    public virtual ICollection<T> GetAllMatchingGroups<T>()
    {
        return matchingGroups == null ? Collections.EmptyList<T>() : (ICollection<T>)matchingGroups;
    }

    /// <summary>
    /// <para>
    /// Whether to compute all group heads (most relevant document per group) matching the query.
    /// </para>
    /// <para>
    /// This feature isn't enabled when grouping by doc block.
    /// </para>
    /// </summary>
    /// <param name="allGroupHeads">Whether to compute all group heads (most relevant document per group)
    ///     matching the query</param>
    /// <returns><c>this</c></returns>
    public virtual GroupingSearch SetAllGroupHeads(bool allGroupHeads)
    {
        this.allGroupHeads = allGroupHeads;
        return this;
    }

    /// <summary>
    /// Returns the matching group heads if <see cref="SetAllGroupHeads(bool)"/> was set to true or an
    /// empty bit set.
    /// </summary>
    /// <returns>The matching group heads if <see cref="SetAllGroupHeads(bool)"/> was set to true or an
    ///     empty bit set</returns>
    public virtual IBits AllGroupHeads => matchingGroupHeads;

    /// <summary>
    /// Whether to ignore documents that don't have the group field instead of putting them in a null
    /// group.
    /// </summary>
    /// <param name="ignoreDocsWithoutGroupField">Whether to ignore documents without group field</param>
    /// <returns><c>this</c></returns>
    public virtual GroupingSearch SetIgnoreDocsWithoutGroupField(bool ignoreDocsWithoutGroupField)
    {
        this.ignoreDocsWithoutGroupField = ignoreDocsWithoutGroupField;
        return this;
    }

    private static ICollectorManager<ICollector, object> WrapManager<TC, TR>(ICollectorManager<TC, TR> manager) where TC : ICollector
    {
        return new CollectorManagerAdapter<TC, TR>(manager);
    }

    private sealed class CollectorManagerAdapter<TC, TR> : ICollectorManager<ICollector, object> where TC : ICollector
    {
        private readonly ICollectorManager<TC, TR> inner;

        internal CollectorManagerAdapter(ICollectorManager<TC, TR> inner)
        {
            this.inner = inner;
        }

        public ICollector NewCollector() => inner.NewCollector();

        public object Reduce(ICollection<ICollector> collectors)
        {
            List<TC> typed = new List<TC>(collectors.Count);
            foreach (ICollector collector in collectors)
            {
                typed.Add((TC)collector);
            }

            return inner.Reduce(typed);
        }
    }
}
