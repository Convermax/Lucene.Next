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
public class TestXYPolygon : LuceneTestCase
{
    /// <summary>
    /// null x not allowed
    /// </summary>
    public virtual void TestPolygonNullPolyLats()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYPolygon(null, new float[] { -66, -65, -65, -66, -66 });
        }));
        AssertTrue(expected.GetMessage().Contains("x must not be null"));
    }

    /// <summary>
    /// null y not allowed
    /// </summary>
    public virtual void TestPolygonNullPolyLons()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYPolygon(new float[] { 18, 18, 19, 19, 18 }, null);
        }));
        AssertTrue(expected.GetMessage().Contains("y must not be null"));
    }

    /// <summary>
    /// polygon needs at least 3 vertices
    /// </summary>
    public virtual void TestPolygonLine()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYPolygon(new float[] { 18, 18, 18 }, new float[] { -66, -65, -66 });
        }));
        AssertTrue(expected.GetMessage().Contains("at least 4 polygon points required"));
    }

    /// <summary>
    /// polygon needs same number of latitudes as longitudes
    /// </summary>
    public virtual void TestPolygonBogus()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYPolygon(new float[] { 18, 18, 19, 19 }, new float[] { -66, -65, -65, -66, -66 });
        }));
        AssertTrue(expected.GetMessage().Contains("must be equal length"));
    }

    /// <summary>
    /// polygon must be closed
    /// </summary>
    public virtual void TestPolygonNotClosed()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYPolygon(new float[] { 18, 18, 19, 19, 19 }, new float[] { -66, -65, -65, -66, -67 });
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("it must close itself"));
    }

    /// <summary>
    /// polygon values cannot be NaN
    /// </summary>
    public virtual void TestPolygonNaN()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYPolygon(new float[] { 18, 18, 19, float.NaN, 18 }, new float[] { -66, -65, -65, -66, -66 });
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("invalid value NaN"));
    }

    /// <summary>
    /// polygon values cannot be finite
    /// </summary>
    public virtual void TestPolygonPositiveInfinite()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYPolygon(new float[] { 18, 18, 19, 19, 18 }, new float[] { -66, float.PositiveInfinity, -65, -66, -66 });
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("invalid value Inf"));
    }

    /// <summary>
    /// polygon values cannot be finite
    /// </summary>
    public virtual void TestPolygonNegativeInfinite()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new XYPolygon(new float[] { 18, 18, 19, 19, 18 }, new float[] { -66, -65, -65, float.NegativeInfinity, -66 });
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("invalid value -Inf"));
    }

    /// <summary>
    /// equals and hashcode
    /// </summary>
    public virtual void TestEqualsAndHashCode()
    {
        XYPolygon polygon = ShapeTestUtil.NextPolygon();
        XYPolygon copy = new XYPolygon(polygon.GetPolyX(), polygon.GetPolyY(), polygon.GetHoles());
        AssertEquals(polygon, copy);
        AssertEquals(polygon.GetHashCode(), copy.GetHashCode());
        XYPolygon otherPolygon = ShapeTestUtil.NextPolygon();
        if (DummyArrays.Equals(polygon.GetPolyX(), otherPolygon.GetPolyX()) == false || DummyArrays.Equals(polygon.GetPolyY(), otherPolygon.GetPolyY()) == false || DummyArrays.Equals<XYPolygon>(polygon.GetHoles(), otherPolygon.GetHoles(), (XYPolygon l, XYPolygon r) => r.Equals(r)) == false)
        {
            AssertNotEquals(polygon, otherPolygon);
            AssertNotEquals(polygon.GetHashCode(), otherPolygon.GetHashCode());
        }
        else
        {
            AssertEquals(polygon, otherPolygon);
            AssertEquals(polygon.GetHashCode(), otherPolygon.GetHashCode());
        }
    }
}