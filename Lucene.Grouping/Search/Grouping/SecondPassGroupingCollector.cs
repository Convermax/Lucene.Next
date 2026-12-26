using Lucene.Index;

namespace Lucene.Search.Grouping;

/// <summary>
/// SecondPassGroupingCollector runs over an already collected set of groups, further applying a
/// <see cref="GroupReducer{T}"/> to each group
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="TopGroupsCollector{T}"/>
/// <seealso cref="DistinctValuesCollector{T, R}"/>
public class SecondPassGroupingCollector<T> : SimpleCollector
{
    protected readonly GroupSelector<T> groupSelector;
    protected readonly ICollection<SearchGroup<T>> groups;
    protected readonly GroupReducer<T> groupReducer;

    protected int totalHitCount;
    protected int totalGroupedHitCount;

    /// <summary>
    /// Create a new SecondPassGroupingCollector
    /// </summary>
    /// <param name="groupSelector">the GroupSelector that defines groups for this search</param>
    /// <param name="groups">the groups to collect documents for</param>
    /// <param name="reducer">the reducer to apply to each group</param>
    public SecondPassGroupingCollector(GroupSelector<T> groupSelector, ICollection<SearchGroup<T>> groups, GroupReducer<T> reducer)
    {
        // System.out.println("SP init");
        if (groups.IsEmpty())
        {
            throw new ArgumentException("no groups to collect (groups is empty)");
        }

        this.groupSelector = Objects.RequireNonNull(groupSelector);
        this.groupSelector.SetGroups(groups);

        this.groups = Objects.RequireNonNull(groups);
        this.groupReducer = reducer;
        reducer.SetGroups(groups);
    }

    /// <returns>the GroupSelector used in this collector</returns>
    public virtual GroupSelector<T> GroupSelector => groupSelector;

    public override ScoreMode ScoreMode => groupReducer.NeedsScores() ? ScoreMode.Complete : ScoreMode.CompleteNoScores;

    public override void SetScorer(Scorable scorer)
    {
        groupSelector.SetScorer(scorer);
        groupReducer.SetScorer(scorer);
    }

    public override void Collect(int doc)
    {
        totalHitCount++;
        if (groupSelector.AdvanceTo(doc) == GroupSelector<T>.State.Skip)
        {
            return;
        }

        totalGroupedHitCount++;
        int number = groupSelector.CurrentNumber;
        if (number < 0 || groupReducer.CollectNumbered(number, doc) == false)
        {
            groupReducer.Collect(groupSelector.CurrentValue(), doc);
        }
    }

    protected override void DoSetNextReader(LeafReaderContext readerContext)
    {
        groupReducer.SetNextReader(readerContext);
        groupSelector.SetNextReader(readerContext);
    }
}
