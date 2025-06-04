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
public class TestXYLine : LuceneTestCase
{
    /// <summary>
    /// null x not allowed
    /// </summary>
    public virtual void TestLineNullXs()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYLine(null, new float[] { -66, -65, -65, -66, -66 });
        }));
        AssertTrue(expected.GetMessage().Contains("x must not be null"));
    }

    /// <summary>
    /// null y not allowed
    /// </summary>
    public virtual void TestPolygonNullYs()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYLine(new float[] { 18, 18, 19, 19, 18 }, null);
        }));
        AssertTrue(expected.GetMessage().Contains("y must not be null"));
    }

    /// <summary>
    /// needs at least 3 vertices
    /// </summary>
    public virtual void TestLineEnoughPoints()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYLine(new float[] { 18 }, new float[] { -66 });
        }));
        AssertTrue(expected.GetMessage().Contains("at least 2 line points required"));
    }

    /// <summary>
    /// lines needs same number of x as y
    /// </summary>
    public virtual void TestLinesBogus()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYLine(new float[] { 18, 18, 19, 19 }, new float[] { -66, -65, -65, -66, -66 });
        }));
        AssertTrue(expected.GetMessage().Contains("must be equal length"));
    }

    /// <summary>
    /// line values cannot be NaN
    /// </summary>
    public virtual void TestLineNaN()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYLine(new float[] { 18, 18, 19, float.NaN, 18 }, new float[] { -66, -65, -65, -66, -66 });
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("invalid value NaN"));
    }

    /// <summary>
    /// line values cannot be finite
    /// </summary>
    public virtual void TestLinePositiveInfinite()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYLine(new float[] { 18, 18, 19, 19, 18 }, new float[] { -66, float.PositiveInfinity, -65, -66, -66 });
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("invalid value Inf"));
    }

    /// <summary>
    /// line values cannot be finite
    /// </summary>
    public virtual void TestLineNegativeInfinite()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYLine(new float[] { 18, 18, 19, 19, 18 }, new float[] { -66, -65, -65, float.NegativeInfinity, -66 });
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("invalid value -Inf"));
    }

    /// <summary>
    /// equals and hashcode
    /// </summary>
    public virtual void TestEqualsAndHashCode()
    {
        XYLine line = ShapeTestUtil.NextLine();
        XYLine copy = new XYLine(line.GetX(), line.GetY());
        AssertEquals(line, copy);
        AssertEquals(line.GetHashCode(), copy.GetHashCode());
        XYLine otherLine = ShapeTestUtil.NextLine();
        if (DummyArrays.Equals(line.GetX(), otherLine.GetX()) == false || DummyArrays.Equals(line.GetY(), otherLine.GetY()) == false)
        {
            AssertNotEquals(line, otherLine);
            AssertNotEquals(line.GetHashCode(), otherLine.GetHashCode());
        }
        else
        {
            AssertEquals(line, otherLine);
            AssertEquals(line.GetHashCode(), otherLine.GetHashCode());
        }
    }
}