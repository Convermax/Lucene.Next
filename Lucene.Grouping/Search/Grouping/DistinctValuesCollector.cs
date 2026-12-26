using Lucene.Index;

namespace Lucene.Search.Grouping;

/// <summary>
/// A second pass grouping collector that keeps track of distinct values for a specified field for
/// the top N group.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DistinctValuesCollector<T, R> : SecondPassGroupingCollector<T>
{
    /// <summary>
    /// Create a DistinctValuesCollector
    /// </summary>
    /// <param name="groupSelector">the group selector to determine the top-level groups</param>
    /// <param name="groups">the top-level groups to collect for</param>
    /// <param name="valueSelector">a group selector to determine which values to collect per-group</param>
    public DistinctValuesCollector(GroupSelector<T> groupSelector, ICollection<SearchGroup<T>> groups, GroupSelector<R> valueSelector) : base(groupSelector, groups, new DistinctValuesReducer(valueSelector))
    {
    }

    private class ValuesCollector : SimpleCollector
    {
        internal readonly GroupSelector<R> valueSelector;
        internal readonly HashSet<R> values = new HashSet<R>();

        internal ValuesCollector(GroupSelector<R> valueSelector)
        {
            this.valueSelector = valueSelector;
        }

        public override void Collect(int doc)
        {
            if (valueSelector.AdvanceTo(doc) == GroupSelector<R>.State.Accept)
            {
                R value = valueSelector.CurrentValue();
                if (values.Contains(value) == false)
                    values.Add(valueSelector.CopyValue());
            }
            else
            {
                if (values.Contains(default) == false)
                    values.Add(default);
            }
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            valueSelector.SetNextReader(context);
        }

        public override ScoreMode ScoreMode => ScoreMode.CompleteNoScores;
    }

    private class DistinctValuesReducer : GroupReducer<T, ValuesCollector>
    {
        internal readonly GroupSelector<R> valueSelector;

        internal DistinctValuesReducer(GroupSelector<R> valueSelector)
        {
            this.valueSelector = valueSelector;
        }

        public override bool NeedsScores()
        {
            return false;
        }

        protected override ValuesCollector NewCollector()
        {
            return new ValuesCollector(valueSelector);
        }
    }

    /// <summary>
    /// Returns all unique values for each top N group.
    /// </summary>
    /// <returns>all unique values for each top N group</returns>
    public virtual IList<GroupCount> Groups
    {
        get
        {
            IList<GroupCount> counts = new List<GroupCount>();
            foreach (SearchGroup<T> group in groups)
            {
                ValuesCollector vc = ((DistinctValuesReducer)groupReducer).GetCollector(group.GroupValue);
                counts.Add(new GroupCount(group.GroupValue, vc.values));
            }

            return counts;
        }
    }

    /// <summary>
    /// Returned by <see cref="Groups"/>, representing the value and set of
    /// distinct values for the group.
    /// </summary>
    public class GroupCount
    {
        public readonly T GroupValue;
        public readonly HashSet<R> UniqueValues;

        public GroupCount(T groupValue, HashSet<R> values)
        {
            this.GroupValue = groupValue;
            this.UniqueValues = values;
        }
    }
}
