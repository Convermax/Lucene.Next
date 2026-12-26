using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Grouping;

/// <summary>
/// <para>
/// FirstPassGroupingCollector is the first of two passes necessary to collect grouped hits. This
/// pass gathers the top N sorted groups. Groups are defined by a <see cref="GroupSelector"/>
/// </para>
/// <para>
/// See <see cref="Lucene.Search.Grouping"/> for more details including a full code example.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FirstPassGroupingCollector<T> : SimpleCollector
{
    private readonly GroupSelector<T> groupSelector;
    private readonly bool ignoreDocsWithoutGroupField;

    private readonly FieldComparator[] comparators;
    private readonly ILeafFieldComparator[] leafComparators;
    private readonly int[] reversed;
    private readonly int topNGroups;
    private readonly bool needsScores;
    private readonly Dictionary<NullableKey<T>, CollectedSearchGroup<T>> groupMap;
    private readonly int compIDXEnd;

    // Set once we reach topNGroups unique groups:
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    protected TreeSet<CollectedSearchGroup<T>> orderedGroups;
    // the groups in groupMap whose selector numbers them, by their number
    private CollectedSearchGroup<T>[] groupsByNumber = [];

    private int docBase;
    private int spareSlot;

    /// <summary>
    /// Create the first pass collector.
    /// </summary>
    /// <param name="groupSelector">a GroupSelector used to defined groups</param>
    /// <param name="groupSort">The <see cref="Sort"/> used to sort the groups. The top sorted document within each
    ///     group according to groupSort, determines how that group sorts against other groups. This
    ///     must be non-null, ie, if you want to groupSort by relevance use Sort.RELEVANCE.</param>
    /// <param name="topNGroups">How many top groups to keep.</param>
    public FirstPassGroupingCollector(GroupSelector<T> groupSelector, Sort groupSort, int topNGroups) : this(groupSelector, groupSort, topNGroups, false)
    {
    }

    /// <summary>
    /// Create the first pass collector with ignoreDocsWithoutGroupField
    /// </summary>
    /// <param name="groupSelector">a GroupSelector used to defined groups</param>
    /// <param name="groupSort">The <see cref="Sort"/> used to sort the groups. The top sorted document within each
    ///     group according to groupSort, determines how that group sorts against other groups. This
    ///     must be non-null, ie, if you want to groupSort by relevance use Sort.RELEVANCE.</param>
    /// <param name="topNGroups">How many top groups to keep.</param>
    /// <param name="ignoreDocsWithoutGroupField">if true, ignore documents that don't have the group field
    ///     instead of putting them in a null group</param>
    public FirstPassGroupingCollector(GroupSelector<T> groupSelector, Sort groupSort, int topNGroups, bool ignoreDocsWithoutGroupField)
    {
        this.groupSelector = groupSelector;
        this.ignoreDocsWithoutGroupField = ignoreDocsWithoutGroupField;
        if (topNGroups < 1)
        {
            throw new ArgumentException("topNGroups must be >= 1 (got " + topNGroups + ")");
        }

        // TODO: allow null groupSort to mean "by relevance",
        // and specialize it?
        this.topNGroups = topNGroups;
        this.needsScores = groupSort.NeedsScores;
        SortField[] sortFields = groupSort.GetSort();
        comparators = new FieldComparator[sortFields.Length];
        leafComparators = new ILeafFieldComparator[sortFields.Length];
        compIDXEnd = comparators.Length - 1;
        reversed = new int[sortFields.Length];
        for (int i = 0; i < sortFields.Length; i++)
        {
            SortField sortField = sortFields[i];

            // use topNGroups + 1 so we have a spare slot to use for comparing (tracked by
            // this.spareSlot):
            comparators[i] = sortField.GetComparator(topNGroups + 1, Pruning.None);
            reversed[i] = sortField.Reverse ? -1 : 1;
        }

        spareSlot = topNGroups;
        groupMap = new Dictionary<NullableKey<T>, CollectedSearchGroup<T>>(topNGroups);
    }

    public override ScoreMode ScoreMode => needsScores ? ScoreMode.Complete : ScoreMode.CompleteNoScores;

    /// <summary>
    /// Returns top groups, starting from offset. This may return null, if no groups were collected, or
    /// if the number of unique groups collected is &lt;= offset.
    /// </summary>
    /// <param name="groupOffset">The offset in the collected groups</param>
    /// <returns>top groups, starting from offset</returns>
    public virtual ICollection<SearchGroup<T>> GetTopGroups(int groupOffset)
    {
        // System.out.println("FP.getTopGroups groupOffset=" + groupOffset + " fillFields=" + fillFields
        // + " groupMap.size()=" + groupMap.size());
        if (groupOffset < 0)
        {
            throw new ArgumentException("groupOffset must be >= 0 (got " + groupOffset + ")");
        }

        if (groupMap.Count <= groupOffset)
        {
            return null;
        }

        if (orderedGroups == null)
        {
            BuildSortedSet();
        }

        ICollection<SearchGroup<T>> result = new List<SearchGroup<T>>(orderedGroups.Count - groupOffset);
        int upto = 0;
        int sortFieldCount = comparators.Length;
        foreach (CollectedSearchGroup<T> group in orderedGroups)
        {
            if (upto++ < groupOffset)
            {
                continue;
            }
            // System.out.println("  group=" + (group.groupValue == null ? "null" :
            // group.groupValue.toString()));
            SearchGroup<T> searchGroup = new SearchGroup<T>();
            searchGroup.GroupValue = group.GroupValue;
            searchGroup.SortValues = new object[sortFieldCount];
            for (int sortFieldIDX = 0; sortFieldIDX < sortFieldCount; sortFieldIDX++)
            {
                searchGroup.SortValues[sortFieldIDX] = comparators[sortFieldIDX].GetObjectValue(group.comparatorSlot);
            }

            result.Add(searchGroup);
        }
        // System.out.println("  return " + result.size() + " groups");
        return result;
    }

    public override void SetScorer(Scorable scorer)
    {
        groupSelector.SetScorer(scorer);
        foreach (ILeafFieldComparator comparator in leafComparators)
        {
            comparator.SetScorer(scorer);
        }
    }

    private bool IsCompetitive(int doc)
    {
        // If orderedGroups != null we already have collected N groups and
        // can short circuit by comparing this document to the bottom group,
        // without having to find what group this document belongs to.

        // Even if this document belongs to a group in the top N, we'll know that
        // we don't have to update that group.

        // Downside: if the number of unique groups is very low, this is
        // wasted effort as we will most likely be updating an existing group.
        if (orderedGroups != null)
        {
            for (int compIDX = 0; ; compIDX++)
            {
                int c = reversed[compIDX] * leafComparators[compIDX].CompareBottom(doc);
                if (c < 0)
                {
                    // Definitely not competitive. So don't even bother to continue
                    return false;
                }
                else if (c > 0)
                {
                    // Definitely competitive.
                    break;
                }
                else if (compIDX == compIDXEnd)
                {
                    // Here c=0. If we're at the last comparator, this doc is not
                    // competitive, since docs are visited in doc Id order, which means
                    // this doc cannot compete with any other document in the queue.
                    return false;
                }
            }
        }

        return true;
    }

    public override void Collect(int doc)
    {
        if (IsCompetitive(doc) == false)
        {
            return;
        }

        GroupSelector<T>.State state = groupSelector.AdvanceTo(doc);

        // Skip documents without group field if option is enabled
        if (ignoreDocsWithoutGroupField && state == GroupSelector<T>.State.Skip)
        {
            return;
        }

        int number = groupSelector.CurrentNumber;
        CollectedSearchGroup<T> group;
        if (number < 0)
        {
            groupMap.TryGetValue(groupSelector.CurrentValue(), out group);
        }
        else
        {
            group = number < groupsByNumber.Length ? groupsByNumber[number] : null;
        }

        if (group == null)
        {
            CollectNewGroup(doc);
        }
        else
        {
            CollectExistingGroup(doc, group);
        }
    }

    private void CollectNewGroup(int doc)
    {
        // First time we are seeing this group, or, we've seen
        // it before but it fell out of the top N and is now
        // coming back
        if (IsGroupMapFull == false)
        {
            // Still in startup transient: we have not
            // seen enough unique groups to start pruning them;
            // just keep collecting them

            // Add a new CollectedSearchGroup:
            CollectedSearchGroup<T> sg = new CollectedSearchGroup<T>();
            sg.GroupValue = groupSelector.CopyValue();
            sg.comparatorSlot = groupMap.Count;
            sg.topDoc = docBase + doc;
            foreach (ILeafFieldComparator fc in leafComparators)
            {
                fc.Copy(sg.comparatorSlot, doc);
            }

            AddGroup(sg);

            if (IsGroupMapFull == true)
            {
                // End of startup transient: we now have max
                // number of groups; from here on we will drop
                // bottom group when we insert new one:
                BuildSortedSet();
                int lastComparatorSlot = orderedGroups.Last().comparatorSlot;
                foreach (ILeafFieldComparator fc in leafComparators)
                {
                    fc.SetBottom(lastComparatorSlot);
                }
            }
        }
        else
        {
            // We already tested that the document is competitive, so replace
            // the bottom group with this new group.
            CollectedSearchGroup<T> bottomGroup = orderedGroups.PollLast();
            if (Asserts.Enabled && !(orderedGroups.Count == topNGroups - 1))
                throw new InvalidOperationException("orderedGroups.Count==topNGroups-1");

            groupMap.Remove(bottomGroup.GroupValue);
            if (bottomGroup.number >= 0)
            {
                groupsByNumber[bottomGroup.number] = null;
            }

            // reuse the removed CollectedSearchGroup
            bottomGroup.GroupValue = groupSelector.CopyValue();
            bottomGroup.topDoc = docBase + doc;

            foreach (ILeafFieldComparator fc in leafComparators)
            {
                fc.Copy(bottomGroup.comparatorSlot, doc);
            }

            AddGroup(bottomGroup);
            orderedGroups.Add(bottomGroup);
            if (Asserts.Enabled && !(orderedGroups.Count == topNGroups))
                throw new InvalidOperationException("orderedGroups.Count==topNGroups");
            int lastComparatorSlot = orderedGroups.Last().comparatorSlot;
            foreach (ILeafFieldComparator fc in leafComparators)
            {
                fc.SetBottom(lastComparatorSlot);
            }
        }
    }

    private void AddGroup(CollectedSearchGroup<T> group)
    {
        groupMap[group.GroupValue] = group;
        group.number = groupSelector.CurrentNumber;
        if (group.number >= 0)
        {
            groupsByNumber = ArrayUtil.Grow(groupsByNumber, group.number + 1);
            groupsByNumber[group.number] = group;
        }
    }

    private void CollectExistingGroup(int doc, CollectedSearchGroup<T> group)
    {
        // Update existing group:
        for (int compIDX = 0; ; compIDX++)
        {
            leafComparators[compIDX].Copy(spareSlot, doc);
            int c = reversed[compIDX] * comparators[compIDX].Compare(group.comparatorSlot, spareSlot);
            if (c < 0)
            {
                // Definitely not competitive.
                return;
            }
            else if (c > 0)
            {
                // Definitely competitive; set remaining comparators:
                for (int compIDX2 = compIDX + 1; compIDX2 < comparators.Length; compIDX2++)
                {
                    leafComparators[compIDX2].Copy(spareSlot, doc);
                }

                break;
            }
            else if (compIDX == compIDXEnd)
            {
                // Here c=0. If we're at the last comparator, this doc is not
                // competitive, since docs are visited in doc Id order, which means
                // this doc cannot compete with any other document in the queue.
                return;
            }
        }

        CollectedSearchGroup<T> prevLast;
        bool skipHeavyOps = false;

        if (orderedGroups != null)
        {
            prevLast = orderedGroups.Last();

            // Skip remove/add for first group
            if (group == orderedGroups.First())
            {
                skipHeavyOps = true;
            }
            else
            {
                orderedGroups.Remove(group);
                if (Asserts.Enabled && !(orderedGroups.Count == topNGroups - 1))
                    throw new InvalidOperationException("orderedGroups.Count==topNGroups-1");
            }
        }
        else
        {
            prevLast = null;
        }

        group.topDoc = docBase + doc;

        // Swap slots
        int tmp = spareSlot;
        spareSlot = group.comparatorSlot;
        group.comparatorSlot = tmp;

        // Re-add only if we removed it
        if (orderedGroups != null)
        {
            if (!skipHeavyOps)
            {
                orderedGroups.Add(group);
            }

            if (Asserts.Enabled && !(orderedGroups.Count == topNGroups))
                throw new InvalidOperationException("orderedGroups.Count==topNGroups");
            CollectedSearchGroup<T> newLast = orderedGroups.Last();
            // If we changed the value of the last group, or changed which group was last, then update
            // bottom:
            if (group == newLast || prevLast != newLast)
            {
                foreach (ILeafFieldComparator fc in leafComparators)
                {
                    fc.SetBottom(newLast.comparatorSlot);
                }
            }
        }
    }

    private void BuildSortedSet()
    {
        IComparer<CollectedSearchGroup<T>> comparator = new AnonymousComparator(this);

        orderedGroups = new TreeSet<CollectedSearchGroup<T>>(comparator);
        orderedGroups.AddAll(groupMap.Values());
        if (Asserts.Enabled && !(orderedGroups.Count > 0))
            throw new InvalidOperationException("orderedGroups.Count>0");
    }

    private sealed class AnonymousComparator(FirstPassGroupingCollector<T> pclass) : IComparer<CollectedSearchGroup<T>>
    {
        public int Compare(CollectedSearchGroup<T> o1, CollectedSearchGroup<T> o2)
        {
            for (int compIDX = 0; ; compIDX++)
            {
                FieldComparator fc = pclass.comparators[compIDX];
                int c = pclass.reversed[compIDX] * fc.Compare(o1.comparatorSlot, o2.comparatorSlot);
                if (c != 0)
                {
                    return c;
                }
                else if (compIDX == pclass.compIDXEnd)
                {
                    return o1.topDoc - o2.topDoc;
                }
            }
        }
    }

    protected override void DoSetNextReader(LeafReaderContext readerContext)
    {
        docBase = readerContext.DocBase;
        for (int i = 0; i < comparators.Length; i++)
        {
            leafComparators[i] = comparators[i].GetLeafComparator(readerContext);
        }

        groupSelector.SetNextReader(readerContext);
    }

    /// <returns>the GroupSelector used for this Collector</returns>
    public virtual GroupSelector<T> GroupSelector => groupSelector;

    private bool IsGroupMapFull => groupMap.Count >= topNGroups;
}
