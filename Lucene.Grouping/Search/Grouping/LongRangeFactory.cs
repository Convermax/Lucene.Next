namespace Lucene.Search.Grouping;

/// <summary>
/// Groups double values into ranges
/// </summary>
public class LongRangeFactory
{
    private readonly long min;
    private readonly long width;
    private readonly long max;

    /// <summary>
    /// Creates a new LongRangeFactory
    /// </summary>
    /// <param name="min">a minimum value; all longs below this value are grouped into a single range</param>
    /// <param name="width">a standard width; all ranges between <c>min</c> and <c>max</c> are this wide,
    ///     with the exception of the final range which may be up to this width. Ranges are inclusive
    ///     at the lower end, and exclusive at the upper end.</param>
    /// <param name="max">a maximum value; all longs above this value are grouped into a single range</param>
    public LongRangeFactory(long min, long width, long max)
    {
        this.min = min;
        this.width = width;
        this.max = max;
    }

    /// <summary>
    /// Finds the LongRange that a value should be grouped into
    /// </summary>
    /// <param name="value">the value to group</param>
    /// <param name="reuse">an existing LongRange object to reuse</param>
    public virtual LongRange GetRange(long value, LongRange reuse)
    {
        if (reuse == null)
        {
            reuse = new LongRange(long.MinValue, long.MaxValue);
        }

        if (value < min)
        {
            reuse.Max = min;
            reuse.Min = long.MinValue;
            return reuse;
        }

        if (value >= max)
        {
            reuse.Min = max;
            reuse.Max = long.MaxValue;
            return reuse;
        }

        long bucket = (value - min) / width;
        reuse.Min = min + (bucket * width);
        reuse.Max = reuse.Min + width;
        return reuse;
    }
}
