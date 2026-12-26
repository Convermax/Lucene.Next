using Lucene.Index;

namespace Lucene.Search.Grouping;

/// <summary>
/// <para>
/// Concrete implementations of this class define what to collect for individual groups during the
/// second-pass of a grouping search.
/// </para>
/// <para>
/// Each group is assigned a Collector returned by <see cref="GroupReducer{T, C}.NewCollector()"/>, and <see cref="ILeafCollector.Collect(int)"/> is called for each document that is in a group
/// </para>
/// </summary>
/// <typeparam name="T">the type of the value used for grouping</typeparam>
/// <seealso cref="SecondPassGroupingCollector{T}"/>
public abstract class GroupReducer<T>
{
    public abstract void SetGroups(ICollection<SearchGroup<T>> groups);

    /// <summary>
    /// Whether or not this reducer requires collected documents to be scored
    /// </summary>
    public abstract bool NeedsScores();

    /// <summary>
    /// Collect a given document into a given group
    /// </summary>
    /// <exception cref="IOException">on error</exception>
    public abstract void Collect(T value, int doc);

    /// <summary>
    /// Set the Scorer on all group collectors
    /// </summary>
    public abstract void SetScorer(Scorable scorer);

    /// <summary>
    /// Called when the parent <see cref="SecondPassGroupingCollector{T}"/> moves to a new segment
    /// </summary>
    public abstract void SetNextReader(LeafReaderContext ctx);
}

public abstract class GroupReducer<T, C> : GroupReducer<T> where C : ICollector
{
    private readonly Dictionary<NullableKey<T>, GroupCollector> groups = new Dictionary<NullableKey<T>, GroupCollector>();

    /// <summary>
    /// <para>
    /// Define which groups should be reduced.
    /// </para>
    /// <para>
    /// Called by <see cref="SecondPassGroupingCollector{T}"/>
    /// </para>
    /// </summary>
    public override void SetGroups(ICollection<SearchGroup<T>> groups)
    {
        foreach (SearchGroup<T> group in groups)
        {
            this.groups[group.GroupValue] = new GroupCollector(NewCollector());
        }
    }

    /// <summary>
    /// Creates a new Collector for each group
    /// </summary>
    protected abstract C NewCollector();

    /// <summary>
    /// Get the Collector for a given group
    /// </summary>
    public C GetCollector(T value)
    {
        return groups.TryGetValue(value, out GroupCollector collector) ? collector.collector : default;
    }

    /// <summary>
    /// Collect a given document into a given group
    /// </summary>
    /// <exception cref="IOException">on error</exception>
    public override void Collect(T value, int doc)
    {
        groups.TryGetValue(value, out GroupCollector collector);
        collector.leafCollector.Collect(doc);
    }

    /// <summary>
    /// Set the Scorer on all group collectors
    /// </summary>
    public override void SetScorer(Scorable scorer)
    {
        foreach (GroupCollector collector in groups.Values())
        {
            collector.leafCollector.SetScorer(scorer);
        }
    }

    /// <summary>
    /// Called when the parent <see cref="SecondPassGroupingCollector{T}"/> moves to a new segment
    /// </summary>
    public override void SetNextReader(LeafReaderContext ctx)
    {
        foreach (GroupCollector collector in groups.Values())
        {
            collector.leafCollector = collector.collector.GetLeafCollector(ctx);
        }
    }

    private sealed class GroupCollector
    {
        internal readonly C collector;
        internal ILeafCollector leafCollector;

        internal GroupCollector(C collector)
        {
            this.collector = collector;
        }
    }
}
