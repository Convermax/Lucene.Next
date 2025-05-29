using static Org.Apache.Lucene.Geo.GeoEncodingUtils;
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
public class LatLonDocValuesField : Org.Apache.Lucene.Document.Field
{
    /// <summary>
    /// Type for a LatLonDocValuesField
    /// 
    /// <p>Each value stores a 64-bit long where the upper 32 bits are the encoded latitude, and the
    /// lower 32 bits are the encoded longitude.
    /// </summary>
    /// <remarks>
    /// @seeorg.apache.lucene.geo.GeoEncodingUtils#decodeLatitude(int)
    /// @seeorg.apache.lucene.geo.GeoEncodingUtils#decodeLongitude(int)
    /// </remarks>
    public static readonly FieldType TYPE = new FieldType();
    static LatLonDocValuesField()
    {
        TYPE.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        TYPE.Freeze();
    }

    /// <summary>
    /// Creates a new LatLonDocValuesField with the specified latitude and longitude
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "latitude">latitude value: must be within standard +/-90 coordinate bounds.</param>
    /// <param name = "longitude">longitude value: must be within standard +/-180 coordinate bounds.</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null or latitude or longitude are out of
    ///     bounds</exception>
    public LatLonDocValuesField(string name, double latitude, double longitude) : base(name, TYPE)
    {
        SetLocationValue(latitude, longitude);
    }

    /// <summary>
    /// Change the values of this field
    /// </summary>
    /// <param name = "latitude">latitude value: must be within standard +/-90 coordinate bounds.</param>
    /// <param name = "longitude">longitude value: must be within standard +/-180 coordinate bounds.</param>
    /// <exception cref = "IllegalArgumentException">if latitude or longitude are out of bounds</exception>
    public virtual void SetLocationValue(double latitude, double longitude)
    {
        int latitudeEncoded = EncodeLatitude(latitude);
        int longitudeEncoded = EncodeLongitude(longitude);
        fieldsData = Long.ValueOf((((long)(latitudeEncoded)) << 32) | (longitudeEncoded & 0xFFFFFFFFL));
    }

    /// <summary>
    /// helper: checks a fieldinfo and throws exception if its definitely not a LatLonDocValuesField
    /// </summary>
    internal static void CheckCompatible(FieldInfo fieldInfo)
    {
        // dv properties could be "unset", if you e.g. used only StoredField with this same name in the
        // segment.
        if (fieldInfo.GetDocValuesType() != DocValuesType.NONE && fieldInfo.GetDocValuesType() != TYPE.DocValuesType())
        {
            throw new ArgumentException("field=\"" + fieldInfo.name + "\" was indexed with docValuesType=" + fieldInfo.GetDocValuesType() + " but this type has docValuesType=" + TYPE.DocValuesType() + ", is the field really a LatLonDocValuesField?");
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
        result.Append(DecodeLatitude((int)((currentValue >> 32))));
        result.Append(',');
        result.Append(DecodeLongitude((int)((currentValue & 0xFFFFFFFF))));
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
    /// <param name = "latitude">latitude at the center: must be within standard +/-90 coordinate bounds.</param>
    /// <param name = "longitude">longitude at the center: must be within standard +/-180 coordinate bounds.</param>
    /// <returns>SortField ordering documents by distance</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null or location has invalid coordinates.</exception>
    public static SortField NewDistanceSort(string field, double latitude, double longitude)
    {
        return new LatLonPointSortField(field, latitude, longitude);
    }

    /// <summary>
    /// Create a query for matching a bounding box using doc values. This query is usually slow as it
    /// does not use an index structure and needs to verify documents one-by-one in order to know
    /// whether they match. It is best used wrapped in an {@link IndexOrDocValuesQuery} alongside a
    /// {@link LatLonPoint#newBoxQuery}.
    /// </summary>
    public static Query NewSlowBoxQuery(string field, double minLatitude, double maxLatitude, double minLongitude, double maxLongitude)
    {
        // exact double values of lat=90.0D and lon=180.0D must be treated special as they are not
        // represented in the encoding
        // and should not drag in extra bogus junk! TODO: should encodeCeil just throw
        // ArithmeticException to be less trappy here?
        if (minLatitude == 90.0)
        {
            // range cannot match as 90.0 can never exist
            return new MatchNoDocsQuery("LatLonDocValuesField.newBoxQuery with minLatitude=90.0");
        }

        if (minLongitude == 180.0)
        {
            if (maxLongitude == 180.0)
            {
                // range cannot match as 180.0 can never exist
                return new MatchNoDocsQuery("LatLonDocValuesField.newBoxQuery with minLongitude=maxLongitude=180.0");
            }
            else if (maxLongitude < minLongitude)
            {
                // encodeCeil() with dateline wrapping!
                minLongitude = -180.0;
            }
        }

        return new LatLonDocValuesBoxQuery(field, minLatitude, maxLatitude, minLongitude, maxLongitude);
    }

    /// <summary>
    /// Create a query for matching points within the specified distance of the supplied location. This
    /// query is usually slow as it does not use an index structure and needs to verify documents
    /// one-by-one in order to know whether they match. It is best used wrapped in an {@link
    /// IndexOrDocValuesQuery} alongside a {@link LatLonPoint#newDistanceQuery}.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "latitude">latitude at the center: must be within standard +/-90 coordinate bounds.</param>
    /// <param name = "longitude">longitude at the center: must be within standard +/-180 coordinate bounds.</param>
    /// <param name = "radiusMeters">maximum distance from the center in meters: must be non-negative and
    ///     finite.</param>
    /// <returns>query matching points within this distance</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, location has invalid coordinates, or
    ///     radius is invalid.</exception>
    public static Query NewSlowDistanceQuery(string field, double latitude, double longitude, double radiusMeters)
    {
        Circle circle = new Circle(latitude, longitude, radiusMeters);
        return NewSlowGeometryQuery(field, ShapeField.QueryRelation.INTERSECTS, circle);
    }

    /// <summary>
    /// Create a query for matching points within the supplied polygons. This query is usually slow as
    /// it does not use an index structure and needs to verify documents one-by-one in order to know
    /// whether they match. It is best used wrapped in an {@link IndexOrDocValuesQuery} alongside a
    /// {@link LatLonPoint#newPolygonQuery(String, Polygon...)}.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "polygons">array of polygons. must not be null or empty.</param>
    /// <returns>query matching points within the given polygons.</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null or polygons is empty or contain a
    ///     null polygon.</exception>
    public static Query NewSlowPolygonQuery(string field, params Polygon[] polygons)
    {
        return NewSlowGeometryQuery(field, ShapeField.QueryRelation.INTERSECTS, polygons);
    }

    /// <summary>
    /// Create a query for matching one or more geometries against the provided {@link
    /// ShapeField.QueryRelation}. Line geometries are not supported for WITHIN relationship. This
    /// query is usually slow as it does not use an index structure and needs to verify documents
    /// one-by-one in order to know whether they match. It is best used wrapped in an {@link
    /// IndexOrDocValuesQuery} alongside a {@link LatLonPoint#newGeometryQuery(String,
    /// ShapeField.QueryRelation, LatLonGeometry...)}.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "queryRelation">The relation the points needs to satisfy with the provided geometries,
    ///     must not be null.</param>
    /// <param name = "latLonGeometries">array of LatLonGeometries. must not be null or empty.</param>
    /// <returns>query matching points within the given polygons.</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code queryRelation} is null,
    ///     {@code latLonGeometries} is null, empty or contain a null or line geometry.</exception>
    public static Query NewSlowGeometryQuery(string field, ShapeField.QueryRelation queryRelation, params LatLonGeometry[] latLonGeometries)
    {
        if (queryRelation == ShapeField.QueryRelation.INTERSECTS && latLonGeometries.Length == 1 && latLonGeometries[0] is Rectangle)
        {
            LatLonGeometry geometry = latLonGeometries[0];
            Rectangle rect = (Rectangle)(geometry);
            return NewSlowBoxQuery(field, rect.minLat, rect.maxLat, rect.minLon, rect.maxLon);
        }

        if (queryRelation == ShapeField.QueryRelation.CONTAINS)
        {
            foreach (LatLonGeometry geometry in latLonGeometries)
            {
                if ((geometry is Point) == false)
                {
                    return new MatchNoDocsQuery("Contains LatLonDocValuesField.newSlowGeometryQuery with non-point geometries");
                }
            }
        }

        return new LatLonDocValuesQuery(field, queryRelation, latLonGeometries);
    }
}