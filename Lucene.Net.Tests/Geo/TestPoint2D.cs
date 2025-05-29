using static Org.Apache.Lucene.Index.PointValues;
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
public class TestPoint2D : LuceneTestCase
{
    public virtual void TestTriangleDisjoint()
    {
        Component2D point2D = Point2D.Create(new Point(0, 0));
        double ax = 4;
        double ay = 4;
        double bx = 5;
        double by = 5;
        double cx = 5;
        double cy = 4;
        AssertFalse(point2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(point2D.IntersectsLine(ax, ay, bx, by));
        AssertFalse(point2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(point2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(Component2D.WithinRelation.DISJOINT, point2D.WithinTriangle(ax, ay, Random().NextBoolean(), bx, by, Random().NextBoolean(), cx, cy, Random().NextBoolean()));
    }

    public virtual void TestTriangleIntersects()
    {
        Component2D point2D = Point2D.Create(new Point(0, 0));
        double ax = 0.0;
        double ay = 0.0;
        double bx = 1;
        double by = 0;
        double cx = 0;
        double cy = 1;
        AssertTrue(point2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertTrue(point2D.IntersectsLine(ax, ay, bx, by));
        AssertFalse(point2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(point2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(Component2D.WithinRelation.CANDIDATE, point2D.WithinTriangle(ax, ay, Random().NextBoolean(), bx, by, Random().NextBoolean(), cx, cy, Random().NextBoolean()));
    }

    public virtual void TestTriangleContains()
    {
        Component2D point2D = Point2D.Create(new Point(0, 0));
        double ax = 0.0;
        double ay = 0.0;
        AssertTrue(point2D.Contains(ax, ay));
        AssertEquals(Component2D.WithinRelation.CANDIDATE, point2D.WithinTriangle(ax, ay, Random().NextBoolean(), ax, ay, Random().NextBoolean(), ax, ay, Random().NextBoolean()));
    }

    public virtual void TestRandomTriangles()
    {
        Component2D point2D = Point2D.Create(new Point(GeoTestUtil.NextLatitude(), GeoTestUtil.NextLongitude()));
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
            Org.Apache.Lucene.Index.PointValues.Relation r = point2D.Relate(tMinX, tMaxX, tMinY, tMaxY);
            if (r == Relation.CELL_OUTSIDE_QUERY)
            {
                AssertFalse(point2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
                AssertFalse(point2D.IntersectsLine(ax, ay, bx, by));
                AssertFalse(point2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
                AssertFalse(point2D.ContainsLine(ax, ay, bx, by));
                AssertEquals(Component2D.WithinRelation.DISJOINT, point2D.WithinTriangle(ax, ay, Random().NextBoolean(), bx, by, Random().NextBoolean(), cx, cy, Random().NextBoolean()));
            }
        }
    }
}