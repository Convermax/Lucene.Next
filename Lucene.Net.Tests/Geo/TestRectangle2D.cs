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
public class TestRectangle2D : LuceneTestCase
{
    public virtual void TestTriangleDisjoint()
    {
        XYRectangle rectangle = new XYRectangle(0F, 1F, 0F, 1F);
        Component2D rectangle2D = Rectangle2D.Create(rectangle);
        float ax = 4F;
        float ay = 4F;
        float bx = 5F;
        float by = 5F;
        float cx = 5F;
        float cy = 4F;
        AssertFalse(rectangle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(rectangle2D.IntersectsLine(ax, ay, bx, by));
        AssertFalse(rectangle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(rectangle2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(Component2D.WithinRelation.DISJOINT, rectangle2D.WithinTriangle(ax, ay, Random().NextBoolean(), bx, by, Random().NextBoolean(), cx, cy, Random().NextBoolean()));
    }

    public virtual void TestTriangleIntersects()
    {
        XYRectangle rectangle = new XYRectangle(0F, 1F, 0F, 1F);
        Component2D rectangle2D = Rectangle2D.Create(rectangle);
        float ax = 0.5F;
        float ay = 0.5F;
        float bx = 2F;
        float by = 2F;
        float cx = 0.5F;
        float cy = 2F;
        AssertTrue(rectangle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertTrue(rectangle2D.IntersectsLine(ax, ay, bx, by));
        AssertFalse(rectangle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(rectangle2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(Component2D.WithinRelation.NOTWITHIN, rectangle2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
    }

    public virtual void TestTriangleContains()
    {
        XYRectangle rectangle = new XYRectangle(0, 1, 0, 1);
        Component2D rectangle2D = Rectangle2D.Create(rectangle);
        float ax = 0.25F;
        float ay = 0.25F;
        float bx = 0.5F;
        float by = 0.5F;
        float cx = 0.5F;
        float cy = 0.25F;
        AssertTrue(rectangle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertTrue(rectangle2D.IntersectsLine(ax, ay, bx, by));
        AssertTrue(rectangle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertTrue(rectangle2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(Component2D.WithinRelation.NOTWITHIN, rectangle2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
    }

    public virtual void TestRandomTriangles()
    {
        Random random = Random();
        XYRectangle rectangle = ShapeTestUtil.NextBox(random);
        Component2D rectangle2D = Rectangle2D.Create(rectangle);
        for (int i = 0; i < 100; i++)
        {
            float ax = ShapeTestUtil.NextFloat(random);
            float ay = ShapeTestUtil.NextFloat(random);
            float bx = ShapeTestUtil.NextFloat(random);
            float by = ShapeTestUtil.NextFloat(random);
            float cx = ShapeTestUtil.NextFloat(random);
            float cy = ShapeTestUtil.NextFloat(random);
            float tMinX = StrictMath.Min(StrictMath.Min(ax, bx), cx);
            float tMaxX = StrictMath.Max(StrictMath.Max(ax, bx), cx);
            float tMinY = StrictMath.Min(StrictMath.Min(ay, by), cy);
            float tMaxY = StrictMath.Max(StrictMath.Max(ay, by), cy);
            PointValues.Relation r = rectangle2D.Relate(tMinX, tMaxX, tMinY, tMaxY);
            if (r == PointValues.Relation.CELL_OUTSIDE_QUERY)
            {
                AssertFalse(rectangle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
                AssertFalse(rectangle2D.IntersectsLine(ax, ay, bx, by));
                AssertFalse(rectangle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
                AssertFalse(rectangle2D.ContainsLine(ax, ay, bx, by));
                AssertEquals(Component2D.WithinRelation.DISJOINT, rectangle2D.WithinTriangle(ax, ay, true, bx, by, true, cx, cy, true));
            }
            else if (r == PointValues.Relation.CELL_INSIDE_QUERY)
            {
                AssertTrue(rectangle2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
                AssertTrue(rectangle2D.IntersectsLine(ax, ay, bx, by));
                AssertTrue(rectangle2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
                AssertTrue(rectangle2D.ContainsLine(ax, ay, bx, by));
            }
        }
    }

    public virtual void TestEqualsAndHashCode()
    {
        Random random = Random();
        XYRectangle xyRectangle = ShapeTestUtil.NextBox(random);
        Component2D rectangle2D = Rectangle2D.Create(xyRectangle);
        Component2D copy = Rectangle2D.Create(xyRectangle);
        AssertEquals(rectangle2D, copy);
        AssertEquals(rectangle2D.GetHashCode(), copy.GetHashCode());
        XYRectangle otherXYRectangle = ShapeTestUtil.NextBox(random);
        Component2D otherRectangle2D = Rectangle2D.Create(otherXYRectangle);
        if (Double.Compare(rectangle2D.GetMinX(), otherRectangle2D.GetMinX()) != 0 || Double.Compare(rectangle2D.GetMaxX(), otherRectangle2D.GetMaxX()) != 0 || Double.Compare(rectangle2D.GetMinY(), otherRectangle2D.GetMinY()) != 0 || Double.Compare(rectangle2D.GetMaxY(), otherRectangle2D.GetMaxY()) != 0)
        {
            AssertNotEquals(rectangle2D, otherRectangle2D);
            AssertNotEquals(rectangle2D.GetHashCode(), otherRectangle2D.GetHashCode());
        }
        else
        {
            AssertEquals(rectangle2D, otherRectangle2D);
            AssertEquals(rectangle2D.GetHashCode(), otherRectangle2D.GetHashCode());
        }
    }
}