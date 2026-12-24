namespace Lucene.Util;

public abstract class Selector
{
    /// <summary>
    /// Reorder elements so that the element at position {@code k} is the same as if all elements were
    /// sorted and all other elements are partitioned around it: {@code [from, k)} only contains
    /// elements that are less than or equal to {@code k} and {@code (k, to)} only contains elements
    /// that are greater than or equal to {@code k}.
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
    /// Swap values at slots <code>i</code> and <code>j</code>.
    /// </summary>
    public abstract void Swap(int i, int j);
}
