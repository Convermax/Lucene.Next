using static Org.Apache.Lucene.Document.ShapeField;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Geo;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Document;
public abstract class BaseLatLonShapeTestCase : BaseLatLonSpatialTestCase
{
    protected override Query NewRectQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, double minLon, double maxLon, double minLat, double maxLat)
    {
        return LatLonShape.NewBoxQuery(field, queryRelation, minLat, maxLat, minLon, maxLon);
    }

    protected override Query NewLineQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] lines)
    {
        return LatLonShape.NewLineQuery(field, queryRelation, DummyArrays.Stream(lines).ToArray<Line[]>());
    }

    protected override Query NewPolygonQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] polygons)
    {
        return LatLonShape.NewPolygonQuery(field, queryRelation, DummyArrays.Stream(polygons).ToArray<Polygon[]>());
    }

    protected override Query NewPointsQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] points)
    {
        return LatLonShape.NewPointQuery(field, queryRelation, DummyArrays.Stream(points).ToArray<double[][]>());
    }

    protected override Query NewDistanceQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, object circle)
    {
        return LatLonShape.NewDistanceQuery(field, queryRelation, (Circle)(circle));
    }

    public virtual void TestBoundingBoxQueriesEquivalence()
    {
        int numShapes = AtLeast(20);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < numShapes; i++)
        {
            IndexRandomShapes(w.w, NextShape());
        }

        if (Random().NextBoolean())
        {
            w.ForceMerge(1);
        }

        ///// search //////
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Rectangle box = GeoTestUtil.NextBox();
        Query q1 = LatLonShape.NewBoxQuery(FIELD_NAME, QueryRelation.INTERSECTS, box.minLat, box.maxLat, box.minLon, box.maxLon);
        Query q2 = new LatLonShapeQuery(FIELD_NAME, QueryRelation.INTERSECTS, box);
        AssertEquals(searcher.Count(q1), searcher.Count(q2));
        q1 = LatLonShape.NewBoxQuery(FIELD_NAME, QueryRelation.WITHIN, box.minLat, box.maxLat, box.minLon, box.maxLon);
        q2 = new LatLonShapeQuery(FIELD_NAME, QueryRelation.WITHIN, box);
        AssertEquals(searcher.Count(q1), searcher.Count(q2));
        q1 = LatLonShape.NewBoxQuery(FIELD_NAME, QueryRelation.CONTAINS, box.minLat, box.maxLat, box.minLon, box.maxLon);
        if (box.CrossesDateline())
        {
            q2 = LatLonShape.NewGeometryQuery(FIELD_NAME, QueryRelation.CONTAINS, box);
        }
        else
        {
            q2 = new LatLonShapeQuery(FIELD_NAME, QueryRelation.CONTAINS, box);
        }

        AssertEquals(searcher.Count(q1), searcher.Count(q2));
        q1 = LatLonShape.NewBoxQuery(FIELD_NAME, QueryRelation.DISJOINT, box.minLat, box.maxLat, box.minLon, box.maxLon);
        q2 = new LatLonShapeQuery(FIELD_NAME, QueryRelation.DISJOINT, box);
        AssertEquals(searcher.Count(q1), searcher.Count(q2));
        IOUtils.Dispose(w, reader, dir);
    }

    public virtual void TestBoxQueryEqualsAndHashcode()
    {
        Rectangle rectangle = GeoTestUtil.NextBox();
        Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), QueryRelation.Values());
        string fieldName = "foo";
        Query q1 = NewRectQuery(fieldName, queryRelation, rectangle.minLon, rectangle.maxLon, rectangle.minLat, rectangle.maxLat);
        Query q2 = NewRectQuery(fieldName, queryRelation, rectangle.minLon, rectangle.maxLon, rectangle.minLat, rectangle.maxLat);
        QueryUtils.CheckEqual(q1, q2);
        // different field name
        Query q3 = NewRectQuery("bar", queryRelation, rectangle.minLon, rectangle.maxLon, rectangle.minLat, rectangle.maxLat);
        QueryUtils.CheckUnequal(q1, q3);
        // different query relation
        Org.Apache.Lucene.Document.ShapeField.QueryRelation newQueryRelation = RandomPicks.RandomFrom(Random(), QueryRelation.Values());
        Query q4 = NewRectQuery(fieldName, newQueryRelation, rectangle.minLon, rectangle.maxLon, rectangle.minLat, rectangle.maxLat);
        if (queryRelation == newQueryRelation)
        {
            QueryUtils.CheckEqual(q1, q4);
        }
        else
        {
            QueryUtils.CheckUnequal(q1, q4);
        }

        // different shape
        Rectangle newRectangle = GeoTestUtil.NextBox();
        Query q5 = NewRectQuery(fieldName, queryRelation, newRectangle.minLon, newRectangle.maxLon, newRectangle.minLat, newRectangle.maxLat);
        if (rectangle.Equals(newRectangle))
        {
            QueryUtils.CheckEqual(q1, q5);
        }
        else
        {
            QueryUtils.CheckUnequal(q1, q5);
        }
    }

    public virtual void TestLineQueryEqualsAndHashcode()
    {
        Line line = NextLine();
        Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), POINT_LINE_RELATIONS);
        string fieldName = "foo";
        Query q1 = NewLineQuery(fieldName, queryRelation, line);
        Query q2 = NewLineQuery(fieldName, queryRelation, line);
        QueryUtils.CheckEqual(q1, q2);
        // different field name
        Query q3 = NewLineQuery("bar", queryRelation, line);
        QueryUtils.CheckUnequal(q1, q3);
        // different query relation
        Org.Apache.Lucene.Document.ShapeField.QueryRelation newQueryRelation = RandomPicks.RandomFrom(Random(), POINT_LINE_RELATIONS);
        Query q4 = NewLineQuery(fieldName, newQueryRelation, line);
        if (queryRelation == newQueryRelation)
        {
            QueryUtils.CheckEqual(q1, q4);
        }
        else
        {
            QueryUtils.CheckUnequal(q1, q4);
        }

        // different shape
        Line newLine = NextLine();
        Query q5 = NewLineQuery(fieldName, queryRelation, newLine);
        if (line.Equals(newLine))
        {
            QueryUtils.CheckEqual(q1, q5);
        }
        else
        {
            QueryUtils.CheckUnequal(q1, q5);
        }
    }

    public virtual void TestPolygonQueryEqualsAndHashcode()
    {
        Polygon polygon = GeoTestUtil.NextPolygon();
        Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), QueryRelation.Values());
        string fieldName = "foo";
        Query q1 = NewPolygonQuery(fieldName, queryRelation, polygon);
        Query q2 = NewPolygonQuery(fieldName, queryRelation, polygon);
        QueryUtils.CheckEqual(q1, q2);
        // different field name
        Query q3 = NewPolygonQuery("bar", queryRelation, polygon);
        QueryUtils.CheckUnequal(q1, q3);
        // different query relation
        Org.Apache.Lucene.Document.ShapeField.QueryRelation newQueryRelation = RandomPicks.RandomFrom(Random(), QueryRelation.Values());
        Query q4 = NewPolygonQuery(fieldName, newQueryRelation, polygon);
        if (queryRelation == newQueryRelation)
        {
            QueryUtils.CheckEqual(q1, q4);
        }
        else
        {
            QueryUtils.CheckUnequal(q1, q4);
        }

        // different shape
        Polygon newPolygon = GeoTestUtil.NextPolygon();
        Query q5 = NewPolygonQuery(fieldName, queryRelation, newPolygon);
        if (polygon.Equals(newPolygon))
        {
            QueryUtils.CheckEqual(q1, q5);
        }
        else
        {
            QueryUtils.CheckUnequal(q1, q5);
        }
    }
}