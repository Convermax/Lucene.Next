using Lucene.Search;

namespace Lucene.Documents;

/// <summary>
/// DocValues field for DoubleRange. This is a single valued field i.e. can have only one value per
/// document due to being an extension of BinaryDocValuesField.
/// </summary>
public class DoubleRangeDocValuesField : BinaryRangeDocValuesField
{
    internal new readonly string field;
    internal readonly double[] min;
    internal readonly double[] max;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public DoubleRangeDocValuesField(string field, double[] min, double[] max) : base(field, DoubleRange.Encode(min, max), min.Length, DoubleRange.Bytes)
    {
        CheckArgs(min, max);
        this.field = field;
        this.min = min;
        this.max = max;
    }

    /// <summary>
    /// Get the minimum value for the given dimension.
    /// </summary>
    public virtual double GetMin(int dimension)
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
    public virtual double GetMax(int dimension)
    {
        if (dimension > 4 || dimension > min.Length)
        {
            throw new ArgumentException("Dimension out of valid range");
        }

        return max[dimension];
    }

    private static Query NewSlowRangeQuery(string field, double[] min, double[] max, RangeFieldQuery.QueryType queryType)
    {
        CheckArgs(min, max);
        return new DoubleRangeSlowRangeQuery(field, min, max, queryType);
    }

    /// <summary>
    /// Create a new range query that finds all ranges that intersect using doc values. NOTE: This
    /// doesn't leverage indexing and may be slow.
    /// </summary>
    /// <seealso cref="DoubleRange.NewIntersectsQuery"/>
    public static Query NewSlowIntersectsQuery(string field, double[] min, double[] max)
    {
        return NewSlowRangeQuery(field, min, max, RangeFieldQuery.QueryType.Intersects);
    }

    /// <summary>
    /// validate the arguments
    /// </summary>
    private static void CheckArgs(double[] min, double[] max)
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
