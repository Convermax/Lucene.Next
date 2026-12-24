using System.Net;
using Lucene.Search;
using Lucene.Util;
using static Lucene.Documents.RangeFieldQuery;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// An indexed InetAddress Range Field
/// </para>
/// <para>
/// This field indexes an <c>InetAddress</c> range defined as a min/max pairs. It is single
/// dimension only (indexed as two 16 byte paired values).
/// </para>
/// <para>
/// Multiple values are supported.
/// </para>
/// <para>
/// This field defines the following static factory methods for common search operations over Ip
/// Ranges
/// </para>
/// <list type="bullet">
/// <item><description>newIntersectsQuery() matches ip ranges that intersect the
///       defined search range.</description></item>
/// <item><description>newWithinQuery() matches ip ranges that are within the defined
///       search range.</description></item>
/// <item><description>newContainsQuery() matches ip ranges that contain the defined
///       search range.</description></item>
/// <item><description>newCrossesQuery() matches ip ranges that cross the defined search
///       range</description></item>
/// </list>
/// </summary>
public class InetAddressRange : Field
{
    /// <summary>
    /// The number of bytes per dimension : sync w/ <c>InetAddressPoint</c>
    /// </summary>
    public static readonly int BYTES = InetAddressPoint.BYTES;
    private static readonly FieldType TYPE;
    static InetAddressRange()
    {
        TYPE = new FieldType();
        TYPE.SetDimensions(2, BYTES);
        TYPE.Freeze();
    }

    /// <summary>
    /// Create a new InetAddressRange from min/max value
    /// </summary>
    /// <param name="name">field name. must not be null.</param>
    /// <param name="min">range min value; defined as an <c>InetAddress</c></param>
    /// <param name="max">range max value; defined as an <c>InetAddress</c></param>
    public InetAddressRange(string name, IPAddress min, IPAddress max) : base(name, TYPE)
    {
        SetRangeValues(min, max);
    }

    /// <summary>
    /// Change (or set) the min/max values of the field.
    /// </summary>
    /// <param name="min">range min value; defined as an <c>InetAddress</c></param>
    /// <param name="max">range max value; defined as an <c>InetAddress</c></param>
    public virtual void SetRangeValues(IPAddress min, IPAddress max)
    {
        byte[] bytes;
        if (fieldsData == null)
        {
            bytes = new byte[BYTES * 2];
            fieldsData = new BytesRef(bytes);
        }
        else
        {
            bytes = ((BytesRef)fieldsData).bytes;
        }

        Encode(min, max, bytes);
    }

    /// <summary>
    /// encode the min/max range into the provided byte array
    /// </summary>
    private static void Encode(IPAddress min, IPAddress max, byte[] bytes)
    {
        // encode min and max value (consistent w/ InetAddressPoint encoding)
        byte[] minEncoded = InetAddressPoint.Encode(min);
        byte[] maxEncoded = InetAddressPoint.Encode(max);
        // ensure min is lt max
        if (Arrays.CompareUnsigned(minEncoded, 0, BYTES, maxEncoded, 0, BYTES) > 0)
        {
            throw new ArgumentException("min value cannot be greater than max value for InetAddressRange field");
        }

        Array.Copy(minEncoded, 0, bytes, 0, BYTES);
        Array.Copy(maxEncoded, 0, bytes, BYTES, BYTES);
    }

    /// <summary>
    /// encode the min/max range and return the byte array
    /// </summary>
    private static byte[] Encode(IPAddress min, IPAddress max)
    {
        byte[] b = new byte[BYTES * 2];
        Encode(min, max, b);
        return b;
    }

    /// <summary>
    /// Create a query for matching indexed ip ranges that <c>INTERSECT</c> the defined range.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="min">range min value; provided as an <c>InetAddress</c></param>
    /// <param name="max">range max value; provided as an <c>InetAddress</c></param>
    /// <returns>query for matching intersecting ranges (overlap, within, crosses, or contains)</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>min</c> or <c>max</c> is
    ///     invalid</exception>
    public static Query NewIntersectsQuery(string field, IPAddress min, IPAddress max)
    {
        return NewRelationQuery(field, min, max, QueryType.INTERSECTS);
    }

    /// <summary>
    /// Create a query for matching indexed ip ranges that <c>CONTAINS</c> the defined range.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="min">range min value; provided as an <c>InetAddress</c></param>
    /// <param name="max">range max value; provided as an <c>InetAddress</c></param>
    /// <returns>query for matching intersecting ranges (overlap, within, crosses, or contains)</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>min</c> or <c>max</c> is
    ///     invalid</exception>
    public static Query NewContainsQuery(string field, IPAddress min, IPAddress max)
    {
        return NewRelationQuery(field, min, max, QueryType.CONTAINS);
    }

    /// <summary>
    /// Create a query for matching indexed ip ranges that are <c>WITHIN</c> the defined range.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="min">range min value; provided as an <c>InetAddress</c></param>
    /// <param name="max">range max value; provided as an <c>InetAddress</c></param>
    /// <returns>query for matching intersecting ranges (overlap, within, crosses, or contains)</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>min</c> or <c>max</c> is
    ///     invalid</exception>
    public static Query NewWithinQuery(string field, IPAddress min, IPAddress max)
    {
        return NewRelationQuery(field, min, max, QueryType.WITHIN);
    }

    /// <summary>
    /// Create a query for matching indexed ip ranges that <c>CROSS</c> the defined range.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="min">range min value; provided as an <c>InetAddress</c></param>
    /// <param name="max">range max value; provided as an <c>InetAddress</c></param>
    /// <returns>query for matching intersecting ranges (overlap, within, crosses, or contains)</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>min</c> or <c>max</c> is
    ///     invalid</exception>
    public static Query NewCrossesQuery(string field, IPAddress min, IPAddress max)
    {
        return NewRelationQuery(field, min, max, QueryType.CROSSES);
    }

    /// <summary>
    /// helper method for creating the desired relational query
    /// </summary>
    private static Query NewRelationQuery(string field, IPAddress min, IPAddress max, RangeFieldQuery.QueryType relation)
    {
        return new AnonymousRangeFieldQuery(field, Encode(min, max), 1, relation);
    }

    private sealed class AnonymousRangeFieldQuery : RangeFieldQuery
    {
        public AnonymousRangeFieldQuery(string field, byte[] ranges, int numDims, QueryType queryType) : base(field, ranges, numDims, queryType)
        {
        }

        protected override string ToString(byte[] ranges, int dimension)
        {
            return InetAddressRange.ToString(ranges, dimension);
        }
    }

    /// <summary>
    /// Returns the String representation for the range at the given dimension
    /// </summary>
    /// <param name = "ranges">the encoded ranges, never null</param>
    /// <param name = "dimension">the dimension of interest (not used for this field)</param>
    /// <returns>The string representation for the range at the provided dimension</returns>
    private static string ToString(byte[] ranges, int dimension)
    {
        byte[] min = ArrayUtil.CopyOfSubArray(ranges, 0, BYTES);
        byte[] max = ArrayUtil.CopyOfSubArray(ranges, BYTES, BYTES + BYTES);
        return "[" + InetAddressPoint.Decode(min) + " : " + InetAddressPoint.Decode(max) + "]";
    }
}
