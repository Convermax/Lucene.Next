using J2N;

namespace Lucene.Util.Automaton;

internal abstract class IntSet
{
    /// <summary>
    /// Return an array representation of this int set's values. Values are valid for indices [0,
    /// {@link #size()}). If this is a mutable int set, then changes to the set are not guaranteed to
    /// be visible in this array.
    /// </summary>
    /// <returns>an array containing the values for this set, guaranteed to be at least {@link #size()}
    ///     elements</returns>
    internal abstract int[] GetArray();
    /// <summary>
    /// Guaranteed to be less than or equal to the length of the array returned by {@link #getArray()}.
    /// </summary>
    /// <returns>The number of values in this set.</returns>
    internal abstract int Size();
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

        return LongHashCode() == that.LongHashCode() && DummyArrays.Equals(GetArray(), 0, Size(), that.GetArray(), 0, that.Size());
    }
}
