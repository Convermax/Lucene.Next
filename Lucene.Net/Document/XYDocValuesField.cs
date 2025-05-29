using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
public class XYDocValuesField : Org.Apache.Lucene.Document.Field
{
    /// <summary>
    /// Type for a XYDocValuesField
    /// 
    /// <p>Each value stores a 64-bit long where the upper 32 bits are the encoded x value, and the
    /// lower 32 bits are the encoded y value.
    /// </summary>
    /// <remarks>@seeorg.apache.lucene.geo.XYEncodingUtils#decode(int)</remarks>
    public static readonly FieldType TYPE = new FieldType();
    static XYDocValuesField()
    {
        TYPE.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        TYPE.Freeze();
    }

    /// <summary>
    /// Creates a new XYDocValuesField with the specified x and y
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "x">x value.</param>
    /// <param name = "y">y values.</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null or x or y are infinite or NaN.</exception>
    public XYDocValuesField(string name, float x, float y) : base(name, TYPE)
    {
        SetLocationValue(x, y);
    }

    /// <summary>
    /// Change the values of this field
    /// </summary>
    /// <param name = "x">x value.</param>
    /// <param name = "y">y value.</param>
    /// <exception cref = "IllegalArgumentException">if x or y are infinite or NaN.</exception>
    public virtual void SetLocationValue(float x, float y)
    {
        int xEncoded = XYEncodingUtils.Encode(x);
        int yEncoded = XYEncodingUtils.Encode(y);
        fieldsData = Long.ValueOf((((long)(xEncoded)) << 32) | (yEncoded & 0xFFFFFFFFL));
    }

    /// <summary>
    /// helper: checks a fieldinfo and throws exception if its definitely not a XYDocValuesField
    /// </summary>
    internal static void CheckCompatible(FieldInfo fieldInfo)
    {
        // dv properties could be "unset", if you e.g. used only StoredField with this same name in the
        // segment.
        if (fieldInfo.GetDocValuesType() != DocValuesType.NONE && fieldInfo.GetDocValuesType() != TYPE.DocValuesType())
        {
            throw new ArgumentException("field=\"" + fieldInfo.name + "\" was indexed with docValuesType=" + fieldInfo.GetDocValuesType() + " but this type has docValuesType=" + TYPE.DocValuesType() + ", is the field really a XYDocValuesField?");
        }
    }

    public override string ToString()
    {
        StringBuilder result = new StringBuilder();
        result.Append(GetType().GetSimpleName());
        result.Append(" <");
        result.Append(name);
        result.Append(':');
        long currentValue = (long)(fieldsData);
        result.Append(XYEncodingUtils.Decode((int)((currentValue >> 32))));
        result.Append(',');
        result.Append(XYEncodingUtils.Decode((int)((currentValue & 0xFFFFFFFF))));
        result.Append('>');
        return result.ToString();
    }

    /// <summary>
    /// Creates a SortField for sorting by distance from a location.
    /// 
    /// <p>This sort orders documents by ascending distance from the location. The value returned in
    /// {@link FieldDoc} for the hits contains a Double instance with the distance in meters.
    /// 
    /// <p>If a document is missing the field, then by default it is treated as having {@link
    /// Double#POSITIVE_INFINITY} distance (missing values sort last).
    /// 
    /// <p>If a document contains multiple values for the field, the <i>closest</i> distance to the
    /// location is used.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "x">x at the center.</param>
    /// <param name = "y">y at the center.</param>
    /// <returns>SortField ordering documents by distance</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null or location has invalid coordinates.</exception>
    public static SortField NewDistanceSort(string field, float x, float y)
    {
        return new XYPointSortField(field, x, y);
    }

    /// <summary>
    /// Create a query for matching a bounding box using doc values. This query is usually slow as it
    /// does not use an index structure and needs to verify documents one-by-one in order to know
    /// whether they match. It is best used wrapped in an {@link IndexOrDocValuesQuery} alongside a
    /// {@link XYPointField#newBoxQuery}.
    /// </summary>
    public static Query NewSlowBoxQuery(string field, float minX, float maxX, float minY, float maxY)
    {
        XYRectangle rectangle = new XYRectangle(minX, maxX, minY, maxY);
        return new XYDocValuesPointInGeometryQuery(field, rectangle);
    }

    /// <summary>
    /// Create a query for matching points within the specified distance of the supplied location. This
    /// query is usually slow as it does not use an index structure and needs to verify documents
    /// one-by-one in order to know whether they match. It is best used wrapped in an {@link
    /// IndexOrDocValuesQuery} alongside a {@link XYPointField#newDistanceQuery}.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "x">x at the center.</param>
    /// <param name = "y">y at the center: must be within standard +/-180 coordinate bounds.</param>
    /// <param name = "radius">maximum distance from the center in cartesian distance: must be non-negative and
    ///     finite.</param>
    /// <returns>query matching points within this distance</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, location has invalid coordinates, or
    ///     radius is invalid.</exception>
    public static Query NewSlowDistanceQuery(string field, float x, float y, float radius)
    {
        XYCircle circle = new XYCircle(x, y, radius);
        return new XYDocValuesPointInGeometryQuery(field, circle);
    }

    /// <summary>
    /// Create a query for matching points within the supplied polygons. This query is usually slow as
    /// it does not use an index structure and needs to verify documents one-by-one in order to know
    /// whether they match. It is best used wrapped in an {@link IndexOrDocValuesQuery} alongside a
    /// {@link XYPointField#newPolygonQuery(String, XYPolygon...)}.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "polygons">array of polygons. must not be null or empty.</param>
    /// <returns>query matching points within the given polygons.</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null or polygons is empty or contain a
    ///     null polygon.</exception>
    public static Query NewSlowPolygonQuery(string field, params XYPolygon[] polygons)
    {
        return NewSlowGeometryQuery(field, polygons);
    }

    /// <summary>
    /// Create a query for matching points within the supplied geometries. XYLine geometries are not
    /// supported. This query is usually slow as it does not use an index structure and needs to verify
    /// documents one-by-one in order to know whether they match. It is best used wrapped in an {@link
    /// IndexOrDocValuesQuery} alongside a {@link XYPointField#newGeometryQuery(String,
    /// XYGeometry...)}.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "geometries">array of XY geometries. must not be null or empty.</param>
    /// <returns>query matching points within the given geometries.</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code polygons} is null, empty or
    ///     contains a null or XYLine geometry.</exception>
    public static Query NewSlowGeometryQuery(string field, params XYGeometry[] geometries)
    {
        return new XYDocValuesPointInGeometryQuery(field, geometries);
    }
}