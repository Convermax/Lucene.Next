using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Document;
public class XYPointField : Org.Apache.Lucene.Document.Field
{
    /// <summary>
    /// XYPoint is encoded as integer values so number of bytes is 4
    /// </summary>
    public static readonly int BYTES = sizeof(int);
    /// <summary>
    /// Type for an indexed XYPoint
    /// 
    /// <p>Each point stores two dimensions with 4 bytes per dimension.
    /// </summary>
    public static readonly FieldType TYPE = new FieldType();
    static XYPointField()
    {
        TYPE.SetDimensions(2, sizeof(int));
        TYPE.Freeze();
    }

    /// <summary>
    /// Change the values of this field
    /// </summary>
    /// <param name = "x">x value.</param>
    /// <param name = "y">y value.</param>
    public virtual void SetLocationValue(float x, float y)
    {
        byte[] bytes;
        if (fieldsData == null)
        {
            bytes = new byte[8];
            fieldsData = new BytesRef(bytes);
        }
        else
        {
            bytes = ((BytesRef)(fieldsData)).bytes;
        }

        int xEncoded = XYEncodingUtils.Encode(x);
        int yEncoded = XYEncodingUtils.Encode(y);
        NumericUtils.IntToSortableBytes(xEncoded, bytes, 0);
        NumericUtils.IntToSortableBytes(yEncoded, bytes, sizeof(int));
    }

    /// <summary>
    /// Creates a new XYPoint with the specified x and y
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "x">x value.</param>
    /// <param name = "y">y value.</param>
    public XYPointField(string name, float x, float y) : base(name, TYPE)
    {
        SetLocationValue(x, y);
    }

    public override string ToString()
    {
        StringBuilder result = new StringBuilder();
        result.Append(GetType().GetSimpleName());
        result.Append(" <");
        result.Append(name);
        result.Append(':');
        byte[] bytes = ((BytesRef)(fieldsData)).bytes;
        result.Append(XYEncodingUtils.Decode(bytes, 0));
        result.Append(',');
        result.Append(XYEncodingUtils.Decode(bytes, sizeof(int)));
        result.Append('>');
        return result.ToString();
    }

    /// <summary>
    /// helper: checks a fieldinfo and throws exception if its definitely not a XYPoint
    /// </summary>
    internal static void CheckCompatible(FieldInfo fieldInfo)
    {
        // point/dv properties could be "unset", if you e.g. used only StoredField with this same name
        // in the segment.
        if (fieldInfo.GetPointDimensionCount() != 0 && fieldInfo.GetPointDimensionCount() != TYPE.PointDimensionCount())
        {
            throw new ArgumentException("field=\"" + fieldInfo.name + "\" was indexed with numDims=" + fieldInfo.GetPointDimensionCount() + " but this point type has numDims=" + TYPE.PointDimensionCount() + ", is the field really a XYPoint?");
        }

        if (fieldInfo.GetPointNumBytes() != 0 && fieldInfo.GetPointNumBytes() != TYPE.PointNumBytes())
        {
            throw new ArgumentException("field=\"" + fieldInfo.name + "\" was indexed with bytesPerDim=" + fieldInfo.GetPointNumBytes() + " but this point type has bytesPerDim=" + TYPE.PointNumBytes() + ", is the field really a XYPoint?");
        }
    }

    // static methods for generating queries
    /// <summary>
    /// Create a query for matching a bounding box.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "minX">x lower bound.</param>
    /// <param name = "maxX">x upper bound.</param>
    /// <param name = "minY">y lower bound.</param>
    /// <param name = "maxY">y upper bound.</param>
    /// <returns>query matching points within this box</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, or the box has invalid coordinates.</exception>
    public static Query NewBoxQuery(string field, float minX, float maxX, float minY, float maxY)
    {
        XYRectangle rectangle = new XYRectangle(minX, maxX, minY, maxY);
        return new XYPointInGeometryQuery(field, rectangle);
    }

    /// <summary>
    /// Create a query for matching points within the specified distance of the supplied location.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "x">x at the center.</param>
    /// <param name = "y">y at the center.</param>
    /// <param name = "radius">maximum distance from the center in cartesian units: must be non-negative and
    ///     finite.</param>
    /// <returns>query matching points within this distance</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, location has invalid coordinates, or
    ///     radius is invalid.</exception>
    public static Query NewDistanceQuery(string field, float x, float y, float radius)
    {
        XYCircle circle = new XYCircle(x, y, radius);
        return new XYPointInGeometryQuery(field, circle);
    }

    /// <summary>
    /// Create a query for matching one or more polygons.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "polygons">array of polygons. must not be null or empty</param>
    /// <returns>query matching points within this polygon</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code polygons} is null or empty</exception>
    /// <remarks>@seePolygon</remarks>
    public static Query NewPolygonQuery(string field, params XYPolygon[] polygons)
    {
        return NewGeometryQuery(field, polygons);
    }

    /// <summary>
    /// create a query to find all indexed shapes that intersect a provided geometry collection. XYLine
    /// geometries are not supported.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "xyGeometries">array of geometries. must not be null or empty.</param>
    /// <returns>query matching points within this geometry collection.</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code polygons} is null, empty or
    ///     contains a null or XYLine geometry.</exception>
    /// <remarks>@seeXYGeometry</remarks>
    public static Query NewGeometryQuery(string field, params XYGeometry[] xyGeometries)
    {
        return new XYPointInGeometryQuery(field, xyGeometries);
    }
}