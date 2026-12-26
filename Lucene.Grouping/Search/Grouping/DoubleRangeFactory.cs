namespace Lucene.Search.Grouping;

/// <summary>
/// Groups double values into ranges
/// </summary>
public class DoubleRangeFactory
{
    private readonly double min;
    private readonly double width;
    private readonly double max;

    /// <summary>
    /// Creates a new DoubleRangeFactory
    /// </summary>
    /// <param name="min">a minimum value; all doubles below this value are grouped into a single range</param>
    /// <param name="width">a standard width; all ranges between <c>min</c> and <c>max</c> are this wide,
    ///     with the exception of the final range which may be up to this width. Ranges are inclusive
    ///     at the lower end, and exclusive at the upper end.</param>
    /// <param name="max">a maximum value; all doubles above this value are grouped into a single range</param>
    public DoubleRangeFactory(double min, double width, double max)
    {
        this.min = min;
        this.width = width;
        this.max = max;
    }

    /// <summary>
    /// Finds the DoubleRange that a value should be grouped into
    /// </summary>
    /// <param name="value">the value to group</param>
    /// <param name="reuse">an existing DoubleRange object to reuse</param>
    public virtual DoubleRange GetRange(double value, DoubleRange reuse)
    {
        if (reuse == null)
        {
            reuse = new DoubleRange(double.Epsilon, double.MaxValue);
        }

        if (value < min)
        {
            reuse.Max = min;
            reuse.Min = double.Epsilon;
            return reuse;
        }

        if (value >= max)
        {
            reuse.Min = max;
            reuse.Max = double.MaxValue;
            return reuse;
        }

        double bucket = Math.Floor((value - min) / width);
        reuse.Min = min + (bucket * width);
        reuse.Max = reuse.Min + width;
        return reuse;
    }
}
