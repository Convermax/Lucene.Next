namespace Lucene.Search.Grouping;

/// <summary>
/// <para>
/// A <see cref="ICollectorManager{T1, T2}"/> for <see cref="BlockGroupingCollector"/> that merges results from multiple
/// collectors into a single <see cref="TopGroups{T}"/>. This is intended for use with concurrent search,
/// where each slice is searched by a separate <see cref="BlockGroupingCollector"/>.
/// </para>
/// <para>
/// Documents must be indexed as blocks using <see cref="Lucene.Index.IndexWriter.AddDocuments">IndexWriter.addDocuments()</see> or <see cref="Lucene.Index.IndexWriter.UpdateDocuments(Lucene.Index.Term, IEnumerable{IEnumerable{Lucene.Index.IIndexableField}})">IndexWriter.updateDocuments()</see>.
/// </para>
/// <para>
/// <b>NOTE</b>: All documents in a group block must be processed by the same <see cref="BlockGroupingCollector"/> instance. This means that the <see cref="Lucene.Search.IndexSearcher"/>'s slices must not split a segment in a way that places
/// documents from the same block into different slices. The default <see cref="Lucene.Search.IndexSearcher.Slices"/> implementation (inter-segment only) satisfies this
/// constraint. If intra-segment concurrency is desired, the caller must override <see cref="Lucene.Search.IndexSearcher.Slices"/> to ensure each doc block falls entirely within one
/// slice.
/// </para>
/// <para>
/// See <see cref="BlockGroupingCollector"/> for more details.
/// </para>
/// <para>
/// Example usage:
/// </para>
/// <code>
/// IndexSearcher searcher = ...; // your IndexSearcher
/// Query lastDocPerGroupQuery = new TermQuery(new Term("groupEnd", "true"));
/// Weight lastDocPerGroup = searcher.createWeight(
///     searcher.rewrite(lastDocPerGroupQuery), ScoreMode.COMPLETE_NO_SCORES, 1);
///
/// BlockGroupingCollectorManager&lt;BytesRef&gt; manager = new BlockGroupingCollectorManager&lt;&gt;(
///     Sort.RELEVANCE,   // groupSort
///     0,                // groupOffset
///     10,               // topNGroups
///     true,             // needsScores
///     lastDocPerGroup,
///     Sort.RELEVANCE,   // withinGroupSort
///     0,                // withinGroupOffset
///     5);               // maxDocsPerGroup
///
/// TopGroups&lt;BytesRef&gt; result = searcher.search(query, manager);
/// </code>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BlockGroupingCollectorManager<T> : ICollectorManager<BlockGroupingCollector, TopGroups<T>>
{
    private readonly Sort groupSort;
    private readonly int groupOffset;
    private readonly int topNGroups;
    private readonly bool needsScores;
    private readonly Weight lastDocPerGroup;

    private readonly Sort withinGroupSort;
    private readonly int withinGroupOffset;
    private readonly int maxDocsPerGroup;

    /// <summary>
    /// Creates a new BlockGroupingCollectorManager.
    /// </summary>
    /// <param name="groupSort">the sort used to rank groups</param>
    /// <param name="groupOffset">the offset into the groups to start returning from</param>
    /// <param name="topNGroups">the maximum number of groups to return, starting at <c>groupOffset</c></param>
    /// <param name="needsScores">whether scores are needed (must be true if groupSort or withinGroupSort uses
    ///     scores)</param>
    /// <param name="lastDocPerGroup">a <see cref="Weight"/> that matches the last document in each group block</param>
    /// <param name="withinGroupSort">the sort used to rank documents within each group</param>
    /// <param name="withinGroupOffset">the offset into each group's documents to start returning from</param>
    /// <param name="maxDocsPerGroup">how many top documents to keep per group, counted from the top of the
    ///     group (not from <c>withinGroupOffset</c>); to return <c>n</c> documents after the offset,
    ///     pass <c>withinGroupOffset + n</c></param>
    public BlockGroupingCollectorManager(Sort groupSort, int groupOffset, int topNGroups, bool needsScores, Weight lastDocPerGroup, Sort withinGroupSort, int withinGroupOffset, int maxDocsPerGroup)
    {
        if (groupSort == null)
        {
            throw new ArgumentException("groupSort must not be null");
        }

        if (withinGroupSort == null)
        {
            throw new ArgumentException("withinGroupSort must not be null");
        }

        if (groupOffset < 0)
        {
            throw new ArgumentException("groupOffset must be >= 0 (got " + groupOffset + ")");
        }

        if (topNGroups < 1)
        {
            throw new ArgumentException("topNGroups must be >= 1 (got " + topNGroups + ")");
        }

        if (withinGroupOffset < 0)
        {
            throw new ArgumentException("withinGroupOffset must be >= 0 (got " + withinGroupOffset + ")");
        }

        if (maxDocsPerGroup < 1)
        {
            throw new ArgumentException("maxDocsPerGroup must be >= 1 (got " + maxDocsPerGroup + ")");
        }

        this.groupSort = groupSort;
        this.groupOffset = groupOffset;
        this.topNGroups = topNGroups;
        this.needsScores = needsScores;
        this.lastDocPerGroup = lastDocPerGroup;
        this.withinGroupSort = withinGroupSort;
        this.withinGroupOffset = withinGroupOffset;
        this.maxDocsPerGroup = maxDocsPerGroup;
    }

    public virtual BlockGroupingCollector NewCollector()
    {
        return new BlockGroupingCollector(groupSort, groupOffset + topNGroups, needsScores, lastDocPerGroup);
    }

    public virtual TopGroups<T> Reduce(ICollection<BlockGroupingCollector> collectors)
    {
        IList<TopGroups<T>> shardGroupsList = new List<TopGroups<T>>();
        foreach (BlockGroupingCollector collector in collectors)
        {
            TopGroups<object> topGroups = collector.GetTopGroups(withinGroupSort, 0, withinGroupOffset, maxDocsPerGroup);
            if (topGroups != null && topGroups.Groups.Length > 0)
            {
                GroupDocs<T>[] typedGroups = topGroups.Groups.Select(g => new GroupDocs<T>(g.Score, g.MaxScore, g.TotalHits, g.ScoreDocs, default, g.GroupSortValues)).ToArray();
                TopGroups<T> typed = new TopGroups<T>(topGroups.GroupSort, topGroups.WithinGroupSort, topGroups.TotalHitCount, topGroups.TotalGroupedHitCount, typedGroups, topGroups.MaxScore);
                shardGroupsList.Add(topGroups.TotalGroupCount != null ? new TopGroups<T>(typed, topGroups.TotalGroupCount) : typed);
            }
        }

        return TopGroups<T>.MergeBlockGroups(shardGroupsList, groupSort, groupOffset, topNGroups, withinGroupSort);
    }
}
