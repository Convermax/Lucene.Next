namespace Lucene.Util;

/// <summary>
/// An implementation of a selection algorithm, ie. computing the k-th greatest value from a
/// collection.
/// </summary>
public abstract class Selector
{
    /// <summary>
    /// Reorder elements so that the element at position <c>k</c> is the same as if all elements were
    /// sorted and all other elements are partitioned around it: <c>[from, k)</c> only contains
    /// elements that are less than or equal to <c>k</c> and <c>(k, to)</c> only contains elements
    /// that are greater than or equal to <c>k</c>.
    /// </summary>
    public abstract void Select(int from, int to, int k);
    internal virtual void CheckArgs(int from, int to, int k)
    {
        if (k < from)
        {
            throw new ArgumentException("k must be >= from");
        }

        if (k >= to)
        {
            throw new ArgumentException("k must be < to");
        }
    }

    /// <summary>
    /// Swap values at slots <c>i</c> and <c>j</c>.
    /// </summary>
    public abstract void Swap(int i, int j);
}
