using static Lucene.Geo.XYEncodingUtils;
using static Lucene.Documents.ShapeField;
using Lucene.Geo;
// javadoc
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// A cartesian shape utility class for indexing and searching geometries whose vertices are unitless
/// x, y values.
/// </para>
/// <para>
/// This class defines seven static factory methods for common indexing and search operations:
/// </para>
/// <list type="bullet">
/// <item><description><c>CreateIndexableFields(string, XYPolygon)</c> for indexing a cartesian polygon.</description></item>
/// <item><description><c>CreateDocValueField(string, XYPolygon)</c> for indexing a cartesian polygon doc value
///       field.</description></item>
/// <item><description><c>CreateIndexableFields(string, XYPolygon, bool)</c> for indexing a cartesian polygon
///       with the possibility of checking for self-intersections.</description></item>
/// <item><description><c>CreateIndexableFields(string, XYPolygon, bool)</c> for indexing a cartesian polygon
///       doc value field with the possibility of checking for self-intersections.</description></item>
/// <item><description><c>CreateIndexableFields(string, XYLine)</c> for indexing a cartesian linestring.</description></item>
/// <item><description><c>CreateDocValueField(string, XYLine)</c> for indexing a cartesian linestring doc value.</description></item>
/// <item><description><c>CreateIndexableFields(string, float, float)</c> for indexing a x, y cartesian point.</description></item>
/// <item><description><c>CreateDocValueField(string, float, float)</c> for indexing a x, y cartesian point doc
///       value.</description></item>
/// <item><description><c>CreateDocValueField(string, BytesRef)</c> for indexing a cartesian doc value from
///       existing encoding.</description></item>
/// <item><description>newBoxQuery() for matching cartesian shapes that have some <see cref="QueryRelation"/> with a bounding box.</description></item>
/// <item><description>newLineQuery() for matching cartesian shapes that have some <see cref="QueryRelation"/> with a linestring.</description></item>
/// <item><description>newPolygonQuery() for matching cartesian shapes that have some <see cref="QueryRelation"/> with a polygon.</description></item>
/// <item><description>newGeometryQuery() for matching cartesian shapes that have some
///       <see cref="QueryRelation"/> with one or more <see cref="XYGeometry"/>.</description></item>
/// <item><description><c>CreateXYShapeDocValues(BytesRef)</c> for creating the <see cref="XYShapeDocValues"/></description></item>
/// </list>
/// <para>
/// <b>WARNING</b>: Like <see cref="LatLonPoint"/>, vertex values are indexed with some loss of precision
/// from the original <c>double</c> values.
/// </para>
/// </summary>
/// <seealso cref="Lucene.Index.PointValues"/>
/// <seealso cref="XYDocValuesField"/>
public class XYShape
{
    // no instance:
    private XYShape()
    {
    }

    /// <summary>
    /// create indexable fields for cartesian polygon geometry
    /// </summary>
    public static Field[] CreateIndexableFields(string fieldName, XYPolygon polygon)
    {
        return CreateIndexableFields(fieldName, polygon, false);
    }

    /// <summary>
    /// create doc value field for X,Y polygon geometry without creating indexable fields
    /// </summary>
    public static XYShapeDocValuesField CreateDocValueField(string fieldName, XYPolygon polygon)
    {
        return CreateDocValueField(fieldName, polygon, false);
    }

    /// <summary>
    /// create indexable fields for cartesian polygon geometry. If <c>checkSelfIntersections</c> is
    /// set to true, the validity of the provided polygon is checked with a small performance penalty.
    /// </summary>
    public static Field[] CreateIndexableFields(string fieldName, XYPolygon polygon, bool checkSelfIntersections)
    {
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
    public static XYShapeDocValuesField CreateDocValueField(string fieldName, XYPolygon polygon, bool checkSelfIntersections)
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

        return new XYShapeDocValuesField(fieldName, triangles);
    }

    /// <summary>
    /// create indexable fields for cartesian line geometry
    /// </summary>
    public static Field[] CreateIndexableFields(string fieldName, XYLine line)
    {
        int numPoints = line.NumPoints();
        Field[] fields = new Field[numPoints - 1];
        // create "flat" triangles
        for (int i = 0, j = 1; j < numPoints; ++i, ++j)
        {
            fields[i] = new Triangle(fieldName, Encode(line.GetX(i)), Encode(line.GetY(i)), Encode(line.GetX(j)), Encode(line.GetY(j)), Encode(line.GetX(i)), Encode(line.GetY(i)));
        }

        return fields;
    }

    /// <summary>
    /// create doc value field for x, y line geometry without creating indexable fields.
    /// </summary>
    public static XYShapeDocValuesField CreateDocValueField(string fieldName, XYLine line)
    {
        int numPoints = line.NumPoints();
        IList<ShapeField.DecodedTriangle> triangles = new List<ShapeField.DecodedTriangle>(numPoints - 1);
        // create "flat" triangles
        for (int i = 0, j = 1; j < numPoints; ++i, ++j)
        {
            ShapeField.DecodedTriangle t = new ShapeField.DecodedTriangle();
            t.type = ShapeField.DecodedTriangle.TYPE.LINE;
            t.SetValues(Encode(line.GetX(i)), Encode(line.GetY(i)), true, Encode(line.GetX(j)), Encode(line.GetY(j)), true, Encode(line.GetX(i)), Encode(line.GetY(i)), true);
            triangles.Add(t);
        }

        return new XYShapeDocValuesField(fieldName, triangles);
    }

    /// <summary>
    /// create indexable fields for cartesian point geometry
    /// </summary>
    public static Field[] CreateIndexableFields(string fieldName, float x, float y)
    {
        return new Field[]
        {
            new Triangle(fieldName, Encode(x), Encode(y), Encode(x), Encode(y), Encode(x), Encode(y))
        };
    }

    /// <summary>
    /// create a <see cref="XYShapeDocValuesField"/> for cartesian points without creating indexable fields.
    /// </summary>
    public static XYShapeDocValuesField CreateDocValueField(string fieldName, float x, float y)
    {
        IList<ShapeField.DecodedTriangle> triangles = new List<ShapeField.DecodedTriangle>(1);
        ShapeField.DecodedTriangle t = new ShapeField.DecodedTriangle();
        t.type = ShapeField.DecodedTriangle.TYPE.POINT;
        t.SetValues(Encode(x), Encode(y), true, Encode(x), Encode(y), true, Encode(x), Encode(y), true);
        triangles.Add(t);
        return new XYShapeDocValuesField(fieldName, triangles);
    }

    /// <summary>
    /// create a <see cref="XYShapeDocValuesField"/> from an existing encoded representation
    /// </summary>
    public static XYShapeDocValuesField CreateDocValueField(string fieldName, BytesRef binaryValue)
    {
        return new XYShapeDocValuesField(fieldName, binaryValue);
    }

    /// <summary>
    /// create a <see cref="XYShapeDocValuesField"/> from a precomputed tessellation
    /// </summary>
    public static XYShapeDocValuesField CreateDocValueField(string fieldName, IList<ShapeField.DecodedTriangle> tessellation)
    {
        return new XYShapeDocValuesField(fieldName, tessellation);
    }

    /// <summary>
    /// create a query to find all cartesian shapes that intersect a defined bounding box *
    /// </summary>
    public static Query NewBoxQuery(string field, ShapeField.QueryRelation queryRelation, float minX, float maxX, float minY, float maxY)
    {
        XYRectangle rectangle = new XYRectangle(minX, maxX, minY, maxY);
        return NewGeometryQuery(field, queryRelation, rectangle);
    }

    /// <summary>
    /// create a docvalue query to find all cartesian shapes that intersect a defined bounding box *
    /// </summary>
    public static Query NewSlowDocValuesBoxQuery(string field, ShapeField.QueryRelation queryRelation, float minX, float maxX, float minY, float maxY)
    {
        return new XYShapeDocValuesQuery(field, queryRelation, new XYRectangle(minX, maxX, minY, maxY));
    }

    /// <summary>
    /// create a query to find all cartesian shapes that intersect a provided linestring (or array of
    /// linestrings) *
    /// </summary>
    public static Query NewLineQuery(string field, ShapeField.QueryRelation queryRelation, params XYLine[] lines)
    {
        return NewGeometryQuery(field, queryRelation, lines);
    }

    /// <summary>
    /// create a query to find all cartesian shapes that intersect a provided polygon (or array of
    /// polygons) *
    /// </summary>
    public static Query NewPolygonQuery(string field, ShapeField.QueryRelation queryRelation, params XYPolygon[] polygons)
    {
        return NewGeometryQuery(field, queryRelation, polygons);
    }

    /// <summary>
    /// create a query to find all indexed shapes that comply the <see cref="QueryRelation"/> with the
    /// provided point
    /// </summary>
    public static Query NewPointQuery(string field, ShapeField.QueryRelation queryRelation, params float[][] points)
    {
        XYPoint[] pointArray = new XYPoint[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            pointArray[i] = new XYPoint(points[i][0], points[i][1]);
        }

        return NewGeometryQuery(field, queryRelation, pointArray);
    }

    /// <summary>
    /// create a query to find all cartesian shapes that intersect a provided circle (or arrays of
    /// circles) *
    /// </summary>
    public static Query NewDistanceQuery(string field, ShapeField.QueryRelation queryRelation, params XYCircle[] circle)
    {
        return NewGeometryQuery(field, queryRelation, circle);
    }

    /// <summary>
    /// create a query to find all indexed geo shapes that intersect a provided geometry collection
    /// note: Components do not support dateline crossing
    /// </summary>
    public static Query NewGeometryQuery(string field, ShapeField.QueryRelation queryRelation, params XYGeometry[] xyGeometries)
    {
        if (queryRelation == QueryRelation.CONTAINS && xyGeometries.Length > 1)
        {
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            for (int i = 0; i < xyGeometries.Length; i++)
            {
                builder.Add(NewGeometryQuery(field, queryRelation, xyGeometries[i]), BooleanClause.Occur.MUST);
            }

            return new ConstantScoreQuery(builder.Build());
        }

        return new XYShapeQuery(field, queryRelation, xyGeometries);
    }

    /// <summary>
    /// Factory method for creating the <see cref="XYShapeDocValues"/>
    /// </summary>
    /// <param name="bytesRef"><see cref="BytesRef"/></param>
    /// <returns><see cref="XYShapeDocValues"/></returns>
    public static XYShapeDocValues CreateXYShapeDocValues(BytesRef bytesRef)
    {
        return new XYShapeDocValues(bytesRef);
    }
}
