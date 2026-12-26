using Lucene.Util;

namespace Lucene.Search.Grouping;

/// <summary>
/// Represents result returned by a grouping search.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class TopGroups<T>
{
    /// <summary>
    /// Number of documents matching the search
    /// </summary>
    public readonly int TotalHitCount;

    /// <summary>
    /// Number of documents grouped into the topN groups
    /// </summary>
    public readonly int TotalGroupedHitCount;

    /// <summary>
    /// The total number of unique groups. If <c>null</c> this value is not computed.
    /// </summary>
    public readonly int? TotalGroupCount;

    /// <summary>
    /// Group results in groupSort order
    /// </summary>
    public readonly GroupDocs<T>[] Groups;

    /// <summary>
    /// How groups are sorted against each other
    /// </summary>
    public readonly SortField[] GroupSort;

    /// <summary>
    /// How docs are sorted within each group
    /// </summary>
    public readonly SortField[] WithinGroupSort;

    /// <summary>
    /// Highest score across all hits, or <c>Float.NaN</c> if scores were not computed.
    /// </summary>
    public readonly float MaxScore;

    public TopGroups(SortField[] groupSort, SortField[] withinGroupSort, int totalHitCount, int totalGroupedHitCount, GroupDocs<T>[] groups, float maxScore)
    {
        this.GroupSort = groupSort;
        this.WithinGroupSort = withinGroupSort;
        this.TotalHitCount = totalHitCount;
        this.TotalGroupedHitCount = totalGroupedHitCount;
        this.Groups = groups;
        this.TotalGroupCount = null;
        this.MaxScore = maxScore;
    }

    public TopGroups(TopGroups<T> oldTopGroups, int? totalGroupCount)
    {
        this.GroupSort = oldTopGroups.GroupSort;
        this.WithinGroupSort = oldTopGroups.WithinGroupSort;
        this.TotalHitCount = oldTopGroups.TotalHitCount;
        this.TotalGroupedHitCount = oldTopGroups.TotalGroupedHitCount;
        this.Groups = oldTopGroups.Groups;
        this.MaxScore = oldTopGroups.MaxScore;
        this.TotalGroupCount = totalGroupCount;
    }

    /// <summary>
    /// How the GroupDocs score (if any) should be merged.
    /// </summary>
    public enum ScoreMergeMode
    {
        /// <summary>
        /// Set score to Float.NaN
        /// </summary>
        None, /* Sum score across all shards for this group. */ Total, /* Avg score across all shards for this group. */ Avg,
    }

    /// <summary>
    /// If either value is NaN then return the other value, otherwise return the greater of the two
    /// values by calling Math.max.
    /// </summary>
    /// <param name="a">- one value</param>
    /// <param name="b">- another value</param>
    /// <returns>ignoring any NaN return the greater of a and b</returns>
    internal static float NonNANmax(float a, float b)
    {
        if (float.IsNaN(a))
            return b;
        if (float.IsNaN(b))
            return a;
        return Math.Max(a, b);
    }

    /// <summary>
    /// <para>
    /// Merges a list of TopGroups, for example obtained from the second-pass collector across multiple
    /// shards. Each TopGroups must have been sorted by the same groupSort and docSort, and the top
    /// groups passed to all second-pass collectors must be the same.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: We can't always compute an exact totalGroupCount. Documents belonging to a
    /// group may occur on more than one shard and thus the merged totalGroupCount can be higher than
    /// the actual totalGroupCount. In this case the totalGroupCount represents a upper bound. If the
    /// documents of one group do only reside in one shard then the totalGroupCount is exact.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: the topDocs in each GroupDocs is actually an instance of TopDocsAndShards
    /// </para>
    /// </summary>
    /// <param name="shardGroups">list of TopGroups to merge, one per shard; must all share the same group
    ///     sort, doc sort, and top groups.</param>
    /// <param name="groupSort">the <see cref="Sort"/> used to sort the groups across shards.</param>
    /// <param name="docSort">the <see cref="Sort"/> used to sort documents within each group.</param>
    /// <param name="docOffset">which document to start from within each group (for pagination).</param>
    /// <param name="docTopN">how many top documents to keep within each group.</param>
    /// <param name="scoreMergeMode">how to merge scores across shards; see <see cref="ScoreMergeMode"/>.</param>
    /// <returns>merged TopGroups instance, if there are no groups, returns a TopGroups with an empty
    ///     groups array.</returns>
    public static TopGroups<T> Merge(IList<TopGroups<T>> shardGroups, Sort groupSort, Sort docSort, int docOffset, int docTopN, ScoreMergeMode scoreMergeMode)
    {
        // System.out.println("TopGroups.merge");
        if (shardGroups.IsEmpty())
        {
            return new TopGroups<T>(groupSort.GetSort(), docSort.GetSort(), 0, 0, new GroupDocs<T>[0], float.NaN);
        }

        int totalHitCount = 0;
        int totalGroupedHitCount = 0;
        // Optionally merge the totalGroupCount.
        int? totalGroupCount = null;

        TopGroups<T> firstShardGroup = shardGroups.GetFirst();
        int numGroups = firstShardGroup.Groups.Length;
        foreach (TopGroups<T> shard in shardGroups)
        {
            if (numGroups != shard.Groups.Length)
            {
                throw new ArgumentException("number of groups differs across shards; you must pass same top groups to all shards' second-pass collector");
            }

            totalHitCount += shard.TotalHitCount;
            totalGroupedHitCount += shard.TotalGroupedHitCount;
            if (shard.TotalGroupCount != null)
            {
                if (totalGroupCount == null)
                {
                    totalGroupCount = 0;
                }

                totalGroupCount += shard.TotalGroupCount;
            }
        }

        GroupDocs<T>[] mergedGroupDocs = new GroupDocs<T>[numGroups];
        TopDocs[] shardTopDocs;
        bool sortByRelevance = docSort.Equals(Sort.Relevance);
        if (sortByRelevance)
        {
            shardTopDocs = new TopDocs[shardGroups.Count];
        }
        else
        {
            shardTopDocs = new TopFieldDocs[shardGroups.Count];
        }

        float totalMaxScore = float.NaN;

        for (int groupIDX = 0; groupIDX < numGroups; groupIDX++)
        {
            T groupValue = firstShardGroup.Groups[groupIDX].GroupValue;
            // System.out.println("  merge groupValue=" + groupValue + " sortValues=" +
            // Arrays.toString(shardGroups[0].groups[groupIDX].groupSortValues));
            float maxScore = float.NaN;
            int totalHits = 0;
            double scoreSum = 0.0;
            for (int shardIDX = 0; shardIDX < shardGroups.Count; shardIDX++)
            {
                // System.out.println("    shard=" + shardIDX);
                TopGroups<T> shard = shardGroups[shardIDX];
                GroupDocs<T> shardGroupDocs = shard.Groups[groupIDX];
                if (groupValue == null)
                {
                    if (shardGroupDocs.GroupValue != null)
                    {
                        throw new ArgumentException("group values differ across shards; you must pass same top groups to all shards' second-pass collector");
                    }
                }
                else if (!groupValue.Equals(shardGroupDocs.GroupValue))
                {
                    throw new ArgumentException("group values differ across shards; you must pass same top groups to all shards' second-pass collector");
                }

                /*
                for(ScoreDoc sd : shardGroupDocs.scoreDocs) {
                System.out.println("      doc=" + sd.doc);
                }
                */

                if (sortByRelevance)
                {
                    shardTopDocs[shardIDX] = new TopDocs(shardGroupDocs.TotalHits, shardGroupDocs.ScoreDocs);
                }
                else
                {
                    shardTopDocs[shardIDX] = new TopFieldDocs(shardGroupDocs.TotalHits, shardGroupDocs.ScoreDocs, docSort.GetSort());
                }

                for (int i = 0; i < shardTopDocs[shardIDX].ScoreDocs.Length; i++)
                {
                    shardTopDocs[shardIDX].ScoreDocs[i].ShardIndex = shardIDX;
                }

                if (!sortByRelevance)
                {
                    maxScore = NonNANmax(maxScore, shardGroupDocs.MaxScore);
                }

                if (Asserts.Enabled && !(shardGroupDocs.TotalHits.Relation == TotalHitsRelation.EqualTo))
                    throw new InvalidOperationException("shardGroupDocs.TotalHits.Relation==TotalHitsRelation.EqualTo");
                totalHits += (int)shardGroupDocs.TotalHits.Value;
                scoreSum += shardGroupDocs.Score;
            }

            TopDocs mergedTopDocs;
            if (sortByRelevance)
            {
                mergedTopDocs = TopDocs.Merge(docOffset + docTopN, shardTopDocs);
                // When sorting by relevance, the highest-scoring doc is first, so we can
                // derive maxScore directly instead of accumulating across shards.
                maxScore = mergedTopDocs.ScoreDocs.Length == 0 ? float.NaN : mergedTopDocs.ScoreDocs[0].Score;
            }
            else
            {
                mergedTopDocs = TopDocs.Merge(docSort, docOffset + docTopN, (TopFieldDocs[])shardTopDocs);
            }

            // Slice;
            ScoreDoc[] mergedScoreDocs;
            if (docOffset == 0)
            {
                mergedScoreDocs = mergedTopDocs.ScoreDocs;
            }
            else if (docOffset >= mergedTopDocs.ScoreDocs.Length)
            {
                mergedScoreDocs = new ScoreDoc[0];
            }
            else
            {
                mergedScoreDocs = ArrayUtil.CopyOfSubArray(mergedTopDocs.ScoreDocs, docOffset, mergedTopDocs.ScoreDocs.Length);
            }

            float groupScore;
            switch (scoreMergeMode)
            {
                case ScoreMergeMode.None:
                    groupScore = float.NaN;
                    break;
                case ScoreMergeMode.Avg:
                    if (totalHits > 0)
                    {
                        groupScore = (float)(scoreSum / totalHits);
                    }
                    else
                    {
                        groupScore = float.NaN;
                    }

                    break;
                case ScoreMergeMode.Total:
                    groupScore = (float)scoreSum;
                    break;
                default:
                    throw new ArgumentException("can't handle ScoreMergeMode " + scoreMergeMode);
            }

            // System.out.println("SHARDS=" + Arrays.toString(mergedTopDocs.shardIndex));
            mergedGroupDocs[groupIDX] = new GroupDocs<T>(groupScore, maxScore, new TotalHits(totalHits, TotalHitsRelation.EqualTo), mergedScoreDocs, groupValue, firstShardGroup.Groups[groupIDX].GroupSortValues);
            totalMaxScore = NonNANmax(totalMaxScore, maxScore);
        }

        if (totalGroupCount != null)
        {
            TopGroups<T> result = new TopGroups<T>(groupSort.GetSort(), docSort.GetSort(), totalHitCount, totalGroupedHitCount, mergedGroupDocs, totalMaxScore);
            return new TopGroups<T>(result, totalGroupCount);
        }
        else
        {
            return new TopGroups<T>(groupSort.GetSort(), docSort.GetSort(), totalHitCount, totalGroupedHitCount, mergedGroupDocs, totalMaxScore);
        }
    }

    private record MergedBlockGroup(object[] TopValues, int ShardIndex, int GroupIndex)
    {
    }

    private class GroupComparator : IComparer<MergedBlockGroup>
    {
        private readonly FieldComparator[] comparators;

        private readonly int[] reversed;
        public GroupComparator(Sort groupSort)
        {
            SortField[] sortFields = groupSort.GetSort();
            comparators = new FieldComparator[sortFields.Length];
            reversed = new int[sortFields.Length];
            for (int compIDX = 0; compIDX < sortFields.Length; compIDX++)
            {
                SortField sortField = sortFields[compIDX];
                comparators[compIDX] = sortField.GetComparator(1, Pruning.None);
                reversed[compIDX] = sortField.Reverse ? -1 : 1;
            }
        }

        public virtual int Compare(MergedBlockGroup group, MergedBlockGroup other)
        {
            if (group == other)
            {
                return 0;
            }

            object[] groupValues = group.TopValues;
            object[] otherValues = other.TopValues;
            for (int compIDX = 0; compIDX < comparators.Length; compIDX++)
            {
                int c = reversed[compIDX] * comparators[compIDX].CompareValues(groupValues[compIDX], otherValues[compIDX]);
                if (c != 0)
                {
                    return c;
                }
            }

            if (Asserts.Enabled && !(group.ShardIndex != other.ShardIndex))
                throw new InvalidOperationException("group.ShardIndex!=other.ShardIndex");
            return group.ShardIndex - other.ShardIndex;
        }
    }

    /// <summary>
    /// Merge TopGroups that are partitioned into blocks per shard. This method assumes that within
    /// each shard, the groups are sorted according to the groupSort.
    /// </summary>
    /// <param name="shardGroups">list of TopGroups, one per shard.</param>
    /// <param name="groupSort">The <see cref="Sort"/> used to sort the groups. The top sorted document within each
    ///     group according to groupSort, determines how that group sorts against other groups. This
    ///     must be non-null, ie, if you want to groupSort by relevance use Sort.RELEVANCE.</param>
    /// <param name="groupOffset">Which group to start from.</param>
    /// <param name="topNGroups">How many top groups to keep.</param>
    /// <param name="docSort">The sort to use within each group</param>
    /// <returns>TopGroups instance; if there are no groups, returns a TopGroups with an empty groups
    ///     array.</returns>
    public static TopGroups<T> MergeBlockGroups(IList<TopGroups<T>> shardGroups, Sort groupSort, int groupOffset, int topNGroups, Sort docSort)
    {
        if (shardGroups.IsEmpty())
        {
            return new TopGroups<T>(groupSort.GetSort(), docSort.GetSort(), 0, 0, new GroupDocs<T>[0], float.NaN);
        }

        int? totalGroupCount = null;
        int totalHitCount = 0;
        int totalGroupedHitCount = 0;
        foreach (TopGroups<T> sg in shardGroups)
        {
            totalHitCount += sg.TotalHitCount;
            if (sg.TotalGroupCount != null)
            {
                if (totalGroupCount == null)
                {
                    totalGroupCount = 0;
                }

                totalGroupCount += sg.TotalGroupCount;
            }
        }

        // k-way merge
        GroupComparator groupComp = new GroupComparator(groupSort);
        TreeSet<MergedBlockGroup> queue = new TreeSet<MergedBlockGroup>(groupComp);

        float totalMaxScore = float.NaN;
        bool groupSortByRelevance = groupSort.Equals(Sort.Relevance);
        // init queue
        for (int idx = 0; idx < shardGroups.Count; idx++)
        {
            TopGroups<T> topGroups = shardGroups[idx];
            if (topGroups.Groups.Length == 0)
            {
                continue;
            }

            if (!groupSortByRelevance)
            {
                totalMaxScore = NonNANmax(totalMaxScore, topGroups.MaxScore);
            }

            GroupDocs<T> firstGroupDocs = topGroups.Groups[0];
            queue.Add(new MergedBlockGroup(firstGroupDocs.GroupSortValues, idx, 0));
        }

        if (groupSortByRelevance && !queue.IsEmpty)
        {
            totalMaxScore = shardGroups[queue.First().ShardIndex].MaxScore;
        }

        IList<GroupDocs<T>> groupDocsList = new List<GroupDocs<T>>();
        int count = 0;
        while (!queue.IsEmpty)
        {
            MergedBlockGroup mergedBlockGroup = queue.PollFirst();
            TopGroups<T> shardGroup = shardGroups[mergedBlockGroup.ShardIndex];

            int currentGroupIndex = mergedBlockGroup.GroupIndex;
            GroupDocs<T> currentGroupDocs = shardGroup.Groups[currentGroupIndex];
            if (count++ >= groupOffset)
            {
                groupDocsList.Add(currentGroupDocs);
                totalGroupedHitCount += (int)currentGroupDocs.TotalHits.Value;
                if (groupDocsList.Count == topNGroups)
                {
                    break;
                }
            }

            int nextGroupIndex = currentGroupIndex + 1;
            if (nextGroupIndex < shardGroup.Groups.Length)
            {
                GroupDocs<T> nextGroupDocs = shardGroup.Groups[nextGroupIndex];
                queue.Add(new MergedBlockGroup(nextGroupDocs.GroupSortValues, mergedBlockGroup.ShardIndex, nextGroupIndex));
            }
        }

        GroupDocs<T>[] groupDocs = groupDocsList.ToArray();

        return new TopGroups<T>(new TopGroups<T>(groupSort.GetSort(), docSort.GetSort(), totalHitCount, totalGroupedHitCount, groupDocs, totalMaxScore), totalGroupCount);
    }
}
