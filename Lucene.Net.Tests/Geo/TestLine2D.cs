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
public class TestLine2D : LuceneTestCase
{
    public virtual void TestTriangleDisjoint()
    {
        Line line = new Line(new double[] { 0, 1, 2, 3 }, new double[] { 0, 0, 2, 2 });
        Component2D line2D = Line2D.Create(line);
        int ax = GeoEncodingUtils.EncodeLongitude(4);
        int ay = GeoEncodingUtils.EncodeLatitude(4);
        int bx = GeoEncodingUtils.EncodeLongitude(5);
        int by = GeoEncodingUtils.EncodeLatitude(5);
        int cx = GeoEncodingUtils.EncodeLongitude(5);
        int cy = GeoEncodingUtils.EncodeLatitude(4);
        AssertFalse(line2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(line2D.IntersectsLine(ax, ay, bx, by));
        AssertFalse(line2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(line2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(Component2D.WithinRelation.DISJOINT, line2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
    }

    public virtual void TestTriangleIntersects()
    {
        Line line = new Line(new double[] { 0.5, 0, 1, 2, 3 }, new double[] { 0.5, 0, 0, 2, 2 });
        Component2D line2D = Line2D.Create(line);
        int ax = GeoEncodingUtils.EncodeLongitude(0.0);
        int ay = GeoEncodingUtils.EncodeLatitude(0.0);
        int bx = GeoEncodingUtils.EncodeLongitude(1);
        int by = GeoEncodingUtils.EncodeLatitude(0);
        int cx = GeoEncodingUtils.EncodeLongitude(0);
        int cy = GeoEncodingUtils.EncodeLatitude(1);
        AssertTrue(line2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertTrue(line2D.IntersectsLine(ax, ay, bx, by));
        AssertFalse(line2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(line2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(Component2D.WithinRelation.NOTWITHIN, line2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
    }

    public virtual void TestTriangleContains()
    {
        Line line = new Line(new double[] { 0.5, 0, 1, 2, 3 }, new double[] { 0.5, 0, 0, 2, 2 });
        Component2D line2D = Line2D.Create(line);
        int ax = GeoEncodingUtils.EncodeLongitude(-10);
        int ay = GeoEncodingUtils.EncodeLatitude(-10);
        int bx = GeoEncodingUtils.EncodeLongitude(4);
        int by = GeoEncodingUtils.EncodeLatitude(-10);
        int cx = GeoEncodingUtils.EncodeLongitude(4);
        int cy = GeoEncodingUtils.EncodeLatitude(30);
        AssertTrue(line2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(line2D.IntersectsLine(bx, by, cx, cy));
        AssertFalse(line2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(line2D.ContainsLine(bx, by, cx, cy));
        AssertEquals(Component2D.WithinRelation.CANDIDATE, line2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
    }

    public virtual void TestRandomTriangles()
    {
        Line line = GeoTestUtil.NextLine();
        Component2D line2D = Line2D.Create(line);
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
            Org.Apache.Lucene.Index.PointValues.Relation r = line2D.Relate(tMinX, tMaxX, tMinY, tMaxY);
            if (r == Relation.CELL_OUTSIDE_QUERY)
            {
                AssertFalse(line2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
                AssertFalse(line2D.IntersectsLine(ax, ay, bx, by));
                AssertFalse(line2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
                AssertFalse(line2D.ContainsLine(ax, ay, bx, by));
                AssertEquals(Component2D.WithinRelation.DISJOINT, line2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
            }
            else if (line2D.ContainsTriangle(ax, ay, bx, by, cx, cy))
            {
                AssertNotEquals(Component2D.WithinRelation.CANDIDATE, line2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
            }
        }
    }
}