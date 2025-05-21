using static Org.Apache.Lucene.Geo.XYEncodingUtils;
using static Org.Apache.Lucene.Document.ShapeField;
using Org.Apache.Lucene.Geo;
// javadoc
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
public class XYShape
{
    // no instance:
    private XYShape()
    {
    }

    /// <summary>
    /// create indexable fields for cartesian polygon geometry
    /// </summary>
    public static Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string fieldName, XYPolygon polygon)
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
    /// create indexable fields for cartesian polygon geometry. If {@code checkSelfIntersections} is
    /// set to true, the validity of the provided polygon is checked with a small performance penalty.
    /// </summary>
    public static Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string fieldName, XYPolygon polygon, bool checkSelfIntersections)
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
        List<ShapeField.DecodedTriangle> triangles = new List(tessellation.Count);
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
    public static Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string fieldName, XYLine line)
    {
        int numPoints = line.NumPoints();
        Org.Apache.Lucene.Document.Field[] fields = new Org.Apache.Lucene.Document.Field[numPoints - 1];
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
        IList<ShapeField.DecodedTriangle> triangles = new List(numPoints - 1);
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
    public static Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string fieldName, float x, float y)
    {
        return new Org.Apache.Lucene.Document.Field[]
        {
            new Triangle(fieldName, Encode(x), Encode(y), Encode(x), Encode(y), Encode(x), Encode(y))
        };
    }

    /// <summary>
    /// create a {@link XYShapeDocValuesField} for cartesian points without creating indexable fields.
    /// </summary>
    public static XYShapeDocValuesField CreateDocValueField(string fieldName, float x, float y)
    {
        IList<ShapeField.DecodedTriangle> triangles = new List(1);
        ShapeField.DecodedTriangle t = new ShapeField.DecodedTriangle();
        t.type = ShapeField.DecodedTriangle.TYPE.POINT;
        t.SetValues(Encode(x), Encode(y), true, Encode(x), Encode(y), true, Encode(x), Encode(y), true);
        triangles.Add(t);
        return new XYShapeDocValuesField(fieldName, triangles);
    }

    /// <summary>
    /// create a {@link XYShapeDocValuesField} from an existing encoded representation
    /// </summary>
    public static XYShapeDocValuesField CreateDocValueField(string fieldName, BytesRef binaryValue)
    {
        return new XYShapeDocValuesField(fieldName, binaryValue);
    }

    /// <summary>
    /// create a {@link XYShapeDocValuesField} from a precomputed tessellation
    /// </summary>
    public static XYShapeDocValuesField CreateDocValueField(string fieldName, IList<ShapeField.DecodedTriangle> tessellation)
    {
        return new XYShapeDocValuesField(fieldName, tessellation);
    }

    /// <summary>
    /// create a query to find all cartesian shapes that intersect a defined bounding box *
    /// </summary>
    public static Query NewBoxQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, float minX, float maxX, float minY, float maxY)
    {
        XYRectangle rectangle = new XYRectangle(minX, maxX, minY, maxY);
        return NewGeometryQuery(field, queryRelation, rectangle);
    }

    /// <summary>
    /// create a docvalue query to find all cartesian shapes that intersect a defined bounding box *
    /// </summary>
    public static Query NewSlowDocValuesBoxQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, float minX, float maxX, float minY, float maxY)
    {
        return new XYShapeDocValuesQuery(field, queryRelation, new XYRectangle(minX, maxX, minY, maxY));
    }

    /// <summary>
    /// create a query to find all cartesian shapes that intersect a provided linestring (or array of
    /// linestrings) *
    /// </summary>
    public static Query NewLineQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params XYLine[] lines)
    {
        return NewGeometryQuery(field, queryRelation, lines);
    }

    /// <summary>
    /// create a query to find all cartesian shapes that intersect a provided polygon (or array of
    /// polygons) *
    /// </summary>
    public static Query NewPolygonQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params XYPolygon[] polygons)
    {
        return NewGeometryQuery(field, queryRelation, polygons);
    }

    /// <summary>
    /// create a query to find all indexed shapes that comply the {@link QueryRelation} with the
    /// provided point
    /// </summary>
    public static Query NewPointQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params float[] points)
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
    public static Query NewDistanceQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params XYCircle[] circle)
    {
        return NewGeometryQuery(field, queryRelation, circle);
    }

    /// <summary>
    /// create a query to find all indexed geo shapes that intersect a provided geometry collection
    /// note: Components do not support dateline crossing
    /// </summary>
    public static Query NewGeometryQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params XYGeometry[] xyGeometries)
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
    /// Factory method for creating the {@link XYShapeDocValues}
    /// </summary>
    /// <param name = "bytesRef">{@link BytesRef}</param>
    /// <returns>{@link XYShapeDocValues}</returns>
    public static XYShapeDocValues CreateXYShapeDocValues(BytesRef bytesRef)
    {
        return new XYShapeDocValues(bytesRef);
    }
}