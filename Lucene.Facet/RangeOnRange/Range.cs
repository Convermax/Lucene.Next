namespace Lucene.Facet.RangeOnRange;

/// <summary>
/// Base class for a single labeled range.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class Range
{
    /// <summary>
    /// Label that identifies this range.
    /// </summary>
    public readonly string Label;

    /// <summary>
    /// Number of dims per range
    /// </summary>
    public readonly int Dims;

    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected Range(string label, int dims)
    {
        if (label == null)
        {
            throw new NullReferenceException("label must not be null");
        }

        this.Label = label;
        this.Dims = dims;
    }

    /// <summary>
    /// Invoke this for a useless range.
    /// </summary>
    protected virtual void FailNoMatch()
    {
        throw new ArgumentException("range \"" + Label + "\" matches nothing");
    }

    /// <summary>
    /// Gets a corresponding array of labels given a range
    /// </summary>
    internal static string[] GetLabelsFromRanges(Range[] ranges)
    {
        return ranges.Select(r => r.Label).ToArray();
    }
}
