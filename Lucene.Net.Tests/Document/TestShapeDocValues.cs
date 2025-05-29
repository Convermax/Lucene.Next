using static Org.Apache.Lucene.Document.ShapeField.DecodedTriangle;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Geo;
using Org.Apache.Lucene.Tests.Util;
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
public class TestShapeDocValues : LuceneTestCase
{
    private static double TOLERANCE = 1E-7;
    private static readonly string FIELD_NAME = "field";
    public virtual void TestSimpleDocValue()
    {
        ShapeDocValues dv = new LatLonShapeDocValues(GetTessellation(GetTestPolygonWithHole()));
        // tests geometry inside a hole and crossing
        AssertEquals(dv.Relate(LatLonGeometry.Create(new Rectangle(-0.25, -0.24, -3.8, -3.7))), PointValues.Relation.CELL_OUTSIDE_QUERY);
        AssertNotEquals(dv.Relate(LatLonGeometry.Create(new Rectangle(-1.2, 1.2, -1.5, 1.7))), PointValues.Relation.CELL_CROSSES_QUERY);
    }

    public virtual void TestLatLonPolygonBBox()
    {
        Polygon p = GeoTestUtil.NextPolygon();
        if (Area(p) != 0)
        {
            Rectangle expected = (Rectangle)(ComputeBoundingBox(p));
            LatLonShapeDocValuesField dv = LatLonShape.CreateDocValueField(FIELD_NAME, p);
            AssertEquals(expected.minLat, dv.GetBoundingBox().minLat, TOLERANCE);
            AssertEquals(expected.maxLat, dv.GetBoundingBox().maxLat, TOLERANCE);
            AssertEquals(expected.minLon, dv.GetBoundingBox().minLon, TOLERANCE);
            AssertEquals(expected.maxLon, dv.GetBoundingBox().maxLon, TOLERANCE);
        }
    }

    public virtual void TestXYPolygonBBox()
    {
        XYPolygon p = (XYPolygon)(BaseXYShapeTestCase.ShapeType.POLYGON.NextShape());
        XYRectangle expected = (XYRectangle)(ComputeBoundingBox(p));
        XYShapeDocValuesField dv = XYShape.CreateDocValueField(FIELD_NAME, p);
        AssertEquals(expected.minX, dv.GetBoundingBox().minX, TOLERANCE);
        AssertEquals(expected.maxX, dv.GetBoundingBox().maxX, TOLERANCE);
        AssertEquals(expected.minY, dv.GetBoundingBox().minY, TOLERANCE);
        AssertEquals(expected.maxY, dv.GetBoundingBox().maxY, TOLERANCE);
    }

    public virtual void TestLatLonPolygonCentroid()
    {
        Polygon p = GeoTestUtil.NextPolygon();
        Point expected = (Point)(ComputeCentroid(p));
        IList<ShapeField.DecodedTriangle> tess = GetTessellation(p);
        LatLonShapeDocValuesField dvField = LatLonShape.CreateDocValueField(FIELD_NAME, p);
        AssertEquals(tess.Count, dvField.NumberOfTerms());
        AssertEquals(expected.GetLat(), dvField.GetCentroid().GetLat(), TOLERANCE);
        AssertEquals(expected.GetLon(), dvField.GetCentroid().GetLon(), TOLERANCE);
        AssertEquals(TYPE.TRIANGLE, dvField.GetHighestDimensionType());
    }

    public virtual void TestXYPolygonCentroid()
    {
        XYPolygon p = (XYPolygon)(BaseXYShapeTestCase.ShapeType.POLYGON.NextShape());
        XYPoint expected = (XYPoint)(ComputeCentroid(p));
        XYShapeDocValuesField dvField = XYShape.CreateDocValueField(FIELD_NAME, GetTessellation(p));
        AssertEquals(expected.GetX(), dvField.GetCentroid().GetX(), TOLERANCE);
        AssertEquals(expected.GetY(), dvField.GetCentroid().GetY(), TOLERANCE);
        AssertEquals(TYPE.TRIANGLE, dvField.GetHighestDimensionType());
    }

    private Geometry ComputeCentroid(Geometry p)
    {
        IList<ShapeField.DecodedTriangle> tess = GetTessellation(p);
        double totalSignedArea = 0;
        double numXPly = 0;
        double numYPly = 0;
        double ax, bx, cx;
        double ay, by, cy;
        IntFunction<double> decodeX = p is Polygon ? ((x) => GeoEncodingUtils.DecodeLongitude(x)) : ((x) => (double)(XYEncodingUtils.Decode(x)));
        IntFunction<double> decodeY = p is Polygon ? ((y) => GeoEncodingUtils.DecodeLatitude(y)) : ((y) => (double)(XYEncodingUtils.Decode(y)));
        Func<double, double, Geometry> createPoint = p is Polygon ? ((x, y) => new Point(y, x)) : ((x, y) => new XYPoint(x.FloatValue(), y.FloatValue()));
        foreach (ShapeField.DecodedTriangle t in tess)
        {
            ax = decodeX.Apply(t.aX);
            ay = decodeY.Apply(t.aY);
            bx = decodeX.Apply(t.bX);
            by = decodeY.Apply(t.bY);
            cx = decodeX.Apply(t.cX);
            cy = decodeY.Apply(t.cY);
            double signedArea = Math.Abs(0.5D * ((bx - ax) * (cy - ay) - (cx - ax) * (by - ay)));
            // accumulate midPoints and signed area
            numXPly += (((ax + bx + cx) / 3D) * signedArea);
            numYPly += (((ay + by + cy) / 3D) * signedArea);
            totalSignedArea += signedArea;
        }

        totalSignedArea = totalSignedArea == 0D ? 1 : totalSignedArea;
        return createPoint.Apply(numXPly / totalSignedArea, numYPly / totalSignedArea);
    }

    /// <summary>
    /// compute the bounding box from the tessellation; test utils may create self crossing polygons
    /// cleaned by the tessellator
    /// </summary>
    private Geometry ComputeBoundingBox(Geometry p)
    {
        IList<ShapeField.DecodedTriangle> tess = GetTessellation(p);
        IntFunction<double> decodeX = p is Polygon ? ((x) => GeoEncodingUtils.DecodeLongitude(x)) : ((x) => (double)(XYEncodingUtils.Decode(x)));
        IntFunction<double> decodeY = p is Polygon ? ((y) => GeoEncodingUtils.DecodeLatitude(y)) : ((y) => (double)(XYEncodingUtils.Decode(y)));
        Func<double[], double[], Geometry> createRectangle = p is Polygon ? ((min, max) => new Rectangle(min[1], max[1], min[0], max[0])) : ((min, max) => new XYRectangle(min[0].FloatValue(), max[0].FloatValue(), min[1].FloatValue(), max[1].FloatValue()));
        double ax, bx, cx;
        double ay, by, cy;
        double minX = Double.MaxValue;
        double minY = Double.MaxValue;
        double maxX = -Double.MaxValue;
        double maxY = -Double.MaxValue;
        foreach (ShapeField.DecodedTriangle t in tess)
        {
            ax = decodeX.Apply(t.aX);
            ay = decodeY.Apply(t.aY);
            bx = decodeX.Apply(t.bX);
            by = decodeY.Apply(t.bY);
            cx = decodeX.Apply(t.cX);
            cy = decodeY.Apply(t.cY);
            minX = Math.Min(minX, Math.Min(ax, Math.Min(bx, cx)));
            maxX = Math.Max(maxX, Math.Max(ax, Math.Max(bx, cx)));
            minY = Math.Min(minY, Math.Min(ay, Math.Min(by, cy)));
            maxY = Math.Max(maxY, Math.Max(ay, Math.Max(by, cy)));
        }

        return createRectangle.Apply(new double[] { minX, minY }, new double[] { maxX, maxY });
    }

    public virtual void TestExplicitLatLonPolygonCentroid()
    {
        string mp = "POLYGON((-80 -10, -40 -10, -40 10, -80 10, -80 -10))";
        Polygon p = (Polygon)(SimpleWKTShapeParser.Parse(mp));
        IList<ShapeField.DecodedTriangle> tess = GetTessellation(p);
        LatLonShapeDocValuesField dvField = LatLonShape.CreateDocValueField(FIELD_NAME, tess);
        AssertEquals(0D, dvField.GetCentroid().GetLat(), 1E-7);
        AssertEquals(-60.0, dvField.GetCentroid().GetLon(), 1E-7);
        AssertEquals(TYPE.TRIANGLE, dvField.GetHighestDimensionType());
    }

    /// <summary>
    /// ensures consistency between {@link ByteBuffersDataOutput#writeVInt(int)} and {@link
    /// ShapeDocValues#vIntSize(int)} and {@link ByteBuffersDataOutput#writeVLong(long)} and {@link
    /// ShapeDocValues#vLongSize(long)} so the serialization is valid.
    /// </summary>
    public virtual void TestVariableValueSizes()
    {
        // scratch buffer
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        for (int i = 0; i < Random().NextInt(100, 500); ++i)
        {
            // test variable int sizes
            int testInt = Random().NextInt(int.MaxValue);
            long pB = @out.Count();
            @out.WriteVInt(testInt);
            long pA = @out.Count();
            AssertEquals(ShapeDocValues.VIntSize(testInt), (int)((pA - pB)));
            // test variable long sizes
            long testLong = Random().NextLong(long.MaxValue);
            @out.WriteVLong(testLong);
            AssertEquals(ShapeDocValues.VLongSize(testLong), @out.Count() - pA);
        }
    }

    private Polygon GetTestPolygonWithHole()
    {
        Polygon poly = GeoTestUtil.CreateRegularPolygon(0.0, 0.0, 100000, 7);
        Polygon inner = new Polygon(new double[] { -1.0, -1.0, 0.5, 1.0, 1.0, 0.5, -1.0 }, new double[] { 1.0, -1.0, -0.5, -1.0, 1.0, 0.5, 1.0 });
        Polygon inner2 = new Polygon(new double[] { -1.0, -1.0, 0.5, 1.0, 1.0, 0.5, -1.0 }, new double[] { -2.0, -4.0, -3.5, -4.0, -2.0, -2.5, -2.0 });
        return new Polygon(poly.GetPolyLats(), poly.GetPolyLons(), inner, inner2);
    }

    private IList<ShapeField.DecodedTriangle> GetTessellation(Geometry p)
    {
        if (p is Polygon)
        {
            return GetTessellation((Polygon)(p));
        }
        else if (p is XYPolygon)
        {
            return GetTessellation((XYPolygon)(p));
        }

        throw new ArgumentException("invalid geometry type: " + p.GetType());
    }

    private IList<ShapeField.DecodedTriangle> GetTessellation(Polygon p)
    {
        Org.Apache.Lucene.Document.Field[] fields = LatLonShape.CreateIndexableFields(FIELD_NAME, p);
        IList<ShapeField.DecodedTriangle> tess = new List(fields.Length);
        foreach (Org.Apache.Lucene.Document.Field f in fields)
        {
            ShapeField.DecodedTriangle d = new ShapeField.DecodedTriangle();
            ShapeField.DecodeTriangle(f.BinaryValue().bytes, d);
            tess.Add(d);
        }

        return tess;
    }

    private IList<ShapeField.DecodedTriangle> GetTessellation(XYPolygon p)
    {
        Org.Apache.Lucene.Document.Field[] fields = XYShape.CreateIndexableFields(FIELD_NAME, p, true);
        IList<ShapeField.DecodedTriangle> tess = new List(fields.Length);
        foreach (Org.Apache.Lucene.Document.Field f in fields)
        {
            ShapeField.DecodedTriangle d = new ShapeField.DecodedTriangle();
            ShapeField.DecodeTriangle(f.BinaryValue().bytes, d);
            tess.Add(d);
        }

        return tess;
    }

    /// <summary>
    /// Compute signed area of rectangle
    /// </summary>
    private static double Area(Polygon p)
    {
        return (p.maxLon - p.minLon) * (p.maxLat - p.minLat);
    }
}
