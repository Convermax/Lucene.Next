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
public class TestXYPoint : LuceneTestCase
{
    /// <summary>
    /// point values cannot be NaN
    /// </summary>
    public virtual void TestNaN()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYPoint(Float.NaN, 45.23F);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value NaN"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYPoint(43.5F, Float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value NaN"));
    }

    /// <summary>
    /// point values mist be finite
    /// </summary>
    public virtual void TestPositiveInf()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYPoint(Float.POSITIVE_INFINITY, 45.23F);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value Inf"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYPoint(43.5F, Float.POSITIVE_INFINITY);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value Inf"));
    }

    /// <summary>
    /// point values mist be finite
    /// </summary>
    public virtual void TestNegativeInf()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYPoint(Float.NEGATIVE_INFINITY, 45.23F);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value -Inf"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new XYPoint(43.5F, Float.NEGATIVE_INFINITY);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value -Inf"));
    }

    /// <summary>
    /// equals and hashcode
    /// </summary>
    public virtual void TestEqualsAndHashCode()
    {
        XYPoint point = new XYPoint(ShapeTestUtil.NextFloat(Random()), ShapeTestUtil.NextFloat(Random()));
        XYPoint copy = new XYPoint(point.GetX(), point.GetY());
        AssertEquals(point, copy);
        AssertEquals(point.GetHashCode(), copy.GetHashCode());
        XYPoint otherPoint = new XYPoint(ShapeTestUtil.NextFloat(Random()), ShapeTestUtil.NextFloat(Random()));
        if (Float.Compare(point.GetX(), otherPoint.GetX()) != 0 || Float.Compare(point.GetY(), otherPoint.GetY()) != 0)
        {
            AssertNotEquals(point, otherPoint); // it is possible to have hashcode collisions
        }
        else
        {
            AssertEquals(point, otherPoint);
            AssertEquals(point.GetHashCode(), otherPoint.GetHashCode());
        }
    }
}