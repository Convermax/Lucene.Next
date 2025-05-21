using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Geo;
public class TestCircle2D : LuceneTestCase
{
    public virtual void TestTriangleDisjoint()
    {
        Component2D circle2D;
        if (Random().NextBoolean())
        {
            Circle circle = new Circle(0, 0, 100);
            circle2D = LatLonGeometry.Create(circle);
        }
        else
        {
            XYCircle xyCircle = new XYCircle(0, 0, 1);
            circle2D = XYGeometry.Create(xyCircle);
        }

        double ax = 4;
        double ay = 4;
        double bx = 5;
        double by = 5;
        double cx = 5;
        double cy = 4;
        AssertFalse(circle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(circle2D.IntersectsLine(ax, ay, bx, by));
        AssertFalse(circle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(circle2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(Component2D.WithinRelation.DISJOINT, circle2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
    }

    public virtual void TestTriangleIntersects()
    {
        Component2D circle2D;
        if (Random().NextBoolean())
        {
            Circle circle = new Circle(0, 0, 1000000);
            circle2D = LatLonGeometry.Create(circle);
        }
        else
        {
            XYCircle xyCircle = new XYCircle(0, 0, 10);
            circle2D = XYGeometry.Create(xyCircle);
        }

        double ax = -20;
        double ay = 1;
        double bx = 20;
        double by = 1;
        double cx = 0;
        double cy = 90;
        AssertTrue(circle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertTrue(circle2D.IntersectsLine(ax, ay, bx, by));
        AssertFalse(circle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(circle2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(Component2D.WithinRelation.NOTWITHIN, circle2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
    }

    public virtual void TestTriangleDateLineIntersects()
    {
        Component2D circle2D = LatLonGeometry.Create(new Circle(0, 179, 222400));
        double ax = -179;
        double ay = 1;
        double bx = -179;
        double by = -1;
        double cx = -178;
        double cy = 0;
        // we just touch the edge from the dateline
        AssertTrue(circle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertTrue(circle2D.IntersectsLine(ax, ay, bx, by));
        AssertFalse(circle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(circle2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(Component2D.WithinRelation.NOTWITHIN, circle2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
    }

    public virtual void TestTriangleContains()
    {
        Component2D circle2D;
        if (Random().NextBoolean())
        {
            Circle circle = new Circle(0, 0, 1000000);
            circle2D = LatLonGeometry.Create(circle);
        }
        else
        {
            XYCircle xyCircle = new XYCircle(0, 0, 1);
            circle2D = XYGeometry.Create(xyCircle);
        }

        double ax = 0.25;
        double ay = 0.25;
        double bx = 0.5;
        double by = 0.5;
        double cx = 0.5;
        double cy = 0.25;
        AssertTrue(circle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertTrue(circle2D.IntersectsLine(ax, ay, bx, by));
        AssertTrue(circle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertTrue(circle2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(Component2D.WithinRelation.NOTWITHIN, circle2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
    }

    public virtual void TestTriangleWithin()
    {
        Component2D circle2D;
        if (Random().NextBoolean())
        {
            Circle circle = new Circle(0, 0, 1000);
            circle2D = LatLonGeometry.Create(circle);
        }
        else
        {
            XYCircle xyCircle = new XYCircle(0, 0, 1);
            circle2D = XYGeometry.Create(xyCircle);
        }

        double ax = -20;
        double ay = -20;
        double bx = 20;
        double by = -20;
        double cx = 0;
        double cy = 20;
        AssertTrue(circle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(circle2D.IntersectsLine(bx, by, cx, cy));
        AssertFalse(circle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(circle2D.ContainsLine(bx, by, cx, cy));
        AssertEquals(Component2D.WithinRelation.CANDIDATE, circle2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
    }

    public virtual void TestRandomTriangles()
    {
        Component2D circle2D;
        if (Random().NextBoolean())
        {
            Circle circle = GeoTestUtil.NextCircle();
            circle2D = LatLonGeometry.Create(circle);
        }
        else
        {
            XYCircle circle = ShapeTestUtil.NextCircle();
            circle2D = XYGeometry.Create(circle);
        }

        for (int i = 0; i < 100; i++)
        {
            double ax = GeoTestUtil.NextLongitude();
            double ay = GeoTestUtil.NextLatitude();
            double bx = GeoTestUtil.NextLongitude();
            double by = GeoTestUtil.NextLatitude();
            double cx = GeoTestUtil.NextLongitude();
            double cy = GeoTestUtil.NextLatitude();
            double tMinX = StrictMath.Min(StrictMath.Min(ax, bx), cx);
            double tMaxX = StrictMath.Max(StrictMath.Max(ax, bx), cx);
            double tMinY = StrictMath.Min(StrictMath.Min(ay, by), cy);
            double tMaxY = StrictMath.Max(StrictMath.Max(ay, by), cy);
            PointValues.Relation r = circle2D.Relate(tMinX, tMaxX, tMinY, tMaxY);
            if (r == PointValues.Relation.CELL_OUTSIDE_QUERY)
            {
                AssertFalse(circle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
                AssertFalse(circle2D.IntersectsLine(ax, ay, bx, by));
                AssertFalse(circle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
                AssertFalse(circle2D.ContainsLine(ax, ay, bx, by));
                AssertEquals(Component2D.WithinRelation.DISJOINT, circle2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
            }
            else if (r == PointValues.Relation.CELL_INSIDE_QUERY)
            {
                AssertTrue(circle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
                AssertTrue(circle2D.IntersectsLine(ax, ay, bx, by));
                AssertTrue(circle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
                AssertTrue(circle2D.ContainsLine(ax, ay, bx, by));
                AssertNotEquals(Component2D.WithinRelation.CANDIDATE, circle2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
            }
        }
    }

    public virtual void TestLineIntersects()
    {
        Component2D circle2D;
        if (Random().NextBoolean())
        {
            Circle circle = new Circle(0, 0, 35000);
            circle2D = LatLonGeometry.Create(circle);
        }
        else
        {
            XYCircle xyCircle = new XYCircle(0, 0, 0.3F);
            circle2D = XYGeometry.Create(xyCircle);
        }

        double ax = -0.25;
        double ay = 0.25;
        double bx = 0.25;
        double by = 0.25;
        double cx = 0.2;
        double cy = 0.25;
        // Test A->B, circle touches center of line, line is less than 1 unit long
        AssertTrue(circle2D.IntersectsLine(ax, ay, bx, by));
        // Test B->C, circle doesn't touch line itself, but touches extended line at t > 1
        AssertFalse(circle2D.IntersectsLine(bx, by, cx, cy));
        // Test C->B, circle doesn't touch line itself, but touches extended line at t < 0
        AssertFalse(circle2D.IntersectsLine(cx, cy, bx, by));
    }
}