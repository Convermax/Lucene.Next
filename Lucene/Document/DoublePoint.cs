using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using Number = System.DummyNumber;
using System.Globalization;

namespace Lucene.Document;
public sealed class DoublePoint : Lucene.Document.Field
{
    /// <summary>
    /// Return the least double that compares greater than {@code d} consistently with {@link
    /// Double#compare}. The only difference with {@link Math#nextUp(double)} is that this method
    /// returns {@code +0d} when the argument is {@code -0d}.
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
    /// Return the greatest double that compares less than {@code d} consistently with {@link
    /// Double#compare}. The only difference with {@link Math#nextDown(double)} is that this method
    /// returns {@code -0d} when the argument is {@code +0d}.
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
        if (type.PointDimensionCount() != point.Length)
        {
            throw new ArgumentException("this field (name=" + name + ") uses " + type.PointDimensionCount() + " dimensions; cannot change to (incoming) " + point.Length + " dimensions");
        }

        fieldsData = Pack(point);
    }

    public override void SetBytesValue(BytesRef bytes)
    {
        throw new ArgumentException("cannot change value type from double to BytesRef");
    }

    public override Number NumericValue()
    {
        if (type.PointDimensionCount() != 1)
        {
            throw new InvalidOperationException("this field (name=" + name + ") uses " + type.PointDimensionCount() + " dimensions; cannot convert to a single numeric value");
        }

        BytesRef bytes = (BytesRef)(fieldsData);
        if (!(bytes.length == sizeof(double)))
            throw new InvalidOperationException("bytes.length==sizeof(double)");
        return DecodeDimension(bytes.bytes, bytes.offset);
    }

    /// <summary>
    /// Pack a double point into a BytesRef
    /// </summary>
    /// <param name = "point">double[] value</param>
    /// <exception cref = "IllegalArgumentException">is the value is null or of zero length</exception>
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
    /// <param name = "name">field name</param>
    /// <param name = "point">double[] value</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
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
        BytesRef bytes = (BytesRef)(fieldsData);
        for (int dim = 0; dim < type.PointDimensionCount(); dim++)
        {
            if (dim > 0)
            {
                result.Append(',');
            }

            result.Append(DecodeDimension(bytes.bytes, bytes.offset + dim * sizeof(double)).ToString("F1", CultureInfo.InvariantCulture));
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
    /// Create a query for matching an exact double value.
    /// 
    /// <p>This is for simple one-dimension points, for multidimensional points use {@link
    /// #newRangeQuery(String, double[], double[])} instead.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "value">double value</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, double value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// Create a range query for double values.
    /// 
    /// <p>This is for simple one-dimension ranges, for multidimensional ranges use {@link
    /// #newRangeQuery(String, double[], double[])} instead.
    /// 
    /// <p>You can have half-open ranges (which are in fact &lt;/&le; or &gt;/&ge; queries) by setting
    /// {@code lowerValue = double.NegativeInfinity} or {@code upperValue = double.PositiveInfinity}.
    /// 
    /// <p>Ranges are inclusive. For exclusive ranges, pass {@link #nextUp(double) nextUp(lowerValue)}
    /// or {@link #nextDown(double) nextDown(upperValue)}.
    /// 
    /// <p>Range comparisons are consistent with {@link Double#compareTo(Double)}.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "lowerValue">lower portion of the range (inclusive).</param>
    /// <param name = "upperValue">upper portion of the range (inclusive).</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null.</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, double lowerValue, double upperValue)
    {
        return NewRangeQuery(field, new double[] { lowerValue }, new double[] { upperValue });
    }

    /// <summary>
    /// Create a range query for n-dimensional double values.
    /// 
    /// <p>You can have half-open ranges (which are in fact &lt;/&le; or &gt;/&ge; queries) by setting
    /// {@code lowerValue[i] = double.NegativeInfinity} or {@code upperValue[i] =
    /// double.PositiveInfinity}.
    /// 
    /// <p>Ranges are inclusive. For exclusive ranges, pass {@code Math#nextUp(lowerValue[i])} or
    /// {@code Math.nextDown(upperValue[i])}.
    /// 
    /// <p>Range comparisons are consistent with {@link Double#compareTo(Double)}.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "lowerValue">lower portion of the range (inclusive). must not be {@code null}.</param>
    /// <param name = "upperValue">upper portion of the range (inclusive). must not be {@code null}.</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, if {@code lowerValue} is null, if
    ///     {@code upperValue} is null, or if {@code lowerValue.length != upperValue.length}</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, double[] lowerValue, double[] upperValue)
    {
        PointRangeQuery.CheckArgs(field, lowerValue, upperValue);
        return new AnonymousPointRangeQuery(field, Pack(lowerValue).bytes, Pack(upperValue).bytes, lowerValue.Length);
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
    /// Create a query matching any of the specified 1D values. This is the points equivalent of {@code
    /// TermsQuery}.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "values">all values to match</param>
    public static Query NewSetQuery(string field, params double[] values)
    {
        // Don't unexpectedly change the user's incoming values array:
        double[] sortedValues = (double[])values.Clone();
        DummyArrays.Sort(sortedValues);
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
            if (!(value.Length == sizeof(double)))
                throw new InvalidOperationException("value.length==sizeof(double)");
            return Convert.ToString(DecodeDimension(value, 0), CultureInfo.InvariantCulture);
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
                EncodeDimension(sortedValues[upto], encoded.bytes, 0);
                upto++;
                return encoded;
            }
        }
    }

    /// <summary>
    /// Create a query matching any of the specified 1D values. This is the points equivalent of {@code
    /// TermsQuery}.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "values">all values to match</param>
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