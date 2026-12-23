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

namespace Lucene.Geo;
public class TestXYRectangle : LuceneTestCase
{
    /// <summary>
    /// maxX must be gte minX
    /// </summary>
    public virtual void TesInvalidMinMaxX()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYRectangle(float.NaN, 4, 3, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value NaN"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, float.NaN, 3, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value NaN"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, 4, float.NaN, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value NaN"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, 4, 3, float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value NaN"));
    }

    /// <summary>
    /// rectangle values must be finite
    /// </summary>
    public virtual void TestPositiveInf()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, float.PositiveInfinity, 3, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value Inf"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, 4, 3, float.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value Inf"));
    }

    /// <summary>
    /// rectangle values must be finite
    /// </summary>
    public virtual void TestNegativeInf()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYRectangle(float.NegativeInfinity, 4, 3, 4);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value -Inf"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYRectangle(3, 4, float.NegativeInfinity, 4);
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
        if (FloatUtils.Compare(rectangle.minX, otherRectangle.minX) != 0 || FloatUtils.Compare(rectangle.maxX, otherRectangle.maxX) != 0 || FloatUtils.Compare(rectangle.minY, otherRectangle.minY) != 0 || FloatUtils.Compare(rectangle.maxY, otherRectangle.maxY) != 0)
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
        var random = NonAssertingRandom(Random());
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            float centerX = ShapeTestUtil.NextFloat(random);
            float centerY = ShapeTestUtil.NextFloat(random);
            float radius;
            if (random.NextBoolean())
            {
                radius = random.NextFloat() * TestUtil.NextInt(random, 1, 100000);
            }
            else
            {
                radius = Math.Abs(ShapeTestUtil.NextFloat(random));
            }

            XYRectangle bbox = XYRectangle.FromPointDistance(centerX, centerY, radius);
            Component2D component2D = bbox.ToComponent2D();
            int numPointsToTry = 1000;
            for (int i = 0; i < numPointsToTry; i++)
            {
                double x;
                if (random.NextBoolean())
                {
                    x = Math.Min(float.MaxValue, centerX + radius + random.NextDouble());
                }
                else
                {
                    x = Math.Max(-float.MaxValue, centerX + radius - random.NextDouble());
                }

                double y;
                if (random.NextBoolean())
                {
                    y = Math.Min(float.MaxValue, centerY + radius + random.NextDouble());
                }
                else
                {
                    y = Math.Max(-float.MaxValue, centerY + radius - random.NextDouble());
                }

                // cartesian says it's within the circle:
                bool cartesianSays = component2D.Contains(x, y);
                // BBox says its within the box:
                bool bboxSays = x >= bbox.minX && x <= bbox.maxX && y >= bbox.minY && y <= bbox.maxY;
                if (cartesianSays)
                {
                    if (bboxSays == false)
                    {
                        DummySystem.@out.Println("  centerX=" + centerX + " centerY=" + centerY + " radius=" + radius);
                        DummySystem.@out.Println("  bbox: x=" + bbox.minX + " to " + bbox.maxX + " y=" + bbox.minY + " to " + bbox.maxY);
                        DummySystem.@out.Println("  point: x=" + x + " y=" + y);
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