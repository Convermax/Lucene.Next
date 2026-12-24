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
public class TestXYCircle : LuceneTestCase
{
    /// <summary>
    /// point values cannot be NaN
    /// </summary>
    public virtual void TestNaN()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYCircle(float.NaN, 45.23F, 35.5F);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value NaN"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYCircle(43.5F, float.NaN, 35.5F);
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("invalid value NaN"));
    }

    /// <summary>
    /// point values mist be finite
    /// </summary>
    public virtual void TestPositiveInf()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYCircle(float.PositiveInfinity, 45.23F, 35.5F);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value Inf"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYCircle(43.5F, float.PositiveInfinity, 35.5F);
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("invalid value Inf"));
    }

    /// <summary>
    /// point values mist be finite
    /// </summary>
    public virtual void TestNegativeInf()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYCircle(float.NegativeInfinity, 45.23F, 35.5F);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value -Inf"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYCircle(43.5F, float.NegativeInfinity, 35.5F);
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("invalid value -Inf"));
    }

    /// <summary>
    /// radius must be positive
    /// </summary>
    public virtual void TestNegativeRadius()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYCircle(43.5F, 45.23F, -1000F);
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("radius must be bigger than 0, got -1000.0"));
    }

    /// <summary>
    /// radius must be lower than 3185504.3857
    /// </summary>
    public virtual void TestInfiniteRadius()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYCircle(43.5F, 45.23F, float.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("radius must be finite, got Infinity"));
    }

    /// <summary>
    /// equals and hashcode
    /// </summary>
    public virtual void TestEqualsAndHashCode()
    {
        XYCircle circle = ShapeTestUtil.NextCircle();
        XYCircle copy = new XYCircle(circle.GetX(), circle.GetY(), circle.GetRadius());
        AssertEquals(circle, copy);
        AssertEquals(circle.GetHashCode(), copy.GetHashCode());
        XYCircle otherCircle = ShapeTestUtil.NextCircle();
        if (FloatUtils.Compare(circle.GetX(), otherCircle.GetX()) != 0 || FloatUtils.Compare(circle.GetY(), otherCircle.GetY()) != 0 || FloatUtils.Compare(circle.GetRadius(), otherCircle.GetRadius()) != 0)
        {
            AssertNotEquals(circle, otherCircle);
            AssertNotEquals(circle.GetHashCode(), otherCircle.GetHashCode());
        }
        else
        {
            AssertEquals(circle, otherCircle);
            AssertEquals(circle.GetHashCode(), otherCircle.GetHashCode());
        }
    }
}