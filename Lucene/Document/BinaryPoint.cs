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

namespace Lucene.Document;
public sealed class BinaryPoint : Lucene.Document.Field
{
    private static FieldType GetType(byte[][] point)
    {
        if (point == null)
        {
            throw new ArgumentException("point must not be null");
        }

        if (point.Length == 0)
        {
            throw new ArgumentException("point must not be 0 dimensions");
        }

        int bytesPerDim = -1;
        for (int i = 0; i < point.Length; i++)
        {
            byte[] oneDim = point[i];
            if (oneDim == null)
            {
                throw new ArgumentException("point must not have null values");
            }

            if (oneDim.Length == 0)
            {
                throw new ArgumentException("point must not have 0-length values");
            }

            if (bytesPerDim == -1)
            {
                bytesPerDim = oneDim.Length;
            }
            else if (bytesPerDim != oneDim.Length)
            {
                throw new ArgumentException("all dimensions must have same bytes length; got " + bytesPerDim + " and " + oneDim.Length);
            }
        }

        return GetType(point.Length, bytesPerDim);
    }

    private static FieldType GetType(int numDims, int bytesPerDim)
    {
        FieldType type = new FieldType();
        type.SetDimensions(numDims, bytesPerDim);
        type.Freeze();
        return type;
    }

    private static BytesRef Pack(params byte[][] point)
    {
        if (point == null)
        {
            throw new ArgumentException("point must not be null");
        }

        if (point.Length == 0)
        {
            throw new ArgumentException("point must not be 0 dimensions");
        }

        if (point.Length == 1)
        {
            return new BytesRef(point[0]);
        }

        int bytesPerDim = -1;
        foreach (byte[] dim in point)
        {
            if (dim == null)
            {
                throw new ArgumentException("point must not have null values");
            }

            if (bytesPerDim == -1)
            {
                if (dim.Length == 0)
                {
                    throw new ArgumentException("point must not have 0-length values");
                }

                bytesPerDim = dim.Length;
            }
            else if (dim.Length != bytesPerDim)
            {
                throw new ArgumentException("all dimensions must have same bytes length; got " + bytesPerDim + " and " + dim.Length);
            }
        }

        byte[] packed = new byte[bytesPerDim * point.Length];
        for (int i = 0; i < point.Length; i++)
        {
            Array.Copy(point[i], 0, packed, i * bytesPerDim, bytesPerDim);
        }

        return new BytesRef(packed);
    }

    /// <summary>
    /// General purpose API: creates a new BinaryPoint, indexing the provided N-dimensional binary
    /// point.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "point">byte[][] value</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public BinaryPoint(string name, params byte[][] point) : base(name, Pack(point), GetType(point))
    {
    }

    /// <summary>
    /// Expert API
    /// </summary>
    public BinaryPoint(string name, byte[] packedPoint, IndexableFieldType type) : base(name, packedPoint, type)
    {
        if (packedPoint.Length != type.PointDimensionCount() * type.PointNumBytes())
        {
            throw new ArgumentException("packedPoint is length=" + packedPoint.Length + " but type.pointDimensionCount()=" + type.PointDimensionCount() + " and type.pointNumBytes()=" + type.PointNumBytes());
        }
    }

    // static methods for generating queries
    /// <summary>
    /// Create a query for matching an exact binary value.
    /// 
    /// <p>This is for simple one-dimension points, for multidimensional points use {@link
    /// #newRangeQuery(String, byte[][], byte[][])} instead.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "value">binary value</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null or {@code value} is null</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, byte[] value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// Create a range query for binary values.
    /// 
    /// <p>This is for simple one-dimension ranges, for multidimensional ranges use {@link
    /// #newRangeQuery(String, byte[][], byte[][])} instead.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "lowerValue">lower portion of the range (inclusive). must not be {@code null}</param>
    /// <param name = "upperValue">upper portion of the range (inclusive). must not be {@code null}</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, if {@code lowerValue} is null, or if
    ///     {@code upperValue} is null</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, byte[] lowerValue, byte[] upperValue)
    {
        PointRangeQuery.CheckArgs(field, lowerValue, upperValue);
        return NewRangeQuery(field, new byte[][] { lowerValue }, new byte[][] { upperValue });
    }

    /// <summary>
    /// Create a range query for n-dimensional binary values.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "lowerValue">lower portion of the range (inclusive). must not be null.</param>
    /// <param name = "upperValue">upper portion of the range (inclusive). must not be null.</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, if {@code lowerValue} is null, if
    ///     {@code upperValue} is null, or if {@code lowerValue.length != upperValue.length}</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, byte[][] lowerValue, byte[][] upperValue)
    {
        return new AnonymousPointRangeQuery(field, Pack(lowerValue).bytes, Pack(upperValue).bytes, lowerValue.Length);
    }

    private sealed class AnonymousPointRangeQuery : PointRangeQuery
    {
        public AnonymousPointRangeQuery(string field, byte[] lowerPoint, byte[] upperPoint, int numDims) : base(field, lowerPoint, upperPoint, numDims)
        {
        }

        protected override string ToString(int dimension, byte[] value)
        {
            if (Asserts.Enabled && !(value != null))
                throw new InvalidOperationException("value!=null");
            StringBuilder sb = new StringBuilder();
            sb.Append("binary(");
            for (int i = 0; i < value.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(' ');
                }

                sb.Append(Integer.ToHexString(value[i] & 0xFF));
            }

            sb.Append(')');
            return sb.ToString();
        }
    }

    /// <summary>
    /// Create a query matching any of the specified 1D values. This is the points equivalent of {@code
    /// TermsQuery}.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "values">all values to match</param>
    public static Query NewSetQuery(string field, params byte[][] values)
    {
        // Make sure all byte[] have the same length
        int bytesPerDim = -1;
        foreach (byte[] value in values)
        {
            if (bytesPerDim == -1)
            {
                bytesPerDim = value.Length;
            }
            else if (value.Length != bytesPerDim)
            {
                throw new ArgumentException("all byte[] must be the same length, but saw " + bytesPerDim + " and " + value.Length);
            }
        }

        if (bytesPerDim == -1)
        {
            // There are no points, and we cannot guess the bytesPerDim here, so we return an equivalent
            // query:
            return new MatchNoDocsQuery("empty BinaryPoint.newSetQuery");
        }

        // Don't unexpectedly change the user's incoming values array:
        byte[][] sortedValues = (byte[][])values.Clone();
        DummyArrays.Sort(sortedValues, WrapperUtils.Create<byte[]>((a, b) => DummyArrays.CompareUnsigned(a, 0, a.Length, b, 0, b.Length)));
        BytesRef encoded = new BytesRef(new byte[bytesPerDim]);
        return new AnonymousPointInSetQuery(field, 1, bytesPerDim, new AnonymousStream(sortedValues, encoded));
    }

    private sealed class AnonymousPointInSetQuery : PointInSetQuery
    {
        public AnonymousPointInSetQuery(string field, int numDims, int bytesPerDim, Stream packedPoints) : base(field, numDims, bytesPerDim, packedPoints)
        {
        }

        protected override string ToString(byte[] value)
        {
            return new BytesRef(value).ToString();
        }
    }

    private sealed class AnonymousStream : PointInSetQuery.Stream
    {
        internal int upto;
        private byte[][] sortedValues;
        private BytesRef encoded;

        public AnonymousStream(byte[][] sortedValues, BytesRef encoded)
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
                encoded.bytes = sortedValues[upto];
                upto++;
                return encoded;
            }
        }
    }
}