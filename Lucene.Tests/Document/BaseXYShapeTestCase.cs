using static Lucene.Geo.XYEncodingUtils;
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
public abstract class BaseXYShapeTestCase : BaseSpatialTestCase<BaseXYShapeTestCase.ShapeType>
{
    //protected abstract override ShapeType GetShapeType();
    protected override object NextShape()
    {
        return GetShapeType().NextShape();
    }

    /// <summary>
    /// factory method to create a new bounding box query
    /// </summary>
    protected override Query NewRectQuery(string field, Lucene.Document.ShapeField.QueryRelation queryRelation, double minX, double maxX, double minY, double maxY)
    {
        return XYShape.NewBoxQuery(field, queryRelation, (float)(minX), (float)(maxX), (float)(minY), (float)(maxY));
    }

    /// <summary>
    /// factory method to create a new line query
    /// </summary>
    protected override Query NewLineQuery(string field, Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] lines)
    {
        return XYShape.NewLineQuery(field, queryRelation, DummyArrays.Stream(lines.Cast<XYLine>()).ToArray());
    }

    /// <summary>
    /// factory method to create a new polygon query
    /// </summary>
    protected override Query NewPolygonQuery(string field, Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] polygons)
    {
        return XYShape.NewPolygonQuery(field, queryRelation, DummyArrays.Stream(polygons.Cast<XYPolygon>()).ToArray());
    }

    protected override Query NewPointsQuery(string field, Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] points)
    {
        return XYShape.NewPointQuery(field, queryRelation, DummyArrays.Stream(points.Cast<float[]>()).ToArray());
    }

    protected override Query NewDistanceQuery(string field, Lucene.Document.ShapeField.QueryRelation queryRelation, object circle)
    {
        return XYShape.NewDistanceQuery(field, queryRelation, (XYCircle)(circle));
    }

    protected override Component2D ToPoint2D(params object[] points)
    {
        float[][] p = (float[][])DummyArrays.Stream(points.Cast<float[]>()).ToArray();
        XYPoint[] pointArray = new XYPoint[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            pointArray[i] = new XYPoint(p[i][0], p[i][1]);
        }

        return XYGeometry.Create(pointArray);
    }

    protected override Component2D ToLine2D(params object[] lines)
    {
        return XYGeometry.Create(DummyArrays.Stream(lines.Cast<XYGeometry>()).ToArray());
    }

    protected override Component2D ToPolygon2D(params object[] polygons)
    {
        return XYGeometry.Create(DummyArrays.Stream(polygons.Cast<XYGeometry>()).ToArray());
    }

    protected override Component2D ToRectangle2D(double minX, double maxX, double minY, double maxY)
    {
        return XYGeometry.Create(new XYRectangle((float)(minX), (float)(maxX), (float)(minY), (float)(maxY)));
    }

    protected override Component2D ToCircle2D(object circle)
    {
        return XYGeometry.Create((XYCircle)(circle));
    }

    protected override XYRectangle RandomQueryBox()
    {
        return ShapeTestUtil.NextBox(Random());
    }

    protected override double RectMinX(object rect)
    {
        return ((XYRectangle)(rect)).minX;
    }

    protected override double RectMaxX(object rect)
    {
        return ((XYRectangle)(rect)).maxX;
    }

    protected override double RectMinY(object rect)
    {
        return ((XYRectangle)(rect)).minY;
    }

    protected override double RectMaxY(object rect)
    {
        return ((XYRectangle)(rect)).maxY;
    }

    protected override bool RectCrossesDateline(object rect)
    {
        return false;
    }

    /// <summary>
    /// use {@link ShapeTestUtil#nextPolygon()} to create a random line
    /// </summary>
    protected override XYLine NextLine()
    {
        return ShapeTestUtil.NextLine();
    }

    protected override XYPolygon NextPolygon()
    {
        return ShapeTestUtil.NextPolygon();
    }

    protected override object[] NextPoints()
    {
        Random random = Random();
        int numPoints = TestUtil.NextInt(random, 1, 20);
        float[][] points = new float[numPoints][];
        for (int i = 0; i < numPoints; i++)
        {
            points[i] = new float[2];
            points[i][0] = ShapeTestUtil.NextFloat(random);
            points[i][1] = ShapeTestUtil.NextFloat(random);
        }

        return points;
    }

    protected override object NextCircle()
    {
        return ShapeTestUtil.NextCircle();
    }

    protected override Encoder GetEncoder()
    {
        return new AnonymousEncoder();
    }

    private sealed class AnonymousEncoder : Encoder
    {
        internal override double DecodeX(int encoded)
        {
            return Decode(encoded);
        }

        internal override double DecodeY(int encoded)
        {
            return Decode(encoded);
        }

        internal override double QuantizeX(double raw)
        {
            return Decode(Encode((float)(raw)));
        }

        internal override double QuantizeXCeil(double raw)
        {
            return Decode(Encode((float)(raw)));
        }

        internal override double QuantizeY(double raw)
        {
            return Decode(Encode((float)(raw)));
        }

        internal override double QuantizeYCeil(double raw)
        {
            return Decode(Encode((float)(raw)));
        }
    }

    /// <summary>
    /// internal shape type for testing different shape types
    /// </summary>
    public enum ShapeType
    {
        // POINT {
        // 
        //     @Override
        //     public XYPoint nextShape() {
        //         return ShapeTestUtil.nextXYPoint();
        //     }
        // }
        // 
        POINT,
        // LINE {
        // 
        //     @Override
        //     public XYLine nextShape() {
        //         return ShapeTestUtil.nextLine();
        //     }
        // }
        // 
        LINE,
        // POLYGON {
        // 
        //     @Override
        //     public XYPolygon nextShape() {
        //         while (true) {
        //             XYPolygon p = ShapeTestUtil.nextPolygon();
        //             try {
        //                 Tessellator.tessellate(p, true);
        //                 return p;
        //             } catch (IllegalArgumentException _) {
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
    // private static final ShapeType[] subList = new ShapeType[] { POINT, LINE, POLYGON };
    // public abstract Object nextShape();
    // --------------------
    }
}

public static class BaseXYShapeTestCaseShapeTypeUtils
{
    static BaseXYShapeTestCase.ShapeType[] subList = new BaseXYShapeTestCase.ShapeType[] 
    {
        BaseXYShapeTestCase.ShapeType.POINT,
        BaseXYShapeTestCase.ShapeType.LINE,
        BaseXYShapeTestCase.ShapeType.POLYGON 
    };
    public static object NextShape(this BaseXYShapeTestCase.ShapeType type) 
    {
        switch (type)
        {
            case BaseXYShapeTestCase.ShapeType.POINT:
                return ShapeTestUtil.NextXYPoint();
            case BaseXYShapeTestCase.ShapeType.LINE:
                return ShapeTestUtil.NextLine();
            case BaseXYShapeTestCase.ShapeType.POLYGON:
                while (true)
                {
                    XYPolygon p = ShapeTestUtil.NextPolygon();
                    try
                    {
                        Tessellator.Tessellate(p, true);
                        return p;
                    }
                    catch (ArgumentException e)
                    {
                        // if we can't tessellate; then random polygon generator created a malformed shape
                    }
                }
            case BaseXYShapeTestCase.ShapeType.MIXED:
                return RandomPicks.RandomFrom(new Random(), subList).NextShape();
            default:
                throw new NotImplementedException();
        }
    }

}