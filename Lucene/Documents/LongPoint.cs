using System.Globalization;
using System.Text;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// An indexed <c>long</c> field for fast range filters. If you also need to store the value, you
/// should add a separate <see cref="StoredField"/> instance.
/// </para>
/// <para>
/// Finding all documents within an N-dimensional shape or range at search time is efficient.
/// Multiple values for the same field in one document is allowed.
/// </para>
/// <para>
/// This field defines static factory methods for creating common queries:
/// </para>
/// <list type="bullet">
/// <item><description><c>NewExactQuery(string, long)</c> for matching an exact 1D point.</description></item>
/// <item><description><c>NewSetQuery(string, long[])</c> for matching a set of 1D values.</description></item>
/// <item><description><c>NewRangeQuery(string, long, long)</c> for matching a 1D range.</description></item>
/// <item><description><c>NewRangeQuery(string, long[], long[])</c> for matching points/ranges in n-dimensional
///       space.</description></item>
/// </list>
/// </summary>
/// <seealso cref="Lucene.Index.PointValues"/>
public sealed class LongPoint : Field
{
    private static FieldType GetType(int numDims)
    {
        FieldType type = new FieldType();
        type.SetDimensions(numDims, sizeof(long));
        type.Freeze();
        return type;
    }

    public override void SetLongValue(long value)
    {
        SetLongValues(value);
    }

    /// <summary>
    /// Change the values of this field
    /// </summary>
    public void SetLongValues(params long[] point)
    {
        if (type.PointDimensionCount != point.Length)
        {
            throw new ArgumentException("this field (name=" + name + ") uses " + type.PointDimensionCount + " dimensions; cannot change to (incoming) " + point.Length + " dimensions");
        }

        fieldsData = Pack(point);
    }

    public override void SetBytesValue(BytesRef bytes)
    {
        throw new ArgumentException("cannot change value type from long to BytesRef");
    }

    public override Number NumericValue
    {
        get
        {
            if (type.PointDimensionCount != 1)
            {
                throw new InvalidOperationException("this field (name=" + name + ") uses " + type.PointDimensionCount + " dimensions; cannot convert to a single numeric value");
            }

            BytesRef bytes = (BytesRef)fieldsData;
            if (Asserts.Enabled && !(bytes.Length == sizeof(long)))
                throw new InvalidOperationException("bytes.length==sizeof(long) ");
            return DecodeDimension(bytes.Bytes, bytes.Offset);
        }
    }

    /// <summary>
    /// Pack a long point into a BytesRef
    /// </summary>
    /// <param name="point">long[] value</param>
    /// <exception cref="ArgumentException">is the value is null or of zero length</exception>
    public static BytesRef Pack(params long[] point)
    {
        if (point == null)
        {
            throw new ArgumentException("point must not be null");
        }

        if (point.Length == 0)
        {
            throw new ArgumentException("point must not be 0 dimensions");
        }

        byte[] packed = new byte[point.Length * sizeof(long)];
        for (int dim = 0; dim < point.Length; dim++)
        {
            EncodeDimension(point[dim], packed, dim * sizeof(long));
        }

        return new BytesRef(packed);
    }

    /// <summary>
    /// Unpack a BytesRef into a long point. This method can be used to unpack values that were packed
    /// with <see cref="Pack(long[])"/>.
    /// </summary>
    /// <param name="bytesRef">BytesRef Value</param>
    /// <param name="start">the start offset to unpack the values from</param>
    /// <param name="buf">the buffer to store the values in</param>
    /// <exception cref="ArgumentException">if bytesRef or buf are null</exception>
    public static void Unpack(BytesRef bytesRef, int start, long[] buf)
    {
        if (bytesRef == null || buf == null)
        {
            throw new ArgumentException("bytesRef and buf must not be null");
        }

        for (int i = 0, offset = start; i < buf.Length; i++, offset += sizeof(long))
        {
            buf[i] = LongPoint.DecodeDimension(bytesRef.Bytes, offset);
        }
    }

    /// <summary>
    /// Creates a new LongPoint, indexing the provided N-dimensional long point.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="point">long[] value</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public LongPoint(string name, params long[] point) : base(name, Pack(point), GetType(point.Length))
    {
    }

    public LongPoint(string name, long[] point, FieldType type) : base(name, Pack(point), type)
    {
    }

    public override string ToString()
    {
        StringBuilder result = new StringBuilder();
        result.Append(GetType().GetSimpleName());
        result.Append(" <");
        result.Append(name);
        result.Append(':');
        BytesRef bytes = (BytesRef)fieldsData;
        for (int dim = 0; dim < type.PointDimensionCount; dim++)
        {
            if (dim > 0)
            {
                result.Append(',');
            }

            result.Append(DecodeDimension(bytes.Bytes, bytes.Offset + dim * sizeof(long)));
        }

        result.Append('>');
        return result.ToString();
    }

    // public helper methods (e.g. for queries)
    /// <summary>
    /// Encode single long dimension
    /// </summary>
    public static void EncodeDimension(long value, byte[] dest, int offset)
    {
        NumericUtils.LongToSortableBytes(value, dest, offset);
    }

    /// <summary>
    /// Decode single long dimension
    /// </summary>
    public static long DecodeDimension(byte[] value, int offset)
    {
        return NumericUtils.SortableBytesToLong(value, offset);
    }

    // static methods for generating queries
    /// <summary>
    /// <para>
    /// Create a query for matching an exact long value.
    /// </para>
    /// <para>
    /// This is for simple one-dimension points, for multidimensional points use <see cref="NewRangeQuery(string, long[], long[])"/> instead.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="value">exact value</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, long value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// <para>
    /// Create a range query for long values.
    /// </para>
    /// <para>
    /// This is for simple one-dimension ranges, for multidimensional ranges use <see cref="NewRangeQuery(string, long[], long[])"/> instead.
    /// </para>
    /// <para>
    /// You can have half-open ranges (which are in fact &lt;/≤ or &gt;/≥ queries) by setting
    /// <c>lowerValue = long.MinValue</c> or <c>upperValue = long.MaxValue</c>.
    /// </para>
    /// <para>
    /// Ranges are inclusive. For exclusive ranges, pass <c>Math.addExact(lowerValue, 1)</c> or
    /// <c>Math.addExact(upperValue, -1)</c>.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="lowerValue">lower portion of the range (inclusive).</param>
    /// <param name="upperValue">upper portion of the range (inclusive).</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, long lowerValue, long upperValue)
    {
        return NewRangeQuery(field, new long[] { lowerValue }, new long[] { upperValue });
    }

    /// <summary>
    /// <para>
    /// Create a range query for n-dimensional long values.
    /// </para>
    /// <para>
    /// You can have half-open ranges (which are in fact &lt;/≤ or &gt;/≥ queries) by setting
    /// <c>lowerValue[i] = long.MinValue</c> or <c>upperValue[i] = long.MaxValue</c>.
    /// </para>
    /// <para>
    /// Ranges are inclusive. For exclusive ranges, pass <c>Math.addExact(lowerValue[i], 1)</c> or
    /// <c>Math.addExact(upperValue[i], -1)</c>.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="lowerValue">lower portion of the range (inclusive). must not be <c>null</c>.</param>
    /// <param name="upperValue">upper portion of the range (inclusive). must not be <c>null</c>.</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null, if <c>lowerValue</c> is null, if
    ///     <c>upperValue</c> is null, or if <c>lowerValue.length != upperValue.length</c></exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, long[] lowerValue, long[] upperValue)
    {
        PointRangeQuery.CheckArgs(field, lowerValue, upperValue);
        return new AnonymousPointRangeQuery(field, Pack(lowerValue).Bytes, Pack(upperValue).Bytes, lowerValue.Length);
    }

    private sealed class AnonymousPointRangeQuery : PointRangeQuery
    {
        public AnonymousPointRangeQuery(string field, byte[] lowerPoint, byte[] upperPoint, int numDims) : base(field, lowerPoint, upperPoint, numDims)
        {
        }

        protected override string ToString(int dimension, byte[] value)
        {
            return Convert.ToString(DecodeDimension(value, 0), CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Create a query matching any of the specified 1D values. This is the points equivalent of <c>TermsQuery</c>.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="values">all values to match</param>
    public static Query NewSetQuery(string field, params long[] values)
    {
        // Don't unexpectedly change the user's incoming values array:
        long[] sortedValues = (long[])values.Clone();
        Arrays.Sort(sortedValues);
        BytesRef encoded = new BytesRef(new byte[sizeof(long)]);
        return new AnonymousPointInSetQuery(field, 1, sizeof(long), new AnonymousStream(sortedValues, encoded));
    }

    private sealed class AnonymousPointInSetQuery : PointInSetQuery
    {
        public AnonymousPointInSetQuery(string field, int numDims, int bytesPerDim, Stream packedPoints) : base(field, numDims, bytesPerDim, packedPoints)
        {
        }

        protected override string ToString(byte[] value)
        {
            if (Asserts.Enabled && !(value.Length == sizeof(long)))
                throw new InvalidOperationException("value.length==sizeof(long) ");
            return Convert.ToString(DecodeDimension(value, 0), CultureInfo.InvariantCulture);
        }
    }

    private sealed class AnonymousStream : PointInSetQuery.Stream
    {
        internal int upto;
        private long[] sortedValues;
        private BytesRef encoded;

        public AnonymousStream(long[] sortedValues, BytesRef encoded)
        {
            this.sortedValues = sortedValues;
            this.encoded = encoded;
        }

        public override BytesRef Next()
        {
            if (upto == sortedValues.Length)
            {
                return null;
            }
            else
            {
                EncodeDimension(sortedValues[upto], encoded.Bytes, 0);
                upto++;
                return encoded;
            }
        }
    }

    /// <summary>
    /// Create a query matching any of the specified 1D values. This is the points equivalent of <c>TermsQuery</c>.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="values">all values to match</param>
    public static Query NewSetQuery(string field, ICollection<long> values)
    {
        long[] boxed = values.ToArray();
        long[] unboxed = new long[boxed.Length];
        for (int i = 0; i < boxed.Length; i++)
        {
            unboxed[i] = boxed[i];
        }

        return NewSetQuery(field, unboxed);
    }
}
