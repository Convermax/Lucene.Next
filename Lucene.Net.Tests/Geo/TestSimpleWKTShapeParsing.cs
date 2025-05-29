using static Org.Apache.Lucene.Geo.SimpleWKTShapeParser;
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
public class TestSimpleWKTShapeParsing : LuceneTestCase
{
    /// <summary>
    /// test simple Point
    /// </summary>
    public virtual void TestPoint()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.POINT + "(101.0 10.0)");
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertTrue(shape is double[]);
        double[] point = (double[])(shape);
        // lon
        AssertEquals(101D, point[0], 0D);
        // lat
        AssertEquals(10D, point[1], 1D);
    }

    /// <summary>
    /// test POINT EMPTY returns null
    /// </summary>
    public virtual void TestEmptyPoint()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.POINT + SimpleWKTShapeParser.SPACE + SimpleWKTShapeParser.EMPTY);
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertNull(shape);
    }

    /// <summary>
    /// test simple MULTIPOINT
    /// </summary>
    public virtual void TestMultiPoint()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.MULTIPOINT + "(101.0 10.0, 180.0 90.0, -180.0 -90.0)");
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertTrue(shape is double[][]);
        double[][] pts = (double[][])(shape);
        AssertEquals(3, pts.Length, 0);
        AssertEquals(101D, pts[0][0], 0);
        AssertEquals(10D, pts[0][1], 0);
        AssertEquals(180D, pts[1][0], 0);
        AssertEquals(90D, pts[1][1], 0);
        AssertEquals(-180D, pts[2][0], 0);
        AssertEquals(-90D, pts[2][1], 0);
    }

    /// <summary>
    /// test MULTIPOINT EMPTY returns null
    /// </summary>
    public virtual void TestEmptyMultiPoint()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.MULTIPOINT + SimpleWKTShapeParser.SPACE + SimpleWKTShapeParser.EMPTY);
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertNull(shape);
    }

    /// <summary>
    /// test simple LINESTRING
    /// </summary>
    public virtual void TestLine()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.LINESTRING + "(101.0 10.0, 180.0 90.0, -180.0 -90.0)");
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertTrue(shape is Line);
        Line line = (Line)(shape);
        AssertEquals(3, line.NumPoints(), 0);
        AssertEquals(101D, line.GetLon(0), 0);
        AssertEquals(10D, line.GetLat(0), 0);
        AssertEquals(180D, line.GetLon(1), 0);
        AssertEquals(90D, line.GetLat(1), 0);
        AssertEquals(-180D, line.GetLon(2), 0);
        AssertEquals(-90D, line.GetLat(2), 0);
    }

    /// <summary>
    /// test empty LINESTRING
    /// </summary>
    public virtual void TestEmptyLine()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.LINESTRING + SimpleWKTShapeParser.SPACE + SimpleWKTShapeParser.EMPTY);
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertNull(shape);
    }

    /// <summary>
    /// test simple MULTILINESTRING
    /// </summary>
    public virtual void TestMultiLine()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.MULTILINESTRING + "((100.0 0.0, 101.0 0.0, 101.0 1.0, 100.0 1.0, 100.0 0.0),");
        b.Append("(10.0 2.0, 11.0 2.0, 11.0 3.0, 10.0 3.0, 10.0 2.0))");
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertTrue(shape is Line[]);
        Line[] lines = (Line[])(shape);
        AssertEquals(2, lines.Length, 0);
    }

    /// <summary>
    /// test empty MULTILINESTRING
    /// </summary>
    public virtual void TestEmptyMultiLine()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.MULTILINESTRING + SimpleWKTShapeParser.SPACE + SimpleWKTShapeParser.EMPTY);
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertNull(shape);
    }

    /// <summary>
    /// test simple polygon: POLYGON((100.0 0.0, 101.0 0.0, 101.0 1.0, 100.0 1.0, 100.0 0.0))
    /// </summary>
    public virtual void TestPolygon()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.POLYGON + "((100.0 0.0, 101.0 0.0, 101.0 1.0, 100.0 1.0, 100.0 0.0))\n");
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertTrue(shape is Polygon);
        Polygon polygon = (Polygon)(shape);
        AssertEquals(new Polygon(new double[] { 0.0, 0.0, 1.0, 1.0, 0.0 }, new double[] { 100.0, 101.0, 101.0, 100.0, 100.0 }), polygon);
    }

    /// <summary>
    /// test polygon with hole
    /// </summary>
    public virtual void TestPolygonWithHole()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.POLYGON + "((100.0 0.0, 101.0 0.0, 101.0 1.0, 100.0 1.0, 100.0 0.0), ");
        b.Append("(100.5 0.5, 100.5 0.75, 100.75 0.75, 100.75 0.5, 100.5 0.5))");
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertTrue(shape is Polygon);
        Polygon hole = new Polygon(new double[] { 0.5, 0.75, 0.75, 0.5, 0.5 }, new double[] { 100.5, 100.5, 100.75, 100.75, 100.5 });
        Polygon expected = new Polygon(new double[] { 0.0, 0.0, 1.0, 1.0, 0.0 }, new double[] { 100.0, 101.0, 101.0, 100.0, 100.0 }, hole);
        Polygon polygon = (Polygon)(shape);
        AssertEquals(expected, polygon);
    }

    /// <summary>
    /// test MultiPolygon returns Polygon array
    /// </summary>
    public virtual void TestMultiPolygon()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.MULTIPOLYGON + "(((100.0 0.0, 101.0 0.0, 101.0 1.0, 100.0 1.0, 100.0 0.0)),");
        b.Append("((10.0 2.0, 11.0 2.0, 11.0 3.0, 10.0 3.0, 10.0 2.0)))");
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertTrue(shape is Polygon[]);
        Polygon[] polygons = (Polygon[])(shape);
        AssertEquals(2, polygons.Length);
        AssertEquals(new Polygon(new double[] { 0.0, 0.0, 1.0, 1.0, 0.0 }, new double[] { 100.0, 101.0, 101.0, 100.0, 100.0 }), polygons[0]);
        AssertEquals(new Polygon(new double[] { 2.0, 2.0, 3.0, 3.0, 2.0 }, new double[] { 10.0, 11.0, 11.0, 10.0, 10.0 }), polygons[1]);
    }

    /// <summary>
    /// polygon must be closed
    /// </summary>
    public virtual void TestPolygonNotClosed()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.POLYGON + "((100.0 0.0, 101.0 0.0, 101.0 1.0, 100.0 1.0))\n");
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            SimpleWKTShapeParser.Parse(b.ToString());
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("first and last points of the polygon must be the same (it must close itself)"));
    }

    /// <summary>
    /// test simple ENVELOPE (minLon, maxLon, maxLat, minLat)
    /// </summary>
    public virtual void TestEnvelope()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.ENVELOPE + "(-180.0, 180.0, 90.0, -90.0)");
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertTrue(shape is Rectangle);
        Rectangle bbox = (Rectangle)(shape);
        AssertEquals(-180D, bbox.minLon, 0);
        AssertEquals(180D, bbox.maxLon, 0);
        AssertEquals(-90D, bbox.minLat, 0);
        AssertEquals(90D, bbox.maxLat, 0);
    }

    /// <summary>
    /// test simple geometry collection
    /// </summary>
    public virtual void TestGeometryCollection()
    {
        StringBuilder b = new StringBuilder();
        b.Append(ShapeType.GEOMETRYCOLLECTION + "(");
        b.Append(ShapeType.MULTIPOLYGON + "(((100.0 0.0, 101.0 0.0, 101.0 1.0, 100.0 1.0, 100.0 0.0)),");
        b.Append("((10.0 2.0, 11.0 2.0, 11.0 3.0, 10.0 3.0, 10.0 2.0))),");
        b.Append(ShapeType.POINT + "(101.0 10.0),");
        b.Append(ShapeType.LINESTRING + "(101.0 10.0, 180.0 90.0, -180.0 -90.0),");
        b.Append(ShapeType.ENVELOPE + "(-180.0, 180.0, 90.0, -90.0)");
        b.Append(")");
        object shape = SimpleWKTShapeParser.Parse(b.ToString());
        AssertTrue(shape is object[]);
        object[] shapes = (object[])(shape);
        AssertEquals(4, shapes.Length);
        AssertTrue(shapes[0] is Polygon[]);
        AssertTrue(shapes[1] is double[]);
        AssertTrue(shapes[2] is Line);
        AssertTrue(shapes[3] is Rectangle);
    }
}