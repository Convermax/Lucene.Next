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
public class TestXYRectangle : LuceneTestCase
{
    /// <summary>
    /// maxX must be gte minX
    /// </summary>
    public virtual void TesInvalidMinMaxX()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYRectangle(5, 4, 3, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("5 > 4"));
    }

    /// <summary>
    /// maxY must be gte minY
    /// </summary>
    public virtual void TesInvalidMinMaxY()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYRectangle(4, 5, 5, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("5 > 4"));
    }

    /// <summary>
    /// rectangle values cannot be NaN
    /// </summary>
    public virtual void TestNaN()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYRectangle(Float.NaN, 4, 3, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value NaN"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, Float.NaN, 3, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value NaN"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, 4, Float.NaN, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value NaN"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, 4, 3, Float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value NaN"));
    }

    /// <summary>
    /// rectangle values must be finite
    /// </summary>
    public virtual void TestPositiveInf()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, Float.POSITIVE_INFINITY, 3, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value Inf"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, 4, 3, Float.POSITIVE_INFINITY);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value Inf"));
    }

    /// <summary>
    /// rectangle values must be finite
    /// </summary>
    public virtual void TestNegativeInf()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYRectangle(Float.NEGATIVE_INFINITY, 4, 3, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value -Inf"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, 4, Float.NEGATIVE_INFINITY, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value -Inf"));
    }

    /// <summary>
    /// equals and hashcode
    /// </summary>
    public virtual void TestEqualsAndHashCode()
    {
        XYRectangle rectangle = ShapeTestUtil.NextBox(Random());
        XYRectangle copy = new XYRectangle(rectangle.minX, rectangle.maxX, rectangle.minY, rectangle.maxY);
        AssertEquals(rectangle, copy);
        AssertEquals(rectangle.GetHashCode(), copy.GetHashCode());
        XYRectangle otherRectangle = ShapeTestUtil.NextBox(Random());
        if (Float.Compare(rectangle.minX, otherRectangle.minX) != 0 || Float.Compare(rectangle.maxX, otherRectangle.maxX) != 0 || Float.Compare(rectangle.minY, otherRectangle.minY) != 0 || Float.Compare(rectangle.maxY, otherRectangle.maxY) != 0)
        {
            AssertNotEquals(rectangle, otherRectangle);
            AssertNotEquals(rectangle.GetHashCode(), otherRectangle.GetHashCode());
        }
        else
        {
            AssertEquals(rectangle, otherRectangle);
            AssertEquals(rectangle.GetHashCode(), otherRectangle.GetHashCode());
        }
    }

    /// <summary>
    /// make sure that if a point is inside a circle, it is inside of the bbox as well
    /// </summary>
    public virtual void TestRandomCircleToBBox()
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            float centerX = ShapeTestUtil.NextFloat(Random());
            float centerY = ShapeTestUtil.NextFloat(Random());
            float radius;
            if (Random().NextBoolean())
            {
                radius = Random().NextFloat() * TestUtil.NextInt(Random(), 1, 100000);
            }
            else
            {
                radius = Math.Abs(ShapeTestUtil.NextFloat(Random()));
            }

            XYRectangle bbox = XYRectangle.FromPointDistance(centerX, centerY, radius);
            Component2D component2D = bbox.ToComponent2D();
            int numPointsToTry = 1000;
            for (int i = 0; i < numPointsToTry; i++)
            {
                double x;
                if (Random().NextBoolean())
                {
                    x = Math.Min(float.MaxValue, centerX + radius + Random().NextDouble());
                }
                else
                {
                    x = Math.Max(-float.MaxValue, centerX + radius - Random().NextDouble());
                }

                double y;
                if (Random().NextBoolean())
                {
                    y = Math.Min(float.MaxValue, centerY + radius + Random().NextDouble());
                }
                else
                {
                    y = Math.Max(-float.MaxValue, centerY + radius - Random().NextDouble());
                }

                // cartesian says it's within the circle:
                bool cartesianSays = component2D.Contains(x, y);
                // BBox says its within the box:
                bool bboxSays = x >= bbox.minX && x <= bbox.maxX && y >= bbox.minY && y <= bbox.maxY;
                if (cartesianSays)
                {
                    if (bboxSays == false)
                    {
                        System.@out.Println("  centerX=" + centerX + " centerY=" + centerY + " radius=" + radius);
                        System.@out.Println("  bbox: x=" + bbox.minX + " to " + bbox.maxX + " y=" + bbox.minY + " to " + bbox.maxY);
                        System.@out.Println("  point: x=" + x + " y=" + y);
                        Fail("point was within the distance according to cartesian distance, but the bbox doesn't contain it");
                    }
                }
                else
                {
                }
            }
        }
    }
}