using Lucene.Index;

namespace Lucene.Search.Grouping;

/// <summary>
/// Non-generic base class for <see cref="GroupSelector{T}"/> factories such as <see cref="GroupingSearch"/>.
/// </summary>
public abstract class GroupSelector
{
}

internal readonly struct NullableKey<T> : IEquatable<NullableKey<T>>
{
    public readonly T Value;

    public NullableKey(T value) => Value = value;

    public bool Equals(NullableKey<T> other) => EqualityComparer<T>.Default.Equals(Value, other.Value);

    public override bool Equals(object obj) => obj is NullableKey<T> other && Equals(other);

    public override int GetHashCode() => Value is null ? 0 : EqualityComparer<T>.Default.GetHashCode(Value);

    public static implicit operator NullableKey<T>(T value) => new NullableKey<T>(value);
}

/// <summary>
/// <para>
/// Defines a group, for use by grouping collectors
/// </para>
/// <para>
/// A GroupSelector acts as an iterator over documents. For each segment, clients should call
/// <see cref="SetNextReader(LeafReaderContext)"/>, and then <see cref="AdvanceTo(int)"/> for each matching
/// document.
/// </para>
/// </summary>
/// <typeparam name="T">the type of the group value</typeparam>
public abstract class GroupSelector<T> : GroupSelector
{
    /// <summary>
    /// What to do with the current value
    /// </summary>
    public enum State
    {
        Skip, Accept
    }

    /// <summary>
    /// Set the LeafReaderContext
    /// </summary>
    public abstract void SetNextReader(LeafReaderContext readerContext);

    /// <summary>
    /// Set the current Scorer
    /// </summary>
    public abstract void SetScorer(Scorable scorer);

    /// <summary>
    /// Advance the GroupSelector's iterator to the given document
    /// </summary>
    public abstract State AdvanceTo(int doc);

    /// <summary>
    /// <para>
    /// Get the group value of the current document
    /// </para>
    /// <para>
    /// N.B. this object may be reused, for a persistent version use <see cref="CopyValue()"/>
    /// </para>
    /// </summary>
    public abstract T CurrentValue();

    /// <returns>a copy of the group value of the current document</returns>
    public abstract T CopyValue();

    // The number of the current group: the same for the same value until SetGroups is called, from then on its place among the groups given,
    // which leaves out the null group. -1 if the group has none, and whoever asks then looks for the value, as Java does for every document.
    internal virtual int CurrentNumber => -1;

    /// <summary>
    /// <para>
    /// Set a restriction on the group values returned by this selector
    /// </para>
    /// <para>
    /// If the selector is positioned on a document whose group value is not contained within this
    /// set, then <see cref="AdvanceTo(int)"/> will return <see cref="State.Skip"/>
    /// </para>
    /// </summary>
    /// <param name="groups">a set of <see cref="SearchGroup{T}"/> objects to limit selections to</param>
    public abstract void SetGroups(ICollection<SearchGroup<T>> groups);
}
