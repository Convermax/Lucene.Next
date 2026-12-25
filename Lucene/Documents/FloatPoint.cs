using System.Text;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// An indexed <c>float</c> field for fast range filters. If you also need to store the value, you
/// should add a separate <see cref="StoredField"/> instance.
/// </para>
/// <para>
/// Finding all documents within an N-dimensional at search time is efficient. Multiple values for
/// the same field in one document is allowed.
/// </para>
/// <para>
/// This field defines static factory methods for creating common queries:
/// </para>
/// <list type="bullet">
/// <item><description><c>NewExactQuery(string, float)</c> for matching an exact 1D point.</description></item>
/// <item><description><c>NewSetQuery(string, float[])</c> for matching a set of 1D values.</description></item>
/// <item><description><c>NewRangeQuery(string, float, float)</c> for matching a 1D range.</description></item>
/// <item><description><c>NewRangeQuery(string, float[], float[])</c> for matching points/ranges in
///       n-dimensional space.</description></item>
/// </list>
/// </summary>
/// <seealso cref="PointValues"/>
public sealed class FloatPoint : Field
{
    /// <summary>
    /// Return the least float that compares greater than <c>f</c> consistently with <c>float.Compare</c>. The only difference with <c>Math.NextUp(float)</c> is that this method returns
    /// <c>+0f</c> when the argument is <c>-0f</c>.
    /// </summary>
    public static float NextUp(float f)
    {
        if (FloatUtils.FloatToIntBits(f) == int.MinValue)
        {
            // -0f
            return +0F;
        }

        return FloatUtils.NextUp(f);
    }

    /// <summary>
    /// Return the greatest float that compares less than <c>f</c> consistently with <c>float.Compare</c>. The only difference with <c>Math.NextDown(float)</c> is that this method
    /// returns <c>-0f</c> when the argument is <c>+0f</c>.
    /// </summary>
    public static float NextDown(float f)
    {
        if (FloatUtils.FloatToIntBits(f) == 0)
        {
            // +0f
            return -0F;
        }

        return FloatUtils.NextDown(f);
    }

    private static FieldType GetType(int numDims)
    {
        FieldType type = new FieldType();
        type.SetDimensions(numDims, sizeof(float));
        type.Freeze();
        return type;
    }

    public override void SetFloatValue(float value)
    {
        SetFloatValues(value);
    }

    /// <summary>
    /// Change the values of this field
    /// </summary>
    public void SetFloatValues(params float[] point)
    {
        if (type.PointDimensionCount != point.Length)
        {
            throw new ArgumentException("this field (name=" + name + ") uses " + type.PointDimensionCount + " dimensions; cannot change to (incoming) " + point.Length + " dimensions");
        }

        fieldsData = Pack(point);
    }

    public override void SetBytesValue(BytesRef bytes)
    {
        throw new ArgumentException("cannot change value type from float to BytesRef");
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
            if (Asserts.Enabled && !(bytes.Length == sizeof(float)))
                throw new InvalidOperationException("bytes.length==sizeof(float)");
            return DecodeDimension(bytes.Bytes, bytes.Offset);
        }
    }

    /// <summary>
    /// Pack a float point into a BytesRef
    /// </summary>
    /// <param name="point">float[] value</param>
    /// <exception cref="ArgumentException">is the value is null or of zero length</exception>
    public static BytesRef Pack(params float[] point)
    {
        if (point == null)
        {
            throw new ArgumentException("point must not be null");
        }

        if (point.Length == 0)
        {
            throw new ArgumentException("point must not be 0 dimensions");
        }

        byte[] packed = new byte[point.Length * sizeof(float)];
        for (int dim = 0; dim < point.Length; dim++)
        {
            EncodeDimension(point[dim], packed, dim * sizeof(float));
        }

        return new BytesRef(packed);
    }

    /// <summary>
    /// Creates a new FloatPoint, indexing the provided N-dimensional float point.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="point">float[] value</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public FloatPoint(string name, params float[] point) : base(name, Pack(point), GetType(point.Length))
    {
    }

    public FloatPoint(string name, float[] point, IIndexableFieldType type) : base(name, Pack(point), type)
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

            result.Append(JavaText.Format(DecodeDimension(bytes.Bytes, bytes.Offset + dim * sizeof(float))));
        }

        result.Append('>');
        return result.ToString();
    }

    // public helper methods (e.g. for queries)
    /// <summary>
    /// Encode single float dimension
    /// </summary>
    public static void EncodeDimension(float value, byte[] dest, int offset)
    {
        NumericUtils.IntToSortableBytes(NumericUtils.FloatToSortableInt(value), dest, offset);
    }

    /// <summary>
    /// Decode single float dimension
    /// </summary>
    public static float DecodeDimension(byte[] value, int offset)
    {
        return NumericUtils.SortableIntToFloat(NumericUtils.SortableBytesToInt(value, offset));
    }

    // static methods for generating queries
    /// <summary>
    /// <para>
    /// Create a query for matching an exact float value.
    /// </para>
    /// <para>
    /// This is for simple one-dimension points, for multidimensional points use <see cref="NewRangeQuery(string, float[], float[])"/> instead.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="value">float value</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, float value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// <para>
    /// Create a range query for float values.
    /// </para>
    /// <para>
    /// This is for simple one-dimension ranges, for multidimensional ranges use <see cref="NewRangeQuery(string, float[], float[])"/> instead.
    /// </para>
    /// <para>
    /// You can have half-open ranges (which are in fact &lt;/≤ or &gt;/≥ queries) by setting
    /// <c>lowerValue = float.NegativeInfinity</c> or <c>upperValue = float.PositiveInfinity</c>.
    /// </para>
    /// <para>
    /// Ranges are inclusive. For exclusive ranges, pass <see cref="NextUp(float)">nextUp(lowerValue)</see>
    /// or <see cref="NextUp(float)">nextDown(upperValue)</see>.
    /// </para>
    /// <para>
    /// Range comparisons are consistent with <c>float.CompareTo(float)</c>.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="lowerValue">lower portion of the range (inclusive).</param>
    /// <param name="upperValue">upper portion of the range (inclusive).</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, float lowerValue, float upperValue)
    {
        return NewRangeQuery(field, new float[] { lowerValue }, new float[] { upperValue });
    }

    /// <summary>
    /// <para>
    /// Create a range query for n-dimensional float values.
    /// </para>
    /// <para>
    /// You can have half-open ranges (which are in fact &lt;/≤ or &gt;/≥ queries) by setting
    /// <c>lowerValue[i] = float.NegativeInfinity</c> or <c>upperValue[i] = float.PositiveInfinity</c>.
    /// </para>
    /// <para>
    /// Ranges are inclusive. For exclusive ranges, pass <c>Math#nextUp(lowerValue[i])</c> or
    /// <c>Math.nextDown(upperValue[i])</c>.
    /// </para>
    /// <para>
    /// Range comparisons are consistent with <c>float.CompareTo(float)</c>.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="lowerValue">lower portion of the range (inclusive). must not be <c>null</c>.</param>
    /// <param name="upperValue">upper portion of the range (inclusive). must not be <c>null</c>.</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null, if <c>lowerValue</c> is null, if
    ///     <c>upperValue</c> is null, or if <c>lowerValue.length != upperValue.length</c></exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, float[] lowerValue, float[] upperValue)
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
    public static Query NewSetQuery(string field, params float[] values)
    {
        // Don't unexpectedly change the user's incoming values array:
        float[] sortedValues = (float[])values.Clone();
        Arrays.Sort(sortedValues);
        BytesRef encoded = new BytesRef(new byte[sizeof(float)]);
        return new AnonymousPointInSetQuery(field, 1, sizeof(float), new AnonymousStream(sortedValues, encoded));
    }

    private sealed class AnonymousPointInSetQuery : PointInSetQuery
    {
        public AnonymousPointInSetQuery(string field, int numDims, int bytesPerDim, Stream packedPoints) : base(field, numDims, bytesPerDim, packedPoints)
        {
        }

        protected override string ToString(byte[] value)
        {
            if (Asserts.Enabled && !(value.Length == sizeof(float)))
                throw new InvalidOperationException("value.length==sizeof(float)");
            return JavaText.Format(DecodeDimension(value, 0));
        }
    }

    private sealed class AnonymousStream : PointInSetQuery.Stream
    {
        internal int upto;
        private float[] sortedValues;
        private BytesRef encoded;

        public AnonymousStream(float[] sortedValues, BytesRef encoded)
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
    public static Query NewSetQuery(string field, ICollection<float> values)
    {
        float[] boxed = values.ToArray();
        float[] unboxed = new float[boxed.Length];
        for (int i = 0; i < boxed.Length; i++)
        {
            unboxed[i] = boxed[i];
        }

        return NewSetQuery(field, unboxed);
    }
}
