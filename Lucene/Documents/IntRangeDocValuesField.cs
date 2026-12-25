using Lucene.Search;

namespace Lucene.Documents;

/// <summary>
/// DocValues field for IntRange. This is a single valued field per document due to being an
/// extension of BinaryDocValuesField.
/// </summary>
public class IntRangeDocValuesField : BinaryRangeDocValuesField
{
    internal new readonly string field;
    internal readonly int[] min;
    internal readonly int[] max;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public IntRangeDocValuesField(string field, int[] min, int[] max) : base(field, IntRange.Encode(min, max), min.Length, IntRange.Bytes)
    {
        CheckArgs(min, max);
        this.field = field;
        this.min = min;
        this.max = max;
    }

    /// <summary>
    /// Get the minimum value for the given dimension.
    /// </summary>
    public virtual int GetMin(int dimension)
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
    public virtual int GetMax(int dimension)
    {
        if (dimension > 4 || dimension > min.Length)
        {
            throw new ArgumentException("Dimension out of valid range");
        }

        return max[dimension];
    }

    private static Query NewSlowRangeQuery(string field, int[] min, int[] max, RangeFieldQuery.QueryType queryType)
    {
        CheckArgs(min, max);
        return new IntRangeSlowRangeQuery(field, min, max, queryType);
    }

    /// <summary>
    /// Create a new range query that finds all ranges that intersect using doc values. NOTE: This
    /// doesn't leverage indexing and may be slow.
    /// </summary>
    /// <seealso cref="IntRange.NewIntersectsQuery"/>
    public static Query NewSlowIntersectsQuery(string field, int[] min, int[] max)
    {
        return NewSlowRangeQuery(field, min, max, RangeFieldQuery.QueryType.Intersects);
    }

    /// <summary>
    /// validate the arguments
    /// </summary>
    private static void CheckArgs(int[] min, int[] max)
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
                throw new ArgumentException("min should be less than max but min = " + min[i] + " and max = " + max[i]);
            }
        }
    }
}
