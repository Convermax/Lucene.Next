using System.Text;

namespace Lucene.Facet;

/// <summary>
/// Counts or aggregates for a single dimension.
/// </summary>
public sealed class FacetResult
{
    /// <summary>
    /// Dimension that was requested.
    /// </summary>
    public readonly string Dim;

    /// <summary>
    /// Path whose children were requested.
    /// </summary>
    public readonly string[] Path;

    /// <summary>
    /// Total number of documents containing a value for this path, even those not included in the
    /// topN. If a document contains multiple values for the same path, it will only be counted once in
    /// this value.
    /// </summary>
    public readonly Number Value;

    /// <summary>
    /// How many child labels were encountered.
    /// </summary>
    public readonly int ChildCount;

    /// <summary>
    /// Child counts.
    /// </summary>
    public readonly LabelAndValue[] LabelValues;

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public FacetResult(string dim, string[] path, Number value, LabelAndValue[] labelValues, int childCount)
    {
        this.Dim = dim;
        this.Path = path;
        this.Value = value;
        this.LabelValues = labelValues;
        this.ChildCount = childCount;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("dim=");
        sb.Append(Dim);
        sb.Append(" path=");
        sb.Append(Arrays.ToString(Path));
        sb.Append(" value=");
        sb.Append((object)Value);
        sb.Append(" childCount=");
        sb.Append(ChildCount);
        sb.Append('\n');
        foreach (LabelAndValue labelValue in LabelValues)
        {
            sb.Append("  ").Append(labelValue).Append("\n");
        }

        return sb.ToString();
    }

    public override bool Equals(object _other)
    {
        if (!(_other is FacetResult other))
        {
            return false;
        }

        return Value.Equals(other.Value) && ChildCount == other.ChildCount && LabelValues.SequenceEqual(other.LabelValues);
    }

    public override int GetHashCode()
    {
        int hashCode = Value.GetHashCode() + 31 * ChildCount;
        foreach (LabelAndValue labelValue in LabelValues)
        {
            hashCode = labelValue.GetHashCode() + 31 * hashCode;
        }

        return hashCode;
    }
}
