using System.Text;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// An indexed <c>double</c> field for fast range filters. If you also need to store the value, you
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
/// <item><description><c>NewExactQuery(string, double)</c> for matching an exact 1D point.</description></item>
/// <item><description><c>NewSetQuery(string, double[])</c> for matching a set of 1D values.</description></item>
/// <item><description><c>NewRangeQuery(string, double, double)</c> for matching a 1D range.</description></item>
/// <item><description><c>NewRangeQuery(string, double[], double[])</c> for matching points/ranges in
///       n-dimensional space.</description></item>
/// </list>
/// </summary>
/// <seealso cref="Lucene.Index.PointValues"/>
public sealed class DoublePoint : Field
{
    /// <summary>
    /// Return the least double that compares greater than <c>d</c> consistently with <c>double.Compare</c>. The only difference with <c>Math.NextUp(double)</c> is that this method
    /// returns <c>+0d</c> when the argument is <c>-0d</c>.
    /// </summary>
    public static double NextUp(double d)
    {
        if (DoubleUtils.DoubleToInt64Bits(d) == unchecked((long)0x8000000000000000))
        {
            // -0d
            return +0D;
        }

        return MathUtils.NextUp(d);
    }

    /// <summary>
    /// Return the greatest double that compares less than <c>d</c> consistently with <c>double.Compare</c>. The only difference with <c>Math.NextDown(double)</c> is that this method
    /// returns <c>-0d</c> when the argument is <c>+0d</c>.
    /// </summary>
    public static double NextDown(double d)
    {
        if (DoubleUtils.DoubleToInt64Bits(d) == 0)
        {
            // +0d
            return -0F;
        }

        return MathUtils.NextDown(d);
    }

    private static FieldType GetType(int numDims)
    {
        FieldType type = new FieldType();
        type.SetDimensions(numDims, sizeof(double));
        type.Freeze();
        return type;
    }

    public override void SetDoubleValue(double value)
    {
        SetDoubleValues(value);
    }

    /// <summary>
    /// Change the values of this field
    /// </summary>
    public void SetDoubleValues(params double[] point)
    {
        if (type.PointDimensionCount != point.Length)
        {
            throw new ArgumentException("this field (name=" + name + ") uses " + type.PointDimensionCount + " dimensions; cannot change to (incoming) " + point.Length + " dimensions");
        }

        fieldsData = Pack(point);
    }

    public override void SetBytesValue(BytesRef bytes)
    {
        throw new ArgumentException("cannot change value type from double to BytesRef");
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
            if (Asserts.Enabled && !(bytes.Length == sizeof(double)))
                throw new InvalidOperationException("bytes.length==sizeof(double)");
            return DecodeDimension(bytes.Bytes, bytes.Offset);
        }
    }

    /// <summary>
    /// Pack a double point into a BytesRef
    /// </summary>
    /// <param name="point">double[] value</param>
    /// <exception cref="ArgumentException">is the value is null or of zero length</exception>
    public static BytesRef Pack(params double[] point)
    {
        if (point == null)
        {
            throw new ArgumentException("point must not be null");
        }

        if (point.Length == 0)
        {
            throw new ArgumentException("point must not be 0 dimensions");
        }

        byte[] packed = new byte[point.Length * sizeof(double)];
        for (int dim = 0; dim < point.Length; dim++)
        {
            EncodeDimension(point[dim], packed, dim * sizeof(double));
        }

        return new BytesRef(packed);
    }

    /// <summary>
    /// Creates a new DoublePoint, indexing the provided N-dimensional double point.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="point">double[] value</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public DoublePoint(string name, params double[] point) : base(name, Pack(point), GetType(point.Length))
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

            result.Append(JavaText.Format(DecodeDimension(bytes.Bytes, bytes.Offset + dim * sizeof(double))));
        }

        result.Append('>');
        return result.ToString();
    }

    // public helper methods (e.g. for queries)
    /// <summary>
    /// Encode single double dimension
    /// </summary>
    public static void EncodeDimension(double value, byte[] dest, int offset)
    {
        NumericUtils.LongToSortableBytes(NumericUtils.DoubleToSortableLong(value), dest, offset);
    }

    /// <summary>
    /// Decode single double dimension
    /// </summary>
    public static double DecodeDimension(byte[] value, int offset)
    {
        return NumericUtils.SortableLongToDouble(NumericUtils.SortableBytesToLong(value, offset));
    }

    // static methods for generating queries
    /// <summary>
    /// <para>
    /// Create a query for matching an exact double value.
    /// </para>
    /// <para>
    /// This is for simple one-dimension points, for multidimensional points use <see cref="NewRangeQuery(string, double[], double[])"/> instead.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="value">double value</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, double value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// <para>
    /// Create a range query for double values.
    /// </para>
    /// <para>
    /// This is for simple one-dimension ranges, for multidimensional ranges use <see cref="NewRangeQuery(string, double[], double[])"/> instead.
    /// </para>
    /// <para>
    /// You can have half-open ranges (which are in fact &lt;/≤ or &gt;/≥ queries) by setting
    /// <c>lowerValue = double.NegativeInfinity</c> or <c>upperValue = double.PositiveInfinity</c>.
    /// </para>
    /// <para>
    /// Ranges are inclusive. For exclusive ranges, pass <see cref="NextUp(double)">nextUp(lowerValue)</see>
    /// or <see cref="NextDown(double)">nextDown(upperValue)</see>.
    /// </para>
    /// <para>
    /// Range comparisons are consistent with <c>double.CompareTo(double)</c>.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="lowerValue">lower portion of the range (inclusive).</param>
    /// <param name="upperValue">upper portion of the range (inclusive).</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, double lowerValue, double upperValue)
    {
        return NewRangeQuery(field, new double[] { lowerValue }, new double[] { upperValue });
    }

    /// <summary>
    /// <para>
    /// Create a range query for n-dimensional double values.
    /// </para>
    /// <para>
    /// You can have half-open ranges (which are in fact &lt;/≤ or &gt;/≥ queries) by setting
    /// <c>lowerValue[i] = double.NegativeInfinity</c> or <c>upperValue[i] = double.PositiveInfinity</c>.
    /// </para>
    /// <para>
    /// Ranges are inclusive. For exclusive ranges, pass <c>Math#nextUp(lowerValue[i])</c> or
    /// <c>Math.nextDown(upperValue[i])</c>.
    /// </para>
    /// <para>
    /// Range comparisons are consistent with <c>double.CompareTo(double)</c>.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="lowerValue">lower portion of the range (inclusive). must not be <c>null</c>.</param>
    /// <param name="upperValue">upper portion of the range (inclusive). must not be <c>null</c>.</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null, if <c>lowerValue</c> is null, if
    ///     <c>upperValue</c> is null, or if <c>lowerValue.length != upperValue.length</c></exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, double[] lowerValue, double[] upperValue)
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
            return JavaText.Format(DecodeDimension(value, 0));
        }
    }

    /// <summary>
    /// Create a query matching any of the specified 1D values. This is the points equivalent of <c>TermsQuery</c>.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="values">all values to match</param>
    public static Query NewSetQuery(string field, params double[] values)
    {
        // Don't unexpectedly change the user's incoming values array:
        double[] sortedValues = (double[])values.Clone();
        Arrays.Sort(sortedValues);
        BytesRef encoded = new BytesRef(new byte[sizeof(double)]);
        return new AnonymousPointInSetQuery(field, 1, sizeof(double), new AnonymousStream(sortedValues, encoded));
    }

    private sealed class AnonymousPointInSetQuery : PointInSetQuery
    {
        public AnonymousPointInSetQuery(string field, int numDims, int bytesPerDim, Stream packedPoints) : base(field, numDims, bytesPerDim, packedPoints)
        {
        }

        protected override string ToString(byte[] value)
        {
            if (Asserts.Enabled && !(value.Length == sizeof(double)))
                throw new InvalidOperationException("value.length==sizeof(double)");
            return JavaText.Format(DecodeDimension(value, 0));
        }
    }

    private sealed class AnonymousStream : PointInSetQuery.Stream
    {
        internal int upto;
        private double[] sortedValues;
        private BytesRef encoded;

        public AnonymousStream(double[] sortedValues, BytesRef encoded)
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
    public static Query NewSetQuery(string field, ICollection<double> values)
    {
        double[] boxed = values.ToArray();
        double[] unboxed = new double[boxed.Length];
        for (int i = 0; i < boxed.Length; i++)
        {
            unboxed[i] = boxed[i];
        }

        return NewSetQuery(field, unboxed);
    }
}
