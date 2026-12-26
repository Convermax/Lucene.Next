namespace Lucene.Facet;

/// <summary>
/// Single label and its value, usually contained in a <see cref="FacetResult"/>.
/// </summary>
public sealed class LabelAndValue
{
    /// <summary>
    /// Facet's label.
    /// </summary>
    public readonly string Label;

    /// <summary>
    /// Value associated with this label.
    /// </summary>
    public readonly Number Value;

    /// <summary>
    /// Number of occurrences for this label.
    /// </summary>
    public readonly int Count;

    /// <summary>
    /// Constructor with unspecified count, we assume the value is a count.
    /// </summary>
    public LabelAndValue(string label, Number value)
    {
        this.Label = label;
        this.Value = value;
        this.Count = value.IntValue;
    }

    /// <summary>
    /// Constructor with value and count.
    /// </summary>
    public LabelAndValue(string label, Number value, int count)
    {
        this.Label = label;
        this.Value = value;
        this.Count = count;
    }

    public override string ToString()
    {
        return Label + " (" + Value + ")";
    }

    public override bool Equals(object _other)
    {
        if (!(_other is LabelAndValue other))
        {
            return false;
        }

        return Label.Equals(other.Label) && Value.Equals(other.Value);
    }

    public override int GetHashCode()
    {
        return Label.GetHashCode() + 1439 * Value.GetHashCode();
    }
}
