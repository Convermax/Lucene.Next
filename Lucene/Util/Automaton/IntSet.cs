namespace Lucene.Util.Automaton;

internal abstract class IntSet
{
    /// <summary>
    /// Return an array representation of this int set's values. Values are valid for indices [0,
    /// <see cref="Count"/>). If this is a mutable int set, then changes to the set are not guaranteed to
    /// be visible in this array.
    /// </summary>
    /// <returns>an array containing the values for this set, guaranteed to be at least <see cref="Count"/>
    ///     elements</returns>
    internal abstract int[] GetArray();
    /// <summary>
    /// Guaranteed to be less than or equal to the length of the array returned by <see cref="GetArray()"/>.
    /// </summary>
    /// <returns>The number of values in this set.</returns>
    internal abstract int Count { get; }
    internal abstract long LongHashCode();
    public override int GetHashCode()
    {
        return LongHashCode().GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is IntSet that))
        {
            return false;
        }

        return LongHashCode() == that.LongHashCode() && Arrays.Equals(GetArray(), 0, Count, that.GetArray(), 0, that.Count);
    }
}
