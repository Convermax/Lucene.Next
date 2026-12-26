namespace Lucene.Search.Grouping;

/// <summary>
/// Represents a contiguous range of double values, with an inclusive minimum and exclusive maximum
/// </summary>
public class DoubleRange
{
    /// <summary>
    /// The inclusive minimum value of this range
    /// </summary>
    public double Min;

    /// <summary>
    /// The exclusive maximum value of this range
    /// </summary>
    public double Max;

    /// <summary>
    /// Creates a new double range, running from <c>min</c> inclusive to <c>max</c> exclusive
    /// </summary>
    public DoubleRange(double min, double max)
    {
        this.Min = min;
        this.Max = max;
    }

    public override string ToString()
    {
        return "DoubleRange(" + JavaText.Format(Min) + ", " + JavaText.Format(Max) + ")";
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        DoubleRange that = (DoubleRange)o;
        return DoubleUtils.Compare(that.Min, Min) == 0 && DoubleUtils.Compare(that.Max, Max) == 0;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(Min, Max);
    }
}
