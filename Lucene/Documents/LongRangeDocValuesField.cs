using Lucene.Search;

namespace Lucene.Documents;

/// <summary>
/// DocValues field for LongRange. This is a single valued field per document due to being an
/// extension of BinaryDocValuesField.
/// </summary>
public class LongRangeDocValuesField : BinaryRangeDocValuesField
{
    internal new readonly string field;
    internal readonly long[] min;
    internal readonly long[] max;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public LongRangeDocValuesField(string field, long[] min, long[] max) : base(field, LongRange.Encode(min, max), min.Length, LongRange.Bytes)
    {
        CheckArgs(min, max);
        this.field = field;
        this.min = min;
        this.max = max;
    }

    /// <summary>
    /// Get the minimum value for the given dimension.
    /// </summary>
    public virtual long GetMin(int dimension)
    {
        if (dimension > 4 || dimension > min.Length)
        {
            throw new ArgumentException("Dimension out of valid range");
        }

        return min[dimension];
    }

    /// <summary>
    /// Get the maximum value for the given dimension.
    /// </summary>
    public virtual long GetMax(int dimension)
    {
        if (dimension > 4 || dimension > min.Length)
        {
            throw new ArgumentException("Dimension out of valid range");
        }

        return max[dimension];
    }

    private static Query NewSlowRangeQuery(string field, long[] min, long[] max, RangeFieldQuery.QueryType queryType)
    {
        CheckArgs(min, max);
        return new LongRangeSlowRangeQuery(field, min, max, queryType);
    }

    /// <summary>
    /// Create a new range query that finds all ranges that intersect using doc values. NOTE: This
    /// doesn't leverage indexing and may be slow.
    /// </summary>
    /// <seealso cref="LongRange.NewIntersectsQuery"/>
    public static Query NewSlowIntersectsQuery(string field, long[] min, long[] max)
    {
        return NewSlowRangeQuery(field, min, max, RangeFieldQuery.QueryType.Intersects);
    }

    /// <summary>
    /// validate the arguments
    /// </summary>
    private static void CheckArgs(long[] min, long[] max)
    {
        if (min == null || max == null || min.Length == 0 || max.Length == 0)
        {
            throw new ArgumentException("min/max range values cannot be null or empty");
        }

        if (min.Length != max.Length)
        {
            throw new ArgumentException("min/max ranges must agree");
        }

        for (int i = 0; i < min.Length; i++)
        {
            if (min[i] > max[i])
            {
                throw new ArgumentException("min should be less than max");
            }
        }
    }
}
