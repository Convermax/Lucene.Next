using static Org.Apache.Lucene.Geo.XYEncodingUtils;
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
public abstract class BaseXYShapeTestCase : BaseSpatialTestCase
{
    protected abstract override ShapeType GetShapeType();
    protected override object NextShape()
    {
        return GetShapeType().NextShape();
    }

    /// <summary>
    /// factory method to create a new bounding box query
    /// </summary>
    protected override Query NewRectQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, double minX, double maxX, double minY, double maxY)
    {
        return XYShape.NewBoxQuery(field, queryRelation, (float)(minX), (float)(maxX), (float)(minY), (float)(maxY));
    }

    /// <summary>
    /// factory method to create a new line query
    /// </summary>
    protected override Query NewLineQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] lines)
    {
        return XYShape.NewLineQuery(field, queryRelation, DummyArrays.Stream(lines).ToArray<XYLine[]>());
    }

    /// <summary>
    /// factory method to create a new polygon query
    /// </summary>
    protected override Query NewPolygonQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] polygons)
    {
        return XYShape.NewPolygonQuery(field, queryRelation, DummyArrays.Stream(polygons).ToArray<XYPolygon[]>());
    }

    protected override Query NewPointsQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] points)
    {
        return XYShape.NewPointQuery(field, queryRelation, DummyArrays.Stream(points).ToArray<float[][]>());
    }

    protected override Query NewDistanceQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, object circle)
    {
        return XYShape.NewDistanceQuery(field, queryRelation, (XYCircle)(circle));
    }

    protected override Component2D ToPoint2D(params object[] points)
    {
        float[][] p = DummyArrays.Stream(points).ToArray<float[][]>();
        XYPoint[] pointArray = new XYPoint[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            pointArray[i] = new XYPoint(p[i][0], p[i][1]);
        }

        return XYGeometry.Create(pointArray);
    }

    protected override Component2D ToLine2D(params object[] lines)
    {
        return XYGeometry.Create(Arrays.Stream(lines).ToArray<XYLine[]>());
    }

    protected override Component2D ToPolygon2D(params object[] polygons)
    {
        return XYGeometry.Create(Arrays.Stream(polygons).ToArray<XYPolygon[]>());
    }

    protected override Component2D ToRectangle2D(double minX, double maxX, double minY, double maxY)
    {
        return XYGeometry.Create(new XYRectangle((float)(minX), (float)(maxX), (float)(minY), (float)(maxY)));
    }

    protected override Component2D ToCircle2D(object circle)
    {
        return XYGeometry.Create((XYCircle)(circle));
    }

    public override XYRectangle RandomQueryBox()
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
    public override XYLine NextLine()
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
        float[][] points = new float[numPoints][2];
        for (int i = 0; i < numPoints; i++)
        {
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
    protected enum ShapeType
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