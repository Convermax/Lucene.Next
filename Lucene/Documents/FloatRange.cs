using System.Text;
using Lucene.Search;
using Lucene.Util;
using static Lucene.Documents.RangeFieldQuery;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// An indexed Float Range field.
/// </para>
/// <para>
/// This field indexes dimensional ranges defined as min/max pairs. It supports up to a maximum of
/// 4 dimensions (indexed as 8 numeric values). With 1 dimension representing a single float range, 2
/// dimensions representing a bounding box, 3 dimensions a bounding cube, and 4 dimensions a
/// tesseract.
/// </para>
/// <para>
/// Multiple values for the same field in one document is supported, and open ended ranges can be
/// defined using <c>Float.NEGATIVE_INFINITY</c> and <c>Float.POSITIVE_INFINITY</c>.
/// </para>
/// <para>
/// This field defines the following static factory methods for common search operations over
/// float ranges:
/// </para>
/// <list type="bullet">
/// <item><description>newIntersectsQuery() matches ranges that intersect the defined
///       search range.</description></item>
/// <item><description>newWithinQuery() matches ranges that are within the defined search
///       range.</description></item>
/// <item><description>newContainsQuery() matches ranges that contain the defined search
///       range.</description></item>
/// </list>
/// </summary>
public class FloatRange : Field
{
    /// <summary>
    /// stores float values so number of bytes is 4
    /// </summary>
    public static readonly int BYTES = sizeof(float);
    /// <summary>
    /// Create a new FloatRange type, from min/max parallel arrays
    /// </summary>
    /// <param name = "name">field name. must not be null.</param>
    /// <param name = "min">range min values; each entry is the min value for the dimension</param>
    /// <param name = "max">range max values; each entry is the max value for the dimension</param>
    public FloatRange(string name, float[] min, float[] max) : base(name, GetType(min.Length))
    {
        SetRangeValues(min, max);
    }

    /// <summary>
    /// set the field type
    /// </summary>
    private static FieldType GetType(int dimensions)
    {
        if (dimensions > 4)
        {
            throw new ArgumentException("FloatRange does not support greater than 4 dimensions");
        }

        FieldType ft = new FieldType();
        // dimensions is set as 2*dimension size (min/max per dimension)
        ft.SetDimensions(dimensions * 2, BYTES);
        ft.Freeze();
        return ft;
    }

    /// <summary>
    /// Changes the values of the field.
    /// </summary>
    /// <param name="min">array of min values. (accepts <c>float.NegativeInfinity</c>)</param>
    /// <param name="max">array of max values. (accepts <c>float.PositiveInfinity</c>)</param>
    /// <exception cref="ArgumentException">if <c>min</c> or <c>max</c> is invalid</exception>
    public virtual void SetRangeValues(float[] min, float[] max)
    {
        CheckArgs(min, max);
        if (min.Length * 2 != type.PointDimensionCount() || max.Length * 2 != type.PointDimensionCount())
        {
            throw new ArgumentException("field (name=" + name + ") uses " + type.PointDimensionCount() / 2 + " dimensions; cannot change to (incoming) " + min.Length + " dimensions");
        }

        byte[] bytes;
        if (fieldsData == null)
        {
            bytes = new byte[BYTES * 2 * min.Length];
            fieldsData = new BytesRef(bytes);
        }
        else
        {
            bytes = ((BytesRef)fieldsData).bytes;
        }

        VerifyAndEncode(min, max, bytes);
    }

    /// <summary>
    /// validate the arguments
    /// </summary>
    private static void CheckArgs(float[] min, float[] max)
    {
        if (min == null || max == null || min.Length == 0 || max.Length == 0)
        {
            throw new ArgumentException("min/max range values cannot be null or empty");
        }

        if (min.Length != max.Length)
        {
            throw new ArgumentException("min/max ranges must agree");
        }

        if (min.Length > 4)
        {
            throw new ArgumentException("FloatRange does not support greater than 4 dimensions");
        }
    }

    /// <summary>
    /// Encodes the min, max ranges into a byte array
    /// </summary>
    internal static byte[] Encode(float[] min, float[] max)
    {
        CheckArgs(min, max);
        byte[] b = new byte[BYTES * 2 * min.Length];
        VerifyAndEncode(min, max, b);
        return b;
    }

    /// <summary>
    /// <para>
    /// encode the ranges into a sortable byte array (<c>float.NaN</c> not allowed)
    /// </para>
    /// <para>
    /// example for 4 dimensions (8 bytes per dimension value): minD1 ... minD4 | maxD1 ... maxD4
    /// </para>
    /// </summary>
    internal static void VerifyAndEncode(float[] min, float[] max, byte[] bytes)
    {
        for (int d = 0, i = 0, j = min.Length * BYTES; d < min.Length; ++d, i += BYTES, j += BYTES)
        {
            if (double.IsNaN(min[d]))
            {
                throw new ArgumentException("invalid min value (" + double.NaN + ")" + " in FloatRange");
            }

            if (double.IsNaN(max[d]))
            {
                throw new ArgumentException("invalid max value (" + double.NaN + ")" + " in FloatRange");
            }

            if (min[d] > max[d])
            {
                throw new ArgumentException("min value (" + min[d] + ") is greater than max value (" + max[d] + ")");
            }

            Encode(min[d], bytes, i);
            Encode(max[d], bytes, j);
        }
    }

    /// <summary>
    /// encode the given value into the byte array at the defined offset
    /// </summary>
    private static void Encode(float val, byte[] bytes, int offset)
    {
        NumericUtils.IntToSortableBytes(NumericUtils.FloatToSortableInt(val), bytes, offset);
    }

    /// <summary>
    /// Get the min value for the given dimension
    /// </summary>
    /// <param name = "dimension">the dimension, always positive</param>
    /// <returns>the decoded min value</returns>
    public virtual float GetMin(int dimension)
    {
        Objects.CheckIndex(dimension, type.PointDimensionCount() / 2);
        return DecodeMin(((BytesRef)fieldsData).bytes, dimension);
    }

    /// <summary>
    /// Get the max value for the given dimension
    /// </summary>
    /// <param name = "dimension">the dimension, always positive</param>
    /// <returns>the decoded max value</returns>
    public virtual float GetMax(int dimension)
    {
        Objects.CheckIndex(dimension, type.PointDimensionCount() / 2);
        return DecodeMax(((BytesRef)fieldsData).bytes, dimension);
    }

    /// <summary>
    /// decodes the min value (for the defined dimension) from the encoded input byte array
    /// </summary>
    internal static float DecodeMin(byte[] b, int dimension)
    {
        int offset = dimension * BYTES;
        return NumericUtils.SortableIntToFloat(NumericUtils.SortableBytesToInt(b, offset));
    }

    /// <summary>
    /// decodes the max value (for the defined dimension) from the encoded input byte array
    /// </summary>
    internal static float DecodeMax(byte[] b, int dimension)
    {
        int offset = b.Length / 2 + dimension * BYTES;
        return NumericUtils.SortableIntToFloat(NumericUtils.SortableBytesToInt(b, offset));
    }

    /// <summary>
    /// Create a query for matching indexed ranges that intersect the defined range.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="min">array of min values. (accepts <c>float.NegativeInfinity</c>)</param>
    /// <param name="max">array of max values. (accepts <c>float.MaxValue</c>)</param>
    /// <returns>query for matching intersecting ranges (overlap, within, or contains)</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>min</c> or <c>max</c> is
    ///     invalid</exception>
    public static Query NewIntersectsQuery(string field, float[] min, float[] max)
    {
        return NewRelationQuery(field, min, max, QueryType.INTERSECTS);
    }

    /// <summary>
    /// Create a query for matching indexed float ranges that contain the defined range.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="min">array of min values. (accepts <c>float.NegativeInfinity</c>)</param>
    /// <param name="max">array of max values. (accepts <c>float.PositiveInfinity</c>)</param>
    /// <returns>query for matching ranges that contain the defined range</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>min</c> or <c>max</c> is
    ///     invalid</exception>
    public static Query NewContainsQuery(string field, float[] min, float[] max)
    {
        return NewRelationQuery(field, min, max, QueryType.CONTAINS);
    }

    /// <summary>
    /// Create a query for matching indexed ranges that are within the defined range.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="min">array of min values. (accepts <c>float.NegativeInfinity</c>)</param>
    /// <param name="max">array of max values. (accepts <c>float.PositiveInfinity</c>)</param>
    /// <returns>query for matching ranges within the defined range</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>min</c> or <c>max</c> is
    ///     invalid</exception>
    public static Query NewWithinQuery(string field, float[] min, float[] max)
    {
        return NewRelationQuery(field, min, max, QueryType.WITHIN);
    }

    /// <summary>
    /// Create a query for matching indexed ranges that cross the defined range. A CROSSES is defined
    /// as any set of ranges that are not disjoint and not wholly contained by the query. Effectively,
    /// its the complement of union(WITHIN, DISJOINT).
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="min">array of min values. (accepts <c>float.NegativeInfinity</c>)</param>
    /// <param name="max">array of max values. (accepts <c>float.PositiveInfinity</c>)</param>
    /// <returns>query for matching ranges within the defined range</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>min</c> or <c>max</c> is
    ///     invalid</exception>
    public static Query NewCrossesQuery(string field, float[] min, float[] max)
    {
        return NewRelationQuery(field, min, max, QueryType.CROSSES);
    }

    /// <summary>
    /// helper method for creating the desired relational query
    /// </summary>
    private static Query NewRelationQuery(string field, float[] min, float[] max, RangeFieldQuery.QueryType relation)
    {
        CheckArgs(min, max);
        return new AnonymousRangeFieldQuery(field, Encode(min, max), min.Length, relation);
    }

    private sealed class AnonymousRangeFieldQuery : RangeFieldQuery
    {
        public AnonymousRangeFieldQuery(string field, byte[] ranges, int numDims, QueryType queryType) : base(field, ranges, numDims, queryType)
        {
        }

        protected override string ToString(byte[] ranges, int dimension)
        {
            return FloatRange.ToString(ranges, dimension);
        }
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(GetType().GetSimpleName());
        sb.Append(" <");
        sb.Append(name);
        sb.Append(':');
        byte[] b = ((BytesRef)fieldsData).bytes;
        ToString(b, 0);
        for (int d = 0; d < type.PointDimensionCount() / 2; ++d)
        {
            sb.Append(' ');
            sb.Append(ToString(b, d));
        }

        sb.Append('>');
        return sb.ToString();
    }

    /// <summary>
    /// Returns the String representation for the range at the given dimension
    /// </summary>
    /// <param name = "ranges">the encoded ranges, never null</param>
    /// <param name = "dimension">the dimension of interest</param>
    /// <returns>The string representation for the range at the provided dimension</returns>
    private static string ToString(byte[] ranges, int dimension)
    {
        return "[" + JavaText.Format(DecodeMin(ranges, dimension)) + " : " + JavaText.Format(DecodeMax(ranges, dimension)) + "]";
    }
}
