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

namespace Lucene.Document;
public class InetAddressRange : Lucene.Document.Field
{
    /// <summary>
    /// The number of bytes per dimension : sync w/ {@code InetAddressPoint}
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
    /// <param name = "name">field name. must not be null.</param>
    /// <param name = "min">range min value; defined as an {@code InetAddress}</param>
    /// <param name = "max">range max value; defined as an {@code InetAddress}</param>
    public InetAddressRange(string name, IPAddress min, IPAddress max) : base(name, TYPE)
    {
        SetRangeValues(min, max);
    }

    /// <summary>
    /// Change (or set) the min/max values of the field.
    /// </summary>
    /// <param name = "min">range min value; defined as an {@code InetAddress}</param>
    /// <param name = "max">range max value; defined as an {@code InetAddress}</param>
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
            bytes = ((BytesRef)(fieldsData)).bytes;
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
        if (DummyArrays.CompareUnsigned(minEncoded, 0, BYTES, maxEncoded, 0, BYTES) > 0)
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
    /// Create a query for matching indexed ip ranges that {@code INTERSECT} the defined range.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "min">range min value; provided as an {@code InetAddress}</param>
    /// <param name = "max">range max value; provided as an {@code InetAddress}</param>
    /// <returns>query for matching intersecting ranges (overlap, within, crosses, or contains)</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code min} or {@code max} is
    ///     invalid</exception>
    public static Query NewIntersectsQuery(string field, IPAddress min, IPAddress max)
    {
        return NewRelationQuery(field, min, max, QueryType.INTERSECTS);
    }

    /// <summary>
    /// Create a query for matching indexed ip ranges that {@code CONTAINS} the defined range.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "min">range min value; provided as an {@code InetAddress}</param>
    /// <param name = "max">range max value; provided as an {@code InetAddress}</param>
    /// <returns>query for matching intersecting ranges (overlap, within, crosses, or contains)</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code min} or {@code max} is
    ///     invalid</exception>
    public static Query NewContainsQuery(string field, IPAddress min, IPAddress max)
    {
        return NewRelationQuery(field, min, max, QueryType.CONTAINS);
    }

    /// <summary>
    /// Create a query for matching indexed ip ranges that are {@code WITHIN} the defined range.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "min">range min value; provided as an {@code InetAddress}</param>
    /// <param name = "max">range max value; provided as an {@code InetAddress}</param>
    /// <returns>query for matching intersecting ranges (overlap, within, crosses, or contains)</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code min} or {@code max} is
    ///     invalid</exception>
    public static Query NewWithinQuery(string field, IPAddress min, IPAddress max)
    {
        return NewRelationQuery(field, min, max, QueryType.WITHIN);
    }

    /// <summary>
    /// Create a query for matching indexed ip ranges that {@code CROSS} the defined range.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "min">range min value; provided as an {@code InetAddress}</param>
    /// <param name = "max">range max value; provided as an {@code InetAddress}</param>
    /// <returns>query for matching intersecting ranges (overlap, within, crosses, or contains)</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code min} or {@code max} is
    ///     invalid</exception>
    public static Query NewCrossesQuery(string field, IPAddress min, IPAddress max)
    {
        return NewRelationQuery(field, min, max, QueryType.CROSSES);
    }

    /// <summary>
    /// helper method for creating the desired relational query
    /// </summary>
    private static Query NewRelationQuery(string field, IPAddress min, IPAddress max, Lucene.Document.RangeFieldQuery.QueryType relation)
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