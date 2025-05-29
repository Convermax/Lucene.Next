using static Org.Apache.Lucene.Geo.GeoEncodingUtils;
using static Org.Apache.Lucene.Tests.Geo.GeoTestUtil;
using static Org.Apache.Lucene.Document.ShapeField;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Search;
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
public abstract class BaseLatLonSpatialTestCase : BaseSpatialTestCase
{
    protected abstract override ShapeType GetShapeType();
    protected override object NextShape()
    {
        return GetShapeType().NextShape();
    }

    protected override Component2D ToLine2D(params object[] lines)
    {
        return LatLonGeometry.Create(Arrays.Stream(lines).ToArray<Line[]>());
    }

    protected override Component2D ToPolygon2D(params object[] polygons)
    {
        return LatLonGeometry.Create(Arrays.Stream(polygons).ToArray<Polygon[]>());
    }

    protected override Component2D ToRectangle2D(double minX, double maxX, double minY, double maxY)
    {
        return LatLonGeometry.Create(new Rectangle(minY, maxY, minX, maxX));
    }

    protected override Component2D ToPoint2D(params object[] points)
    {
        double[][] p = DummyArrays.Stream(points).ToArray<double[][]>();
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

    public override Rectangle RandomQueryBox()
    {
        return GeoTestUtil.NextBox();
    }

    protected override object[] NextPoints()
    {
        int numPoints = TestUtil.NextInt(Random(), 1, 20);
        double[][] points = new double[numPoints][2];
        for (int i = 0; i < numPoints; i++)
        {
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
    protected virtual Query NewPolygonQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params Polygon[] polygons)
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

    public override Line NextLine()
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
    protected enum ShapeType
    {
        // POINT {
        // 
        //     @Override
        //     public Point nextShape() {
        //         return GeoTestUtil.nextPoint();
        //     }
        // }
        // 
        POINT,
        // LINE {
        // 
        //     @Override
        //     public Line nextShape() {
        //         return GeoTestUtil.nextLine();
        //     }
        // }
        // 
        LINE,
        // POLYGON {
        // 
        //     @Override
        //     public Polygon nextShape() {
        //         while (true) {
        //             Polygon p = GeoTestUtil.nextPolygon();
        //             try {
        //                 Tessellator.tessellate(p, random().nextBoolean());
        //                 return p;
        //             } catch (@SuppressWarnings("unused") IllegalArgumentException e) {
        //                 // if we can't tessellate; then random polygon generator created a malformed shape
        //             }
        //         }
        //     }
        // }
        // 
        POLYGON,
        // MIXED {
        // 
        //     @Override
        //     public Object nextShape() {
        //         return RandomPicks.randomFrom(random(), subList).nextShape();
        //     }
        // }
        // 
        MIXED
    // --------------------
    // TODO enum body members
    // static ShapeType[] subList;
    // static {
    //     subList = new ShapeType[] { POINT, LINE, POLYGON };
    // }
    // public abstract Object nextShape();
    // --------------------
    }
}