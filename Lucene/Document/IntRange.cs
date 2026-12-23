using static Lucene.Document.RangeFieldQuery;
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
using System.Globalization;

namespace Lucene.Document;
public class IntRange : Lucene.Document.Field
{
    /// <summary>
    /// stores integer values so number of bytes is 4
    /// </summary>
    public static readonly int BYTES = sizeof(int);
    /// <summary>
    /// Create a new IntRange type, from min/max parallel arrays
    /// </summary>
    /// <param name = "name">field name. must not be null.</param>
    /// <param name = "min">range min values; each entry is the min value for the dimension</param>
    /// <param name = "max">range max values; each entry is the max value for the dimension</param>
    public IntRange(string name, int[] min, int[] max) : base(name, GetType(min.Length))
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
            throw new ArgumentException("IntRange does not support greater than 4 dimensions");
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
    /// <param name = "min">array of min values. (accepts {@code Integer.NEGATIVE_INFINITY})</param>
    /// <param name = "max">array of max values. (accepts {@code Integer.POSITIVE_INFINITY})</param>
    /// <exception cref = "IllegalArgumentException">if {@code min} or {@code max} is invalid</exception>
    public virtual void SetRangeValues(int[] min, int[] max)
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
            bytes = ((BytesRef)(fieldsData)).bytes;
        }

        VerifyAndEncode(min, max, bytes);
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

        if (min.Length > 4)
        {
            throw new ArgumentException("IntRange does not support greater than 4 dimensions");
        }
    }

    /// <summary>
    /// Encodes the min, max ranges into a byte array
    /// </summary>
    internal static byte[] Encode(int[] min, int[] max)
    {
        CheckArgs(min, max);
        byte[] b = new byte[BYTES * 2 * min.Length];
        VerifyAndEncode(min, max, b);
        return b;
    }

    /// <summary>
    /// encode the ranges into a sortable byte array ({@code double.NaN} not allowed)
    /// 
    /// <p>example for 4 dimensions (8 bytes per dimension value): minD1 ... minD4 | maxD1 ... maxD4
    /// </summary>
    internal static void VerifyAndEncode(int[] min, int[] max, byte[] bytes)
    {
        for (int d = 0, i = 0, j = min.Length * BYTES; d < min.Length; ++d, i += BYTES, j += BYTES)
        {
            if (double.IsNaN(min[d]))
            {
                throw new ArgumentException("invalid min value (" + double.NaN + ")" + " in IntRange");
            }

            if (double.IsNaN(max[d]))
            {
                throw new ArgumentException("invalid max value (" + double.NaN + ")" + " in IntRange");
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
    private static void Encode(int val, byte[] bytes, int offset)
    {
        NumericUtils.IntToSortableBytes(val, bytes, offset);
    }

    /// <summary>
    /// Get the min value for the given dimension
    /// </summary>
    /// <param name = "dimension">the dimension, always positive</param>
    /// <returns>the decoded min value</returns>
    public virtual int GetMin(int dimension)
    {
        Objects.CheckIndex(dimension, type.PointDimensionCount() / 2);
        return DecodeMin(((BytesRef)(fieldsData)).bytes, dimension);
    }

    /// <summary>
    /// Get the max value for the given dimension
    /// </summary>
    /// <param name = "dimension">the dimension, always positive</param>
    /// <returns>the decoded max value</returns>
    public virtual int GetMax(int dimension)
    {
        Objects.CheckIndex(dimension, type.PointDimensionCount() / 2);
        return DecodeMax(((BytesRef)(fieldsData)).bytes, dimension);
    }

    /// <summary>
    /// decodes the min value (for the defined dimension) from the encoded input byte array
    /// </summary>
    internal static int DecodeMin(byte[] b, int dimension)
    {
        int offset = dimension * BYTES;
        return NumericUtils.SortableBytesToInt(b, offset);
    }

    /// <summary>
    /// decodes the max value (for the defined dimension) from the encoded input byte array
    /// </summary>
    internal static int DecodeMax(byte[] b, int dimension)
    {
        int offset = b.Length / 2 + dimension * BYTES;
        return NumericUtils.SortableBytesToInt(b, offset);
    }

    /// <summary>
    /// Create a query for matching indexed ranges that intersect the defined range.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "min">array of min values. (accepts {@code int.MinValue})</param>
    /// <param name = "max">array of max values. (accepts {@code int.MaxValue})</param>
    /// <returns>query for matching intersecting ranges (overlap, within, or contains)</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code min} or {@code max} is
    ///     invalid</exception>
    public static Query NewIntersectsQuery(string field, int[] min, int[] max)
    {
        return NewRelationQuery(field, min, max, QueryType.INTERSECTS);
    }

    /// <summary>
    /// Create a query for matching indexed ranges that contain the defined range.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "min">array of min values. (accepts {@code int.MinValue})</param>
    /// <param name = "max">array of max values. (accepts {@code int.MaxValue})</param>
    /// <returns>query for matching ranges that contain the defined range</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code min} or {@code max} is
    ///     invalid</exception>
    public static Query NewContainsQuery(string field, int[] min, int[] max)
    {
        return NewRelationQuery(field, min, max, QueryType.CONTAINS);
    }

    /// <summary>
    /// Create a query for matching indexed ranges that are within the defined range.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "min">array of min values. (accepts {@code int.MinValue})</param>
    /// <param name = "max">array of max values. (accepts {@code int.MaxValue})</param>
    /// <returns>query for matching ranges within the defined range</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code min} or {@code max} is
    ///     invalid</exception>
    public static Query NewWithinQuery(string field, int[] min, int[] max)
    {
        return NewRelationQuery(field, min, max, QueryType.WITHIN);
    }

    /// <summary>
    /// Create a query for matching indexed ranges that cross the defined range. A CROSSES is defined
    /// as any set of ranges that are not disjoint and not wholly contained by the query. Effectively,
    /// its the complement of union(WITHIN, DISJOINT).
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "min">array of min values. (accepts {@code int.MinValue})</param>
    /// <param name = "max">array of max values. (accepts {@code int.MaxValue})</param>
    /// <returns>query for matching ranges within the defined range</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code min} or {@code max} is
    ///     invalid</exception>
    public static Query NewCrossesQuery(string field, int[] min, int[] max)
    {
        return NewRelationQuery(field, min, max, QueryType.CROSSES);
    }

    /// <summary>
    /// helper method for creating the desired relational query
    /// </summary>
    private static Query NewRelationQuery(string field, int[] min, int[] max, Lucene.Document.RangeFieldQuery.QueryType relation)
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
            return IntRange.ToString(ranges, dimension);
        }
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(GetType().GetSimpleName());
        sb.Append(" <");
        sb.Append(name);
        sb.Append(':');
        byte[] b = ((BytesRef)(fieldsData)).bytes;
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
        return "[" + Convert.ToString(DecodeMin(ranges, dimension), CultureInfo.InvariantCulture) + " : " + Convert.ToString(DecodeMax(ranges, dimension), CultureInfo.InvariantCulture) + "]";
    }
}