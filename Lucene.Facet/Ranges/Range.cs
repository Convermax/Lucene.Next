namespace Lucene.Facet.Ranges;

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
    /// Sole constructor.
    /// </summary>
    protected Range(string label)
    {
        if (label == null)
        {
            throw new NullReferenceException("label must not be null");
        }

        this.Label = label;
    }

    /// <summary>
    /// Invoke this for a useless range.
    /// </summary>
    protected virtual void FailNoMatch()
    {
        throw new ArgumentException("range \"" + Label + "\" matches nothing");
    }
}
