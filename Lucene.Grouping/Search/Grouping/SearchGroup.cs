namespace Lucene.Search.Grouping;

/// <summary>
/// Represents a group that is found during the first pass search.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SearchGroup<T>
{
    /// <summary>
    /// The value that defines this group
    /// </summary>
    public T GroupValue;

    /// <summary>
    /// The sort values used during sorting. These are the groupSort field values of the highest rank
    /// document (by the groupSort) within the group. Can be <c>null</c> if <c>fillFields=false</c> had been passed to <see cref="FirstPassGroupingCollector{T}.GetTopGroups(int)"/>
    /// </summary>
    public object[] SortValues;

    public override string ToString()
    {
        return ("SearchGroup(groupValue=" + JavaText.Format(GroupValue) + " sortValues=" + Arrays.ToString(SortValues) + ")");
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;

        return Objects.Equals(GroupValue, ((SearchGroup<T>)o).GroupValue);
    }

    public override int GetHashCode()
    {
        return GroupValue != null ? GroupValue.GetHashCode() : 0;
    }

    private class ShardIter
    {
        public readonly IEnumerator<SearchGroup<T>> Iter;
        public readonly int ShardIndex;

        public ShardIter(ICollection<SearchGroup<T>> shard, int shardIndex)
        {
            this.ShardIndex = shardIndex;
            Iter = shard.GetEnumerator();
            if (!Iter.MoveNext())
                throw new InvalidOperationException("Iter.MoveNext()");
            hasNext = true;
        }

        private bool hasNext;

        public virtual bool HasNext() => hasNext;

        public virtual SearchGroup<T> Next()
        {
            if (Asserts.Enabled && !hasNext)
                throw new InvalidOperationException("hasNext");
            SearchGroup<T> group = Iter.Current;
            hasNext = Iter.MoveNext();
            if (group.SortValues == null)
            {
                throw new ArgumentException("group.SortValues is null; you must pass fillFields=true to the first pass collector");
            }

            return group;
        }

        public override string ToString()
        {
            return "ShardIter(shard=" + ShardIndex + ")";
        }
    }

    // Holds all shards currently on the same group
    private class MergedGroup
    {
        // groupValue may be null!
        public readonly T GroupValue;

        public object[] TopValues;
        public readonly IList<ShardIter> Shards = new List<ShardIter>();
        public int MinShardIndex;
        public bool Processed;
        public bool InQueue;

        public MergedGroup(T groupValue)
        {
            this.GroupValue = groupValue;
        }

        // Only for assert
        private bool NeverEquals(object _other)
        {
            if (_other is MergedGroup other)
            {
                if (GroupValue == null)
                {
                    if (Asserts.Enabled && !(other.GroupValue != null))
                        throw new InvalidOperationException("other.GroupValue!=null");
                }
                else
                {
                    if (Asserts.Enabled && !(!GroupValue.Equals(other.GroupValue)))
                        throw new InvalidOperationException("!GroupValue.Equals(other.GroupValue)");
                }
            }

            return true;
        }

        public override bool Equals(object _other)
        {
            // We never have another MergedGroup instance with
            // same groupValue
            if (Asserts.Enabled && !NeverEquals(_other))
                throw new InvalidOperationException("NeverEquals(_other)");

            return _other is MergedGroup other && Objects.Equals(GroupValue, other.GroupValue);
        }

        public override int GetHashCode()
        {
            if (GroupValue == null)
            {
                return 0;
            }
            else
            {
                return GroupValue.GetHashCode();
            }
        }
    }

    private class GroupComparator : IComparer<MergedGroup>
    {
        public readonly FieldComparator[] comparators;

        public readonly int[] Reversed;
        public GroupComparator(Sort groupSort)
        {
            SortField[] sortFields = groupSort.GetSort();
            comparators = new FieldComparator[sortFields.Length];
            Reversed = new int[sortFields.Length];
            for (int compIDX = 0; compIDX < sortFields.Length; compIDX++)
            {
                SortField sortField = sortFields[compIDX];
                comparators[compIDX] = sortField.GetComparator(1, Pruning.None);
                Reversed[compIDX] = sortField.Reverse ? -1 : 1;
            }
        }

        public virtual int Compare(MergedGroup group, MergedGroup other)
        {
            if (group == other)
            {
                return 0;
            }
            // System.out.println("compare group=" + group + " other=" + other);
            object[] groupValues = group.TopValues;
            object[] otherValues = other.TopValues;
            // System.out.println("  groupValues=" + groupValues + " otherValues=" + otherValues);
            for (int compIDX = 0; compIDX < comparators.Length; compIDX++)
            {
                int c = Reversed[compIDX] * comparators[compIDX].CompareValues(groupValues[compIDX], otherValues[compIDX]);
                if (c != 0)
                {
                    return c;
                }
            }

            // Tie break by min shard index:
            if (Asserts.Enabled && !(group.MinShardIndex != other.MinShardIndex))
                throw new InvalidOperationException("group.MinShardIndex!=other.MinShardIndex");
            return group.MinShardIndex - other.MinShardIndex;
        }
    }

    private class GroupMerger
    {
        private readonly GroupComparator groupComp;
        private readonly TreeSet<MergedGroup> queue;
        private readonly Dictionary<NullableKey<T>, MergedGroup> groupsSeen;

        public GroupMerger(Sort groupSort)
        {
            groupComp = new GroupComparator(groupSort);
            queue = new TreeSet<MergedGroup>(groupComp);
            groupsSeen = new Dictionary<NullableKey<T>, MergedGroup>();
        }

        private void UpdateNextGroup(int topN, ShardIter shard)
        {
            while (shard.HasNext())
            {
                SearchGroup<T> group = shard.Next();
                groupsSeen.TryGetValue(group.GroupValue, out MergedGroup mergedGroup);
                bool isNew = mergedGroup == null;
                // System.out.println("    next group=" + (group.groupValue == null ? "null" : ((BytesRef)
                // group.groupValue).utf8ToString()) + " sort=" + Arrays.toString(group.sortValues));
                if (isNew)
                {
                    // Start a new group:
                    // System.out.println("      new");
                    mergedGroup = new MergedGroup(group.GroupValue);
                    mergedGroup.MinShardIndex = shard.ShardIndex;
                    if (Asserts.Enabled && !(group.SortValues != null))
                        throw new InvalidOperationException("group.SortValues!=null");
                    mergedGroup.TopValues = group.SortValues;
                    groupsSeen[group.GroupValue] = mergedGroup;
                    mergedGroup.InQueue = true;
                    queue.Add(mergedGroup);
                }
                else if (mergedGroup.Processed)
                {
                    // This shard produced a group that we already
                    // processed; move on to next group...
                    continue;
                }
                else
                {
                    // System.out.println("      old");
                    bool competes = false;
                    for (int compIDX = 0; compIDX < groupComp.comparators.Length; compIDX++)
                    {
                        int cmp = groupComp.Reversed[compIDX] * groupComp.comparators[compIDX].CompareValues(group.SortValues[compIDX], mergedGroup.TopValues[compIDX]);
                        if (cmp < 0)
                        {
                            // Definitely competes
                            competes = true;
                            break;
                        }
                        else if (cmp > 0)
                        {
                            // Definitely does not compete
                            break;
                        }
                        else if (compIDX == groupComp.comparators.Length - 1)
                        {
                            if (shard.ShardIndex < mergedGroup.MinShardIndex)
                            {
                                competes = true;
                            }
                        }
                    }

                    // System.out.println("      competes=" + competes);
                    if (competes)
                    {
                        // Group's sort changed -- remove & re-insert, update first group in place for
                        // efficiency
                        bool skipHeavyOps = queue.First() == mergedGroup;
                        if (mergedGroup.InQueue && !skipHeavyOps)
                        {
                            queue.Remove(mergedGroup);
                        }

                        mergedGroup.TopValues = group.SortValues;
                        mergedGroup.MinShardIndex = shard.ShardIndex;
                        if (!skipHeavyOps)
                        {
                            queue.Add(mergedGroup);
                        }

                        mergedGroup.InQueue = true;
                    }
                }

                mergedGroup.Shards.Add(shard);
                break;
            }

            // Prune un-competitive groups:
            while (queue.Count > topN)
            {
                MergedGroup group = queue.PollLast();
                // System.out.println("PRUNE: " + group);
                group.InQueue = false;
            }
        }

        public virtual ICollection<SearchGroup<T>> Merge(IList<ICollection<SearchGroup<T>>> shards, int offset, int topN)
        {
            int maxQueueSize = offset + topN;

            // System.out.println("merge");
            // Init queue:
            for (int shardIDX = 0; shardIDX < shards.Count; shardIDX++)
            {
                ICollection<SearchGroup<T>> shard = shards[shardIDX];
                if (!shard.IsEmpty())
                {
                    // System.out.println("  insert shard=" + shardIDX);
                    UpdateNextGroup(maxQueueSize, new ShardIter(shard, shardIDX));
                }
            }

            // Pull merged topN groups:
            IList<SearchGroup<T>> newTopGroups = new List<SearchGroup<T>>(topN);

            int count = 0;

            while (!queue.IsEmpty)
            {
                MergedGroup group = queue.PollFirst();
                group.Processed = true;
                // System.out.println("  pop: shards=" + group.shards + " group=" + (group.groupValue ==
                // null ? "null" : (((BytesRef) group.groupValue).utf8ToString())) + " sortValues=" +
                // Arrays.toString(group.topValues));
                if (count++ >= offset)
                {
                    SearchGroup<T> newGroup = new SearchGroup<T>();
                    newGroup.GroupValue = group.GroupValue;
                    newGroup.SortValues = group.TopValues;
                    newTopGroups.Add(newGroup);
                    if (newTopGroups.Count == topN)
                    {
                        break;
                    }
                    // } else {
                    // System.out.println("    skip < offset");
                }

                // Advance all iters in this group:
                foreach (ShardIter shardIter in group.Shards)
                {
                    UpdateNextGroup(maxQueueSize, shardIter);
                }
            }

            return newTopGroups;
        }
    }

    /// <summary>
    /// Merges multiple collections of top groups, for example obtained from separate index shards. The
    /// provided groupSort must match how the groups were sorted, and the provided SearchGroups must
    /// have been computed with fillFields=true passed to <see cref="FirstPassGroupingCollector{T}.GetTopGroups"/>.
    /// </summary>
    public static ICollection<SearchGroup<T>> Merge(IList<ICollection<SearchGroup<T>>> topGroups, int offset, int topN, Sort groupSort)
    {
        return new GroupMerger(groupSort).Merge(topGroups, offset, topN);
    }
}
