using static Lucene.Geo.GeoEncodingUtils;
using static Lucene.Tests.Geo.GeoTestUtil;
using static Lucene.Document.ShapeField;
using Lucene.Geo;
using Lucene.Search;
using Lucene.Tests.Geo;
using Lucene.Tests.Util;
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
public abstract class BaseLatLonSpatialTestCase : BaseSpatialTestCase<BaseLatLonSpatialTestCase.ShapeType>
{
    //protected abstract override ShapeType GetShapeType();
    protected override object NextShape()
    {
        return GetShapeType().NextShape();
    }

    protected override Component2D ToLine2D(params object[] lines)
    {
        return LatLonGeometry.Create(DummyArrays.Stream(lines.Cast<LatLonGeometry>()).ToArray());
    }

    protected override Component2D ToPolygon2D(params object[] polygons)
    {
        return LatLonGeometry.Create(DummyArrays.Stream(polygons.Cast<LatLonGeometry>()).ToArray());
    }

    protected override Component2D ToRectangle2D(double minX, double maxX, double minY, double maxY)
    {
        return LatLonGeometry.Create(new Rectangle(minY, maxY, minX, maxX));
    }

    protected override Component2D ToPoint2D(params object[] points)
    {
        double[][] p = DummyArrays.Stream(points.Cast<double[]>()).ToArray();
        Point[] pointArray = new Point[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            pointArray[i] = new Point(p[i][0], p[i][1]);
        }

        return LatLonGeometry.Create(pointArray);
    }

    protected override Component2D ToCircle2D(object circle)
    {
        return LatLonGeometry.Create((Circle)(circle));
    }

    protected override Circle NextCircle()
    {
        double radiusMeters = Random().NextDouble() * GeoUtils.EARTH_MEAN_RADIUS_METERS * Math.PI / 2.0 + 1.0;
        return new Circle(NextLatitude(), NextLongitude(), radiusMeters);
    }

    protected override Rectangle RandomQueryBox()
    {
        return GeoTestUtil.NextBox();
    }

    protected override object[] NextPoints()
    {
        int numPoints = TestUtil.NextInt(Random(), 1, 20);
        double[][] points = new double[numPoints][];
        for (int i = 0; i < numPoints; i++)
        {
            points[i] = new double[2];
            points[i][0] = NextLatitude();
            points[i][1] = NextLongitude();
        }

        return points;
    }

    protected override double RectMinX(object rect)
    {
        return ((Rectangle)(rect)).minLon;
    }

    protected override double RectMaxX(object rect)
    {
        return ((Rectangle)(rect)).maxLon;
    }

    protected override double RectMinY(object rect)
    {
        return ((Rectangle)(rect)).minLat;
    }

    /// <summary>
    /// factory method to create a new polygon query
    /// </summary>
    protected virtual Query NewPolygonQuery(string field, Lucene.Document.ShapeField.QueryRelation queryRelation, params Polygon[] polygons)
    {
        return LatLonShape.NewPolygonQuery(field, queryRelation, polygons);
    }

    protected override double RectMaxY(object rect)
    {
        return ((Rectangle)(rect)).maxLat;
    }

    protected override bool RectCrossesDateline(object rect)
    {
        return ((Rectangle)(rect)).CrossesDateline();
    }

    protected override Line NextLine()
    {
        return GeoTestUtil.NextLine();
    }

    protected override Polygon NextPolygon()
    {
        return GeoTestUtil.NextPolygon();
    }

    protected override Encoder GetEncoder()
    {
        return new AnonymousEncoder();
    }

    private sealed class AnonymousEncoder : Encoder
    {
        internal override double DecodeX(int encoded)
        {
            return DecodeLongitude(encoded);
        }

        internal override double DecodeY(int encoded)
        {
            return DecodeLatitude(encoded);
        }

        internal override double QuantizeX(double raw)
        {
            return DecodeLongitude(EncodeLongitude(raw));
        }

        internal override double QuantizeXCeil(double raw)
        {
            return DecodeLongitude(EncodeLongitudeCeil(raw));
        }

        internal override double QuantizeY(double raw)
        {
            return DecodeLatitude(EncodeLatitude(raw));
        }

        internal override double QuantizeYCeil(double raw)
        {
            return DecodeLatitude(EncodeLatitudeCeil(raw));
        }
    }

    /// <summary>
    /// internal shape type for testing different shape types
    /// </summary>
    public enum ShapeType
    {
        POINT,
        LINE,
        POLYGON,
        MIXED
    }
}


public static class BaseLatLonSpatialTestCaseShapeTypeUtils
{
    static BaseLatLonSpatialTestCase.ShapeType[] subList = new BaseLatLonSpatialTestCase.ShapeType[] {
        BaseLatLonSpatialTestCase.ShapeType.POINT,
        BaseLatLonSpatialTestCase.ShapeType.LINE,
        BaseLatLonSpatialTestCase.ShapeType.POLYGON
    };
    //TODO: this instance of new Random() should be from parent class, but its go from nowhere
    public static object NextShape(this BaseLatLonSpatialTestCase.ShapeType type)
    {
        switch (type)
        {
            case BaseLatLonSpatialTestCase.ShapeType.POINT:
                return GeoTestUtil.NextPoint();
            case BaseLatLonSpatialTestCase.ShapeType.LINE:
                return GeoTestUtil.NextLine();
            case BaseLatLonSpatialTestCase.ShapeType.POLYGON:
                while (true)
                {
                    Polygon p = GeoTestUtil.NextPolygon();
                    try
                    {
                        Tessellator.Tessellate(p, new Random().NextBoolean());
                        return p;
                    }
                    catch (ArgumentException e)
                    {
                        // if we can't tessellate; then random polygon generator created a malformed shape
                    }
                }
            case BaseLatLonSpatialTestCase.ShapeType.MIXED:
                return RandomPicks.RandomFrom(new Random(), subList).NextShape();
            default:
                throw new NotImplementedException();
        }
    }
}