namespace Lucene.Internal.Hppc;

/// <summary>
/// Forked from HPPC, holding int index and double value.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class DoubleCursor
{
    /// <summary>
    /// The current value's index in the container this cursor belongs to. The meaning of this index is
    /// defined by the container (usually it will be an index in the underlying storage buffer).
    /// </summary>
    public int index;
    /// <summary>
    /// The current value.
    /// </summary>
    public double value;
    public override string ToString()
    {
        return "[cursor, index: " + index + ", value: " + JavaText.Format(value) + "]";
    }
}
