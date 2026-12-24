using static Lucene.Geo.GeoEncodingUtils;
using static Lucene.Documents.ShapeField;
using Lucene.Geo;
// javadoc
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// An geo shape utility class for indexing and searching gis geometries whose vertices are latitude,
/// longitude values (in decimal degrees).
/// </para>
/// <para>
/// This class defines seven static factory methods for common indexing and search operations:
/// </para>
/// <list type="bullet">
/// <item><description><c>CreateIndexableFields(string, Polygon)</c> for indexing a geo polygon.</description></item>
/// <item><description><c>CreateDocValueField(string, Polygon)</c> for indexing a geo polygon doc value field.</description></item>
/// <item><description><c>CreateIndexableFields(string, Polygon, bool)</c> for indexing a geo polygon with
///       the possibility of checking for self-intersections.</description></item>
/// <item><description><c>CreateIndexableFields(string, Polygon, bool)</c> for indexing a geo polygon doc
///       value field with the possibility of checking for self-intersections.</description></item>
/// <item><description><c>CreateIndexableFields(string, Line)</c> for indexing a geo linestring.</description></item>
/// <item><description><c>CreateDocValueField(string, Line)</c> for indexing a geo linestring doc value.</description></item>
/// <item><description><c>CreateIndexableFields(string, double, double)</c> for indexing a lat, lon geo point.</description></item>
/// <item><description><c>CreateDocValueField(string, double, double)</c> for indexing a lat, lon geo point doc
///       value.</description></item>
/// <item><description><c>CreateDocValueField(string, BytesRef)</c> for indexing a cartesian doc value from
///       existing encoding.</description></item>
/// <item><description>newBoxQuery() for matching geo shapes that have some <see cref="QueryRelation"/> with a bounding box.</description></item>
/// <item><description>newLineQuery() for matching geo shapes that have some <see cref="QueryRelation"/> with a linestring.</description></item>
/// <item><description>newPolygonQuery() for matching geo shapes that have some <see cref="QueryRelation"/> with a polygon.</description></item>
/// <item><description>newGeometryQuery() for matching geo shapes that have some <see cref="QueryRelation"/> with one or more <see cref="LatLonGeometry"/>.</description></item>
/// <item><description><c>CreateLatLonShapeDocValues(BytesRef)</c> for creating the <see cref="LatLonShapeDocValues"/></description></item>
/// </list>
/// <para>
/// <b>WARNING</b>: Like <see cref="LatLonPoint"/>, vertex values are indexed with some loss of precision
/// from the original <c>double</c> values (4.190951585769653E-8 for the latitude component and
/// 8.381903171539307E-8 for longitude).
/// </para>
/// </summary>
/// <seealso cref="Lucene.Index.PointValues"/>
/// <seealso cref="LatLonDocValuesField"/>
public class LatLonShape
{
    // no instance:
    private LatLonShape()
    {
    }

    /// <summary>
    /// create indexable fields for polygon geometry.
    /// </summary>
    public static Field[] CreateIndexableFields(string fieldName, Polygon polygon)
    {
        return CreateIndexableFields(fieldName, polygon, false);
    }

    /// <summary>
    /// create doc value field for lat lon polygon geometry without creating indexable fields
    /// </summary>
    public static LatLonShapeDocValuesField CreateDocValueField(string fieldName, Polygon polygon)
    {
        return CreateDocValueField(fieldName, polygon, false);
    }

    /// <summary>
    /// create indexable fields for polygon geometry. If <c>checkSelfIntersections</c> is set to true,
    /// the validity of the provided polygon is checked with a small performance penalty.
    /// </summary>
    public static Field[] CreateIndexableFields(string fieldName, Polygon polygon, bool checkSelfIntersections)
    {
        // the lionshare of the indexing is done by the tessellator
        IList<Tessellator.Triangle> tessellation = Tessellator.Tessellate(polygon, checkSelfIntersections);
        Triangle[] fields = new Triangle[tessellation.Count];
        for (int i = 0; i < tessellation.Count; i++)
        {
            fields[i] = new Triangle(fieldName, tessellation[i]);
        }

        return fields;
    }

    /// <summary>
    /// create doc value field for lat lon polygon geometry without creating indexable fields.
    /// </summary>
    public static LatLonShapeDocValuesField CreateDocValueField(string fieldName, Polygon polygon, bool checkSelfIntersections)
    {
        IList<Tessellator.Triangle> tessellation = Tessellator.Tessellate(polygon, checkSelfIntersections);
        List<ShapeField.DecodedTriangle> triangles = new List<ShapeField.DecodedTriangle>(tessellation.Count);
        foreach (Tessellator.Triangle t in tessellation)
        {
            ShapeField.DecodedTriangle dt = new ShapeField.DecodedTriangle();
            dt.type = ShapeField.DecodedTriangle.TYPE.TRIANGLE;
            dt.SetValues(t.GetEncodedX(0), t.GetEncodedY(0), t.IsEdgefromPolygon(0), t.GetEncodedX(1), t.GetEncodedY(1), t.IsEdgefromPolygon(0), t.GetEncodedX(2), t.GetEncodedY(2), t.IsEdgefromPolygon(2));
            triangles.Add(dt);
        }

        return new LatLonShapeDocValuesField(fieldName, triangles);
    }

    /// <summary>
    /// create indexable fields for line geometry
    /// </summary>
    public static Field[] CreateIndexableFields(string fieldName, Line line)
    {
        int numPoints = line.NumPoints();
        Field[] fields = new Field[numPoints - 1];
        // create "flat" triangles
        for (int i = 0, j = 1; j < numPoints; ++i, ++j)
        {
            fields[i] = new Triangle(fieldName, EncodeLongitude(line.GetLon(i)), EncodeLatitude(line.GetLat(i)), EncodeLongitude(line.GetLon(j)), EncodeLatitude(line.GetLat(j)), EncodeLongitude(line.GetLon(i)), EncodeLatitude(line.GetLat(i)));
        }

        return fields;
    }

    /// <summary>
    /// create doc value field for lat lon line geometry without creating indexable fields.
    /// </summary>
    public static LatLonShapeDocValuesField CreateDocValueField(string fieldName, Line line)
    {
        int numPoints = line.NumPoints();
        IList<ShapeField.DecodedTriangle> triangles = new List<ShapeField.DecodedTriangle>(numPoints - 1);
        // create "flat" triangles
        for (int i = 0, j = 1; j < numPoints; ++i, ++j)
        {
            ShapeField.DecodedTriangle t = new ShapeField.DecodedTriangle();
            t.type = ShapeField.DecodedTriangle.TYPE.LINE;
            t.SetValues(EncodeLongitude(line.GetLon(i)), EncodeLatitude(line.GetLat(i)), true, EncodeLongitude(line.GetLon(j)), EncodeLatitude(line.GetLat(j)), true, EncodeLongitude(line.GetLon(i)), EncodeLatitude(line.GetLat(i)), true);
            triangles.Add(t);
        }

        return new LatLonShapeDocValuesField(fieldName, triangles);
    }

    /// <summary>
    /// create indexable fields for point geometry
    /// </summary>
    public static Field[] CreateIndexableFields(string fieldName, double lat, double lon)
    {
        return new Field[]
        {
            new Triangle(fieldName, EncodeLongitude(lon), EncodeLatitude(lat), EncodeLongitude(lon), EncodeLatitude(lat), EncodeLongitude(lon), EncodeLatitude(lat))
        };
    }

    /// <summary>
    /// create doc value field for lat lon line geometry without creating indexable fields.
    /// </summary>
    public static LatLonShapeDocValuesField CreateDocValueField(string fieldName, double lat, double lon)
    {
        IList<ShapeField.DecodedTriangle> triangles = new List<ShapeField.DecodedTriangle>(1);
        ShapeField.DecodedTriangle t = new ShapeField.DecodedTriangle();
        t.type = ShapeField.DecodedTriangle.TYPE.POINT;
        t.SetValues(EncodeLongitude(lon), EncodeLatitude(lat), true, EncodeLongitude(lon), EncodeLatitude(lat), true, EncodeLongitude(lon), EncodeLatitude(lat), true);
        triangles.Add(t);
        return new LatLonShapeDocValuesField(fieldName, triangles);
    }

    /// <summary>
    /// create a <see cref="LatLonShapeDocValuesField"/> from an existing encoded representation
    /// </summary>
    public static LatLonShapeDocValuesField CreateDocValueField(string fieldName, BytesRef binaryValue)
    {
        return new LatLonShapeDocValuesField(fieldName, binaryValue);
    }

    /// <summary>
    /// create a <see cref="LatLonShapeDocValuesField"/> from an existing tessellation
    /// </summary>
    public static LatLonShapeDocValuesField CreateDocValueField(string fieldName, IList<ShapeField.DecodedTriangle> tessellation)
    {
        return new LatLonShapeDocValuesField(fieldName, tessellation);
    }

    /// <summary>
    /// create a shape docvalue field from indexable fields
    /// </summary>
    public static LatLonShapeDocValuesField CreateDocValueField(string fieldName, Field[] indexableFields)
    {
        List<ShapeField.DecodedTriangle> tess = new List<ShapeField.DecodedTriangle>(indexableFields.Length);
        byte[] scratch = new byte[7 * sizeof(int)];
        foreach (Field f in indexableFields)
        {
            BytesRef br = f.BinaryValue();
            if (Asserts.Enabled && !(br.length == 7 * ShapeField.BYTES))
                throw new InvalidOperationException("br.length==7*ShapeField.BYTES");
            Array.Copy(br.bytes, br.offset, scratch, 0, 7 * ShapeField.BYTES);
            ShapeField.DecodedTriangle t = new ShapeField.DecodedTriangle();
            ShapeField.DecodeTriangle(scratch, t);
            tess.Add(t);
        }

        return new LatLonShapeDocValuesField(fieldName, tess);
    }

    /// <summary>
    /// create a query to find all indexed geo shapes that intersect a defined bounding box *
    /// </summary>
    public static Query NewBoxQuery(string field, ShapeField.QueryRelation queryRelation, double minLatitude, double maxLatitude, double minLongitude, double maxLongitude)
    {
        if (queryRelation == QueryRelation.CONTAINS && minLongitude > maxLongitude)
        {
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            builder.Add(NewBoxQuery(field, queryRelation, minLatitude, maxLatitude, minLongitude, GeoUtils.MAX_LON_INCL), BooleanClause.Occur.MUST);
            builder.Add(NewBoxQuery(field, queryRelation, minLatitude, maxLatitude, GeoUtils.MIN_LON_INCL, maxLongitude), BooleanClause.Occur.MUST);
            return builder.Build();
        }

        Rectangle rectangle = new Rectangle(minLatitude, maxLatitude, minLongitude, maxLongitude);
        return new LatLonShapeBoundingBoxQuery(field, queryRelation, rectangle);
    }

    /// <summary>
    /// create a docvalue query to find all geo shapes that intersect a defined bounding box *
    /// </summary>
    public static Query NewSlowDocValuesBoxQuery(string field, ShapeField.QueryRelation queryRelation, double minLatitude, double maxLatitude, double minLongitude, double maxLongitude)
    {
        if (queryRelation == QueryRelation.CONTAINS && minLongitude > maxLongitude)
        {
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            builder.Add(NewBoxQuery(field, queryRelation, minLatitude, maxLatitude, minLongitude, GeoUtils.MAX_LON_INCL), BooleanClause.Occur.MUST);
            builder.Add(NewBoxQuery(field, queryRelation, minLatitude, maxLatitude, GeoUtils.MIN_LON_INCL, maxLongitude), BooleanClause.Occur.MUST);
            return builder.Build();
        }

        return new LatLonShapeDocValuesQuery(field, queryRelation, new Rectangle(minLatitude, maxLatitude, minLongitude, maxLongitude));
    }

    /// <summary>
    /// create a query to find all indexed geo shapes that intersect a provided linestring (or array of
    /// linestrings) note: does not support dateline crossing
    /// </summary>
    public static Query NewLineQuery(string field, ShapeField.QueryRelation queryRelation, params Line[] lines)
    {
        return NewGeometryQuery(field, queryRelation, lines);
    }

    /// <summary>
    /// create a query to find all indexed geo shapes that intersect a provided polygon (or array of
    /// polygons) note: does not support dateline crossing
    /// </summary>
    public static Query NewPolygonQuery(string field, ShapeField.QueryRelation queryRelation, params Polygon[] polygons)
    {
        return NewGeometryQuery(field, queryRelation, polygons);
    }

    /// <summary>
    /// create a query to find all indexed shapes that comply the <see cref="QueryRelation"/> with the
    /// provided points
    /// </summary>
    public static Query NewPointQuery(string field, ShapeField.QueryRelation queryRelation, params double[][] points)
    {
        Point[] pointArray = new Point[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            pointArray[i] = new Point(points[i][0], points[i][1]);
        }

        return NewGeometryQuery(field, queryRelation, pointArray);
    }

    /// <summary>
    /// create a query to find all polygons that intersect a provided circle.
    /// </summary>
    public static Query NewDistanceQuery(string field, ShapeField.QueryRelation queryRelation, params Circle[] circle)
    {
        return NewGeometryQuery(field, queryRelation, circle);
    }

    /// <summary>
    /// create a query to find all indexed geo shapes that intersect a provided geometry (or array of
    /// geometries).
    /// </summary>
    public static Query NewGeometryQuery(string field, ShapeField.QueryRelation queryRelation, params LatLonGeometry[] latLonGeometries)
    {
        if (latLonGeometries.Length == 1)
        {
            LatLonGeometry geometry = latLonGeometries[0];
            if (geometry is Rectangle rect)
            {
                return NewBoxQuery(field, queryRelation, rect.minLat, rect.maxLat, rect.minLon, rect.maxLon);
            }
            else
            {
                return new LatLonShapeQuery(field, queryRelation, latLonGeometries);
            }
        }
        else
        {
            if (queryRelation == QueryRelation.CONTAINS)
            {
                return MakeContainsGeometryQuery(field, latLonGeometries);
            }
            else
            {
                return new LatLonShapeQuery(field, queryRelation, latLonGeometries);
            }
        }
    }

    /// <summary>
    /// Factory method for creating the <see cref="LatLonShapeDocValues"/>
    /// </summary>
    /// <param name="bytesRef"><see cref="BytesRef"/></param>
    /// <returns><see cref="LatLonShapeDocValues"/></returns>
    public static LatLonShapeDocValues CreateLatLonShapeDocValues(BytesRef bytesRef)
    {
        return new LatLonShapeDocValues(bytesRef);
    }

    private static Query MakeContainsGeometryQuery(string field, params LatLonGeometry[] latLonGeometries)
    {
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        foreach (LatLonGeometry geometry in latLonGeometries)
        {
            if (geometry is Rectangle rect)
            {
                // this handles rectangles across the dateline
                builder.Add(NewBoxQuery(field, QueryRelation.CONTAINS, rect.minLat, rect.maxLat, rect.minLon, rect.maxLon), BooleanClause.Occur.MUST);
            }
            else
            {
                builder.Add(new LatLonShapeQuery(field, QueryRelation.CONTAINS, geometry), BooleanClause.Occur.MUST);
            }
        }

        return new ConstantScoreQuery(builder.Build());
    }
}
