namespace Lucene.Search.Grouping;

/// <summary>
/// Represents a contiguous range of long values, with an inclusive minimum and exclusive maximum
/// </summary>
public class LongRange
{
    /// <summary>
    /// The inclusive minimum value of this range
    /// </summary>
    public long Min;

    /// <summary>
    /// The exclusive maximum value of this range
    /// </summary>
    public long Max;

    /// <summary>
    /// Creates a new double range, running from <c>min</c> inclusive to <c>max</c> exclusive
    /// </summary>
    public LongRange(long min, long max)
    {
        this.Min = min;
        this.Max = max;
    }

    public override string ToString()
    {
        return "LongRange(" + Min + ", " + Max + ")";
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        LongRange that = (LongRange)o;
        return that.Min == Min && that.Max == Max;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(Min, Max);
    }
}
