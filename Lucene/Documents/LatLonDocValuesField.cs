using System.Text;
using Lucene.Geo;
using Lucene.Index;
using Lucene.Search;
using static Lucene.Geo.GeoEncodingUtils;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// An per-document location field.
/// </para>
/// <para>
/// Sorting by distance is efficient. Multiple values for the same field in one document is
/// allowed.
/// </para>
/// <para>
/// This field defines static factory methods for common operations:
/// </para>
/// <list type="bullet">
/// <item><description>newDistanceSort() for ordering documents by distance from a
///       specified location.</description></item>
/// </list>
/// <para>
/// If you also need query operations, you should add a separate <see cref="LatLonPoint"/> instance. If
/// you also need to store the value, you should add a separate <see cref="StoredField"/> instance.
/// </para>
/// <para>
/// <b>WARNING</b>: Values are indexed with some loss of precision from the original <c>double</c> values (4.190951585769653E-8 for the latitude component and 8.381903171539307E-8 for
/// longitude).
/// </para>
/// </summary>
/// <seealso cref="LatLonPoint"/>
public class LatLonDocValuesField : Field
{
    /// <summary>
    /// <para>
    /// Type for a LatLonDocValuesField
    /// </para>
    /// <para>
    /// Each value stores a 64-bit long where the upper 32 bits are the encoded latitude, and the
    /// lower 32 bits are the encoded longitude.
    /// </para>
    /// </summary>
    /// <remarks>
    /// <para>@seelucene.geo.GeoEncodingUtils#decodeLatitude(int)</para>
    /// <para>@seelucene.geo.GeoEncodingUtils#decodeLongitude(int)</para>
    /// </remarks>
    public static readonly FieldType Type = new FieldType();
    static LatLonDocValuesField()
    {
        Type.SetDocValuesType(DocValuesType.SortedNumeric);
        Type.Freeze();
    }

    /// <summary>
    /// Creates a new LatLonDocValuesField with the specified latitude and longitude
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="latitude">latitude value: must be within standard +/-90 coordinate bounds.</param>
    /// <param name="longitude">longitude value: must be within standard +/-180 coordinate bounds.</param>
    /// <exception cref="ArgumentException">if the field name is null or latitude or longitude are out of
    ///     bounds</exception>
    public LatLonDocValuesField(string name, double latitude, double longitude) : base(name, Type)
    {
        SetLocationValue(latitude, longitude);
    }

    /// <summary>
    /// Change the values of this field
    /// </summary>
    /// <param name="latitude">latitude value: must be within standard +/-90 coordinate bounds.</param>
    /// <param name="longitude">longitude value: must be within standard +/-180 coordinate bounds.</param>
    /// <exception cref="ArgumentException">if latitude or longitude are out of bounds</exception>
    public virtual void SetLocationValue(double latitude, double longitude)
    {
        int latitudeEncoded = EncodeLatitude(latitude);
        int longitudeEncoded = EncodeLongitude(longitude);
        fieldsData = (((long)latitudeEncoded) << 32) | (longitudeEncoded & 0xFFFFFFFFL);
    }

    /// <summary>
    /// helper: checks a fieldinfo and throws exception if its definitely not a LatLonDocValuesField
    /// </summary>
    internal static void CheckCompatible(FieldInfo fieldInfo)
    {
        // dv properties could be "unset", if you e.g. used only StoredField with this same name in the
        // segment.
        if (fieldInfo.GetDocValuesType() != DocValuesType.None && fieldInfo.GetDocValuesType() != Type.DocValuesType())
        {
            throw new ArgumentException("field=\"" + fieldInfo.name + "\" was indexed with docValuesType=" + fieldInfo.GetDocValuesType().Name() + " but this type has docValuesType=" + Type.DocValuesType().Name() + ", is the field really a LatLonDocValuesField?");
        }
    }

    public override string ToString()
    {
        StringBuilder result = new StringBuilder();
        result.Append(GetType().GetSimpleName());
        result.Append(" <");
        result.Append(name);
        result.Append(':');
        long currentValue = (long)fieldsData;
        result.Append(JavaText.Format(DecodeLatitude((int)(currentValue >> 32))));
        result.Append(',');
        result.Append(JavaText.Format(DecodeLongitude((int)(currentValue & 0xFFFFFFFF))));
        result.Append('>');
        return result.ToString();
    }

    /// <summary>
    /// <para>
    /// Creates a SortField for sorting by distance from a location.
    /// </para>
    /// <para>
    /// This sort orders documents by ascending distance from the location. The value returned in
    /// <see cref="FieldDoc"/> for the hits contains a Double instance with the distance in meters.
    /// </para>
    /// <para>
    /// If a document is missing the field, then by default it is treated as having <c>double.PositiveInfinity</c> distance (missing values sort last).
    /// </para>
    /// <para>
    /// If a document contains multiple values for the field, the <i>closest</i> distance to the
    /// location is used.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="latitude">latitude at the center: must be within standard +/-90 coordinate bounds.</param>
    /// <param name="longitude">longitude at the center: must be within standard +/-180 coordinate bounds.</param>
    /// <returns>SortField ordering documents by distance</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null or location has invalid coordinates.</exception>
    public static SortField NewDistanceSort(string field, double latitude, double longitude)
    {
        return new LatLonPointSortField(field, latitude, longitude);
    }

    /// <summary>
    /// Create a query for matching a bounding box using doc values. This query is usually slow as it
    /// does not use an index structure and needs to verify documents one-by-one in order to know
    /// whether they match. It is best used wrapped in an <see cref="IndexOrDocValuesQuery"/> alongside a
    /// <see cref="LatLonPoint.NewBoxQuery"/>.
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
    /// one-by-one in order to know whether they match. It is best used wrapped in an <see cref="IndexOrDocValuesQuery"/> alongside a <see cref="LatLonPoint.NewDistanceQuery"/>.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="latitude">latitude at the center: must be within standard +/-90 coordinate bounds.</param>
    /// <param name="longitude">longitude at the center: must be within standard +/-180 coordinate bounds.</param>
    /// <param name="radiusMeters">maximum distance from the center in meters: must be non-negative and
    ///     finite.</param>
    /// <returns>query matching points within this distance</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, location has invalid coordinates, or
    ///     radius is invalid.</exception>
    public static Query NewSlowDistanceQuery(string field, double latitude, double longitude, double radiusMeters)
    {
        Circle circle = new Circle(latitude, longitude, radiusMeters);
        return NewSlowGeometryQuery(field, ShapeField.QueryRelation.Intersects, circle);
    }

    /// <summary>
    /// Create a query for matching points within the supplied polygons. This query is usually slow as
    /// it does not use an index structure and needs to verify documents one-by-one in order to know
    /// whether they match. It is best used wrapped in an <see cref="IndexOrDocValuesQuery"/> alongside a
    /// <see cref="LatLonPoint.NewPolygonQuery(string, Polygon[])"/>.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="polygons">array of polygons. must not be null or empty.</param>
    /// <returns>query matching points within the given polygons.</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null or polygons is empty or contain a
    ///     null polygon.</exception>
    public static Query NewSlowPolygonQuery(string field, params Polygon[] polygons)
    {
        return NewSlowGeometryQuery(field, ShapeField.QueryRelation.Intersects, polygons);
    }

    /// <summary>
    /// Create a query for matching one or more geometries against the provided <see cref="Lucene.Documents.ShapeField.QueryRelation"/>. Line geometries are not supported for WITHIN relationship. This
    /// query is usually slow as it does not use an index structure and needs to verify documents
    /// one-by-one in order to know whether they match. It is best used wrapped in an <see cref="IndexOrDocValuesQuery"/> alongside a <see cref="LatLonPoint.NewGeometryQuery(string, ShapeField.QueryRelation, LatLonGeometry[])"/>.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="queryRelation">The relation the points needs to satisfy with the provided geometries,
    ///     must not be null.</param>
    /// <param name="latLonGeometries">array of LatLonGeometries. must not be null or empty.</param>
    /// <returns>query matching points within the given polygons.</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>queryRelation</c> is null,
    ///     <c>latLonGeometries</c> is null, empty or contain a null or line geometry.</exception>
    public static Query NewSlowGeometryQuery(string field, ShapeField.QueryRelation queryRelation, params LatLonGeometry[] latLonGeometries)
    {
        if (queryRelation == ShapeField.QueryRelation.Intersects && latLonGeometries.Length == 1 && latLonGeometries[0] is Rectangle rect)
        {
            return NewSlowBoxQuery(field, rect.minLat, rect.maxLat, rect.minLon, rect.maxLon);
        }

        if (queryRelation == ShapeField.QueryRelation.Contains)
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
