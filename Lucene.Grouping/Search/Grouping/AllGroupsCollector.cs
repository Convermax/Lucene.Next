using Lucene.Index;

namespace Lucene.Search.Grouping;

/// <summary>
/// A collector that collects all groups that match the query. Only the group value is collected, and
/// the order is undefined. This collector does not determine the most relevant document of a group.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class AllGroupsCollector<T> : SimpleCollector
{
    private readonly GroupSelector<T> groupSelector;

    private readonly HashSet<T> groups = new HashSet<T>();

    /// <summary>
    /// Create a new AllGroupsCollector
    /// </summary>
    /// <param name="groupSelector">the GroupSelector to determine groups</param>
    public AllGroupsCollector(GroupSelector<T> groupSelector)
    {
        this.groupSelector = groupSelector;
    }

    /// <summary>
    /// Returns the total number of groups for the executed search. This is a convenience method. The
    /// following code snippet has the same effect:
    ///
    /// <code>
    /// getGroups().size()
    /// </code>
    /// </summary>
    /// <returns>The total number of groups for the executed search</returns>
    public virtual int GroupCount => Groups.Count;

    /// <summary>
    /// <para>
    /// Returns the group values
    /// </para>
    /// <para>
    /// This is an unordered collections of group values.
    /// </para>
    /// </summary>
    /// <returns>the group values</returns>
    public virtual ICollection<T> Groups => groups;

    public override void SetScorer(Scorable scorer)
    {
        groupSelector.SetScorer(scorer);
    }

    protected override void DoSetNextReader(LeafReaderContext context)
    {
        groupSelector.SetNextReader(context);
    }

    public override void Collect(int doc)
    {
        groupSelector.AdvanceTo(doc);
        if (groups.Contains(groupSelector.CurrentValue()))
        {
            return;
        }

        groups.Add(groupSelector.CopyValue());
    }

    public override ScoreMode ScoreMode
    {
        get
        {
            return ScoreMode.CompleteNoScores; // the result is unaffected by relevancy
        }
    }
}
