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
public class TestPolygon : LuceneTestCase
{
    /// <summary>
    /// null polyLats not allowed
    /// </summary>
    public virtual void TestPolygonNullPolyLats()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new Polygon(null, new double[] { -66, -65, -65, -66, -66 });
        }));
        AssertTrue(expected.GetMessage().Contains("polyLats must not be null"));
    }

    /// <summary>
    /// null polyLons not allowed
    /// </summary>
    public virtual void TestPolygonNullPolyLons()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new Polygon(new double[] { 18, 18, 19, 19, 18 }, null);
        }));
        AssertTrue(expected.GetMessage().Contains("polyLons must not be null"));
    }

    /// <summary>
    /// polygon needs at least 3 vertices
    /// </summary>
    public virtual void TestPolygonLine()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new Polygon(new double[] { 18, 18, 18 }, new double[] { -66, -65, -66 });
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
            new Polygon(new double[] { 18, 18, 19, 19 }, new double[] { -66, -65, -65, -66, -66 });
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
            new Polygon(new double[] { 18, 18, 19, 19, 19 }, new double[] { -66, -65, -65, -66, -67 });
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("it must close itself"));
    }

    public virtual void TestGeoJSONPolygon()
    {
        StringBuilder b = new StringBuilder();
        b.Append("{\n");
        b.Append("  \"type\": \"Polygon\",\n");
        b.Append("  \"coordinates\": [\n");
        b.Append("    [ [100.0, 0.0], [101.0, 0.0], [101.0, 1.0],\n");
        b.Append("      [100.0, 1.0], [100.0, 0.0] ]\n");
        b.Append("  ]\n");
        b.Append("}\n");
        Polygon[] polygons = Polygon.FromGeoJSON(b.ToString());
        AssertEquals(1, polygons.Length);
        AssertEquals(new Polygon(new double[] { 0.0, 0.0, 1.0, 1.0, 0.0 }, new double[] { 100.0, 101.0, 101.0, 100.0, 100.0 }), polygons[0]);
    }

    public virtual void TestGeoJSONPolygonWithHole()
    {
        StringBuilder b = new StringBuilder();
        b.Append("{\n");
        b.Append("  \"type\": \"Polygon\",\n");
        b.Append("  \"coordinates\": [\n");
        b.Append("    [ [100.0, 0.0], [101.0, 0.0], [101.0, 1.0],\n");
        b.Append("      [100.0, 1.0], [100.0, 0.0] ],\n");
        b.Append("    [ [100.5, 0.5], [100.5, 0.75], [100.75, 0.75], [100.75, 0.5], [100.5, 0.5]]\n");
        b.Append("  ]\n");
        b.Append("}\n");
        Polygon hole = new Polygon(new double[] { 0.5, 0.75, 0.75, 0.5, 0.5 }, new double[] { 100.5, 100.5, 100.75, 100.75, 100.5 });
        Polygon expected = new Polygon(new double[] { 0.0, 0.0, 1.0, 1.0, 0.0 }, new double[] { 100.0, 101.0, 101.0, 100.0, 100.0 }, hole);
        Polygon[] polygons = Polygon.FromGeoJSON(b.ToString());
        AssertEquals(1, polygons.Length);
        AssertEquals(expected, polygons[0]);
    }

    // a MultiPolygon returns multiple Polygons
    public virtual void TestGeoJSONMultiPolygon()
    {
        StringBuilder b = new StringBuilder();
        b.Append("{\n");
        b.Append("  \"type\": \"MultiPolygon\",\n");
        b.Append("  \"coordinates\": [\n");
        b.Append("    [\n");
        b.Append("      [ [100.0, 0.0], [101.0, 0.0], [101.0, 1.0],\n");
        b.Append("        [100.0, 1.0], [100.0, 0.0] ]\n");
        b.Append("    ],\n");
        b.Append("    [\n");
        b.Append("      [ [10.0, 2.0], [11.0, 2.0], [11.0, 3.0],\n");
        b.Append("        [10.0, 3.0], [10.0, 2.0] ]\n");
        b.Append("    ]\n");
        b.Append("  ],\n");
        b.Append("}\n");
        Polygon[] polygons = Polygon.FromGeoJSON(b.ToString());
        AssertEquals(2, polygons.Length);
        AssertEquals(new Polygon(new double[] { 0.0, 0.0, 1.0, 1.0, 0.0 }, new double[] { 100.0, 101.0, 101.0, 100.0, 100.0 }), polygons[0]);
        AssertEquals(new Polygon(new double[] { 2.0, 2.0, 3.0, 3.0, 2.0 }, new double[] { 10.0, 11.0, 11.0, 10.0, 10.0 }), polygons[1]);
    }

    // make sure type can appear last (JSON allows arbitrary key/value order for objects)
    public virtual void TestGeoJSONTypeComesLast()
    {
        StringBuilder b = new StringBuilder();
        b.Append("{\n");
        b.Append("  \"coordinates\": [\n");
        b.Append("    [ [100.0, 0.0], [101.0, 0.0], [101.0, 1.0],\n");
        b.Append("      [100.0, 1.0], [100.0, 0.0] ]\n");
        b.Append("  ],\n");
        b.Append("  \"type\": \"Polygon\",\n");
        b.Append("}\n");
        Polygon[] polygons = Polygon.FromGeoJSON(b.ToString());
        AssertEquals(1, polygons.Length);
        AssertEquals(new Polygon(new double[] { 0.0, 0.0, 1.0, 1.0, 0.0 }, new double[] { 100.0, 101.0, 101.0, 100.0, 100.0 }), polygons[0]);
    }

    // make sure Polygon inside a type: Feature also works
    public virtual void TestGeoJSONPolygonFeature()
    {
        StringBuilder b = new StringBuilder();
        b.Append("{ \"type\": \"Feature\",\n");
        b.Append("  \"geometry\": {\n");
        b.Append("    \"type\": \"Polygon\",\n");
        b.Append("    \"coordinates\": [\n");
        b.Append("      [ [100.0, 0.0], [101.0, 0.0], [101.0, 1.0],\n");
        b.Append("        [100.0, 1.0], [100.0, 0.0] ]\n");
        b.Append("      ]\n");
        b.Append("  },\n");
        b.Append("  \"properties\": {\n");
        b.Append("    \"prop0\": \"value0\",\n");
        b.Append("    \"prop1\": {\"this\": \"that\"}\n");
        b.Append("  }\n");
        b.Append("}\n");
        Polygon[] polygons = Polygon.FromGeoJSON(b.ToString());
        AssertEquals(1, polygons.Length);
        AssertEquals(new Polygon(new double[] { 0.0, 0.0, 1.0, 1.0, 0.0 }, new double[] { 100.0, 101.0, 101.0, 100.0, 100.0 }), polygons[0]);
    }

    // make sure MultiPolygon inside a type: Feature also works
    public virtual void TestGeoJSONMultiPolygonFeature()
    {
        StringBuilder b = new StringBuilder();
        b.Append("{ \"type\": \"Feature\",\n");
        b.Append("  \"geometry\": {\n");
        b.Append("      \"type\": \"MultiPolygon\",\n");
        b.Append("      \"coordinates\": [\n");
        b.Append("        [\n");
        b.Append("          [ [100.0, 0.0], [101.0, 0.0], [101.0, 1.0],\n");
        b.Append("            [100.0, 1.0], [100.0, 0.0] ]\n");
        b.Append("        ],\n");
        b.Append("        [\n");
        b.Append("          [ [10.0, 2.0], [11.0, 2.0], [11.0, 3.0],\n");
        b.Append("            [10.0, 3.0], [10.0, 2.0] ]\n");
        b.Append("        ]\n");
        b.Append("      ]\n");
        b.Append("  },\n");
        b.Append("  \"properties\": {\n");
        b.Append("    \"prop0\": \"value0\",\n");
        b.Append("    \"prop1\": {\"this\": \"that\"}\n");
        b.Append("  }\n");
        b.Append("}\n");
        Polygon[] polygons = Polygon.FromGeoJSON(b.ToString());
        AssertEquals(2, polygons.Length);
        AssertEquals(new Polygon(new double[] { 0.0, 0.0, 1.0, 1.0, 0.0 }, new double[] { 100.0, 101.0, 101.0, 100.0, 100.0 }), polygons[0]);
        AssertEquals(new Polygon(new double[] { 2.0, 2.0, 3.0, 3.0, 2.0 }, new double[] { 10.0, 11.0, 11.0, 10.0, 10.0 }), polygons[1]);
    }

    // FeatureCollection with one geometry is allowed:
    public virtual void TestGeoJSONFeatureCollectionWithSinglePolygon()
    {
        StringBuilder b = new StringBuilder();
        b.Append("{ \"type\": \"FeatureCollection\",\n");
        b.Append("  \"features\": [\n");
        b.Append("    { \"type\": \"Feature\",\n");
        b.Append("      \"geometry\": {\n");
        b.Append("        \"type\": \"Polygon\",\n");
        b.Append("        \"coordinates\": [\n");
        b.Append("          [ [100.0, 0.0], [101.0, 0.0], [101.0, 1.0],\n");
        b.Append("            [100.0, 1.0], [100.0, 0.0] ]\n");
        b.Append("          ]\n");
        b.Append("      },\n");
        b.Append("      \"properties\": {\n");
        b.Append("        \"prop0\": \"value0\",\n");
        b.Append("        \"prop1\": {\"this\": \"that\"}\n");
        b.Append("      }\n");
        b.Append("    }\n");
        b.Append("  ]\n");
        b.Append("}    \n");
        Polygon expected = new Polygon(new double[] { 0.0, 0.0, 1.0, 1.0, 0.0 }, new double[] { 100.0, 101.0, 101.0, 100.0, 100.0 });
        Polygon[] actual = Polygon.FromGeoJSON(b.ToString());
        AssertEquals(1, actual.Length);
        AssertEquals(expected, actual[0]);
    }

    // stuff after the object is not allowed
    public virtual void TestIllegalGeoJSONExtraCrapAtEnd()
    {
        StringBuilder b = new StringBuilder();
        b.Append("{\n");
        b.Append("  \"type\": \"Polygon\",\n");
        b.Append("  \"coordinates\": [\n");
        b.Append("    [ [100.0, 0.0], [101.0, 0.0], [101.0, 1.0],\n");
        b.Append("      [100.0, 1.0], [100.0, 0.0] ]\n");
        b.Append("  ]\n");
        b.Append("}\n");
        b.Append("foo\n");
        Exception e = ExpectThrows<ParseException>(typeof(ParseException), (() => Polygon.FromGeoJSON(b.ToString())));
        AssertTrue(e.GetMessage().Contains("unexpected character 'f' after end of GeoJSON object"));
    }

    public virtual void TestIllegalGeoJSONLinkedCRS()
    {
        StringBuilder b = new StringBuilder();
        b.Append("{\n");
        b.Append("  \"type\": \"Polygon\",\n");
        b.Append("  \"coordinates\": [\n");
        b.Append("    [ [100.0, 0.0], [101.0, 0.0], [101.0, 1.0],\n");
        b.Append("      [100.0, 1.0], [100.0, 0.0] ]\n");
        b.Append("  ],\n");
        b.Append("  \"crs\": {\n");
        b.Append("    \"type\": \"link\",\n");
        b.Append("    \"properties\": {\n");
        b.Append("      \"href\": \"http://example.com/crs/42\",\n");
        b.Append("      \"type\": \"proj4\"\n");
        b.Append("    }\n");
        b.Append("  }    \n");
        b.Append("}\n");
        Exception e = ExpectThrows<ParseException>(typeof(ParseException), (() => Polygon.FromGeoJSON(b.ToString())));
        AssertTrue(e.GetMessage().Contains("cannot handle linked crs"));
    }

    // FeatureCollection with more than one geometry is not supported:
    public virtual void TestIllegalGeoJSONMultipleFeatures()
    {
        StringBuilder b = new StringBuilder();
        b.Append("{ \"type\": \"FeatureCollection\",\n");
        b.Append("  \"features\": [\n");
        b.Append("    { \"type\": \"Feature\",\n");
        b.Append("      \"geometry\": {\"type\": \"Point\", \"coordinates\": [102.0, 0.5]},\n");
        b.Append("      \"properties\": {\"prop0\": \"value0\"}\n");
        b.Append("    },\n");
        b.Append("    { \"type\": \"Feature\",\n");
        b.Append("      \"geometry\": {\n");
        b.Append("      \"type\": \"LineString\",\n");
        b.Append("      \"coordinates\": [\n");
        b.Append("        [102.0, 0.0], [103.0, 1.0], [104.0, 0.0], [105.0, 1.0]\n");
        b.Append("        ]\n");
        b.Append("      },\n");
        b.Append("      \"properties\": {\n");
        b.Append("        \"prop0\": \"value0\",\n");
        b.Append("        \"prop1\": 0.0\n");
        b.Append("      }\n");
        b.Append("    },\n");
        b.Append("    { \"type\": \"Feature\",\n");
        b.Append("      \"geometry\": {\n");
        b.Append("        \"type\": \"Polygon\",\n");
        b.Append("        \"coordinates\": [\n");
        b.Append("          [ [100.0, 0.0], [101.0, 0.0], [101.0, 1.0],\n");
        b.Append("            [100.0, 1.0], [100.0, 0.0] ]\n");
        b.Append("          ]\n");
        b.Append("      },\n");
        b.Append("      \"properties\": {\n");
        b.Append("        \"prop0\": \"value0\",\n");
        b.Append("        \"prop1\": {\"this\": \"that\"}\n");
        b.Append("      }\n");
        b.Append("    }\n");
        b.Append("  ]\n");
        b.Append("}    \n");
        Exception e = ExpectThrows<ParseException>(typeof(ParseException), (() => Polygon.FromGeoJSON(b.ToString())));
        AssertTrue(e.GetMessage().Contains("can only handle type FeatureCollection (if it has a single polygon geometry), Feature, Polygon or MultiPolygon, but got Point"));
    }

    public virtual void TestPolygonPropertiesCanBeStringArrays()
    {
        StringBuilder b = new StringBuilder();
        b.Append("{\n");
        b.Append("  \"type\": \"Polygon\",\n");
        b.Append("  \"coordinates\": [\n");
        b.Append("    [ [100.0, 0.0], [101.0, 0.0], [101.0, 1.0],\n");
        b.Append("      [100.0, 1.0], [100.0, 0.0] ]\n");
        b.Append("  ],\n");
        b.Append("  \"properties\": {\n");
        b.Append("    \"array\": [ \"value\" ]\n");
        b.Append("  }\n");
        b.Append("}\n");
        Polygon[] polygons = Polygon.FromGeoJSON(b.ToString());
        AssertEquals(1, polygons.Length);
    }
}