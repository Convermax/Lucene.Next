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
public abstract class BaseLatLonPointTestCase : BaseLatLonSpatialTestCase
{
    protected override Query NewRectQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, double minLon, double maxLon, double minLat, double maxLat)
    {
        return LatLonPoint.NewGeometryQuery(field, queryRelation, new Rectangle(minLat, maxLat, minLon, maxLon));
    }

    protected override Query NewLineQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] lines)
    {
        return LatLonPoint.NewGeometryQuery(field, queryRelation, DummyArrays.Stream(lines).ToArray<Line[]>());
    }

    protected override Query NewPolygonQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] polygons)
    {
        return LatLonPoint.NewGeometryQuery(field, queryRelation, DummyArrays.Stream(polygons).ToArray<Polygon[]>());
    }

    protected override Query NewDistanceQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, object circle)
    {
        return LatLonPoint.NewGeometryQuery(field, queryRelation, (Circle)(circle));
    }

    protected override Query NewPointsQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] points)
    {
        Point[] pointsArray = new Point[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            double[] point = (double[])(points[i]);
            pointsArray[i] = new Point(point[0], point[1]);
        }

        return LatLonPoint.NewGeometryQuery(field, queryRelation, pointsArray);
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
        Query q1 = LatLonPoint.NewBoxQuery(FIELD_NAME, box.minLat, box.maxLat, box.minLon, box.maxLon);
        Query q2 = new LatLonPointQuery(FIELD_NAME, QueryRelation.INTERSECTS, box);
        AssertEquals(searcher.Count(q1), searcher.Count(q2));
        IOUtils.Dispose(w, reader, dir);
    }

    public virtual void TestQueryEqualsAndHashcode()
    {
        Polygon polygon = GeoTestUtil.NextPolygon();
        Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), new Org.Apache.Lucene.Document.ShapeField.QueryRelation[] { QueryRelation.INTERSECTS, QueryRelation.DISJOINT });
        string fieldName = "foo";
        Query q1 = NewPolygonQuery(fieldName, queryRelation, polygon);
        Query q2 = NewPolygonQuery(fieldName, queryRelation, polygon);
        QueryUtils.CheckEqual(q1, q2);
        // different field name
        Query q3 = NewPolygonQuery("bar", queryRelation, polygon);
        QueryUtils.CheckUnequal(q1, q3);
        // different query relation
        Org.Apache.Lucene.Document.ShapeField.QueryRelation newQueryRelation = RandomPicks.RandomFrom(Random(), new Org.Apache.Lucene.Document.ShapeField.QueryRelation[] { QueryRelation.INTERSECTS, QueryRelation.DISJOINT });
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