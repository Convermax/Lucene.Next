using static Org.Apache.Lucene.Document.ShapeField;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Geo;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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
public class TestXYShape : LuceneTestCase
{
    protected static string FIELDNAME = "field";
    protected static void AddPolygonsToDoc(string field, Org.Apache.Lucene.Document.Document doc, XYPolygon polygon)
    {
        Org.Apache.Lucene.Document.Field[] fields = XYShape.CreateIndexableFields(field, polygon);
        foreach (Org.Apache.Lucene.Document.Field f in fields)
        {
            doc.Add(f);
        }
    }

    protected static void AddLineToDoc(string field, Org.Apache.Lucene.Document.Document doc, XYLine line)
    {
        Org.Apache.Lucene.Document.Field[] fields = XYShape.CreateIndexableFields(field, line);
        foreach (Org.Apache.Lucene.Document.Field f in fields)
        {
            doc.Add(f);
        }
    }

    protected virtual Query NewRectQuery(string field, float minX, float maxX, float minY, float maxY)
    {
        return XYShape.NewBoxQuery(field, QueryRelation.INTERSECTS, minX, maxX, minY, maxY);
    }

    /// <summary>
    /// test we can search for a point with a standard number of vertices
    /// </summary>
    public virtual void TestBasicIntersects()
    {
        int numVertices = TestUtil.NextInt(Random(), 50, 100);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a random polygon document
        XYPolygon p = ShapeTestUtil.CreateRegularPolygon(0, 90, AtLeast(1000000), numVertices);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, p);
        writer.AddDocument(document);
        // add a line document
        document = new Org.Apache.Lucene.Document.Document();
        // add a line string
        float[] x = new float[p.NumPoints() - 1];
        float[] y = new float[p.NumPoints() - 1];
        for (int i = 0; i < x.Length; ++i)
        {
            x[i] = p.GetPolyX(i);
            y[i] = p.GetPolyY(i);
        }

        XYLine l = new XYLine(x, y);
        AddLineToDoc(FIELDNAME, document, l);
        writer.AddDocument(document);
        ////// search /////
        // search an intersecting bbox
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        float minX = Math.Min(x[0], x[1]);
        float minY = Math.Min(y[0], y[1]);
        float maxX = Math.Max(x[0], x[1]);
        float maxY = Math.Max(y[0], y[1]);
        Query q = NewRectQuery(FIELDNAME, minX, maxX, minY, maxY);
        AssertEquals(2, searcher.Count(q));
        // search a disjoint bbox
        q = NewRectQuery(FIELDNAME, p.minX - 1F, p.minX + 1F, p.minY - 1F, p.minY + 1F);
        AssertEquals(0, searcher.Count(q));
        // search w/ an intersecting polygon
        q = XYShape.NewPolygonQuery(FIELDNAME, QueryRelation.INTERSECTS, new XYPolygon(new float[] { minX, minX, maxX, maxX, minX }, new float[] { minY, maxY, maxY, minY, minY }));
        AssertEquals(2, searcher.Count(q));
        // search w/ an intersecting line
        q = XYShape.NewLineQuery(FIELDNAME, QueryRelation.INTERSECTS, new XYLine(new float[] { minX, minX, maxX, maxX }, new float[] { minY, maxY, maxY, minY }));
        AssertEquals(2, searcher.Count(q));
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestBoundingBoxQueries()
    {
        Random random = Random();
        XYRectangle r1 = ShapeTestUtil.NextBox(random);
        XYRectangle r2 = ShapeTestUtil.NextBox(random);
        XYPolygon p;
        // find two boxes so that r1 contains r2
        while (true)
        {
            // TODO: Should XYRectangle hold values as float?
            if (AreBoxDisjoint(r1, r2))
            {
                p = ToPolygon(r2);
                try
                {
                    Tessellator.Tessellate(p, random.NextBoolean());
                    break;
                }
                catch (Exception e)
                {
                }
            }

            r1 = ShapeTestUtil.NextBox(random);
            r2 = ShapeTestUtil.NextBox(random);
        }

        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(random, dir);
        // add the polygon to the index
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, p);
        writer.AddDocument(document);
        ////// search /////
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        // Query by itself should match
        Query q = NewRectQuery(FIELDNAME, r2.minX, r2.maxX, r2.minY, r2.maxY);
        AssertEquals(1, searcher.Count(q));
        // r1 contains r2, intersects should match
        q = NewRectQuery(FIELDNAME, r1.minX, r1.maxX, r1.minY, r1.maxY);
        AssertEquals(1, searcher.Count(q));
        // r1 contains r2, WITHIN should match
        q = XYShape.NewBoxQuery(FIELDNAME, QueryRelation.WITHIN, r1.minX, r1.maxX, r1.minY, r1.maxY);
        AssertEquals(1, searcher.Count(q));
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestPointIndexAndDistanceQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        float pX = ShapeTestUtil.NextFloat(Random());
        float py = ShapeTestUtil.NextFloat(Random());
        Org.Apache.Lucene.Document.Field[] fields = XYShape.CreateIndexableFields(FIELDNAME, pX, py);
        foreach (Org.Apache.Lucene.Document.Field f in fields)
        {
            document.Add(f);
        }

        writer.AddDocument(document);
        //// search
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher s = NewSearcher(r);
        XYCircle circle = ShapeTestUtil.NextCircle();
        Component2D circle2D = XYGeometry.Create(circle);
        int expected;
        int expectedDisjoint;
        if (circle2D.Contains(pX, py))
        {
            expected = 1;
            expectedDisjoint = 0;
        }
        else
        {
            expected = 0;
            expectedDisjoint = 1;
        }

        Query q = XYShape.NewDistanceQuery(FIELDNAME, QueryRelation.INTERSECTS, circle);
        AssertEquals(expected, s.Count(q));
        q = XYShape.NewDistanceQuery(FIELDNAME, QueryRelation.WITHIN, circle);
        AssertEquals(expected, s.Count(q));
        q = XYShape.NewDistanceQuery(FIELDNAME, QueryRelation.DISJOINT, circle);
        AssertEquals(expectedDisjoint, s.Count(q));
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestContainsWrappingBooleanQuery()
    {
        float[] ys = new float[]
        {
            -30,
            -30,
            30,
            30,
            -30
        };
        float[] xs = new float[]
        {
            -30,
            30,
            30,
            -30,
            -30
        };
        XYPolygon polygon = new XYPolygon(xs, ys);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, polygon);
        writer.AddDocument(document);
        //// search
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher s = NewSearcher(r);
        XYGeometry[] geometries = new XYGeometry[]
        {
            new XYRectangle(0, 1, 0, 1),
            new XYPoint(4, 4)
        };
        // geometries within the polygon
        Query q = XYShape.NewGeometryQuery(FIELDNAME, QueryRelation.CONTAINS, geometries);
        TopDocs topDocs = s.Search(q, 1);
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertEquals(1.0, topDocs.scoreDocs[0].score, 0.0);
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestContainsIndexedGeometryCollection()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        XYPolygon polygon = new XYPolygon(new float[] { -132, 132, 132, -132, -132 }, new float[] { -64, -64, 64, 64, -64 });
        Org.Apache.Lucene.Document.Field[] polygonFields = XYShape.CreateIndexableFields(FIELDNAME, polygon);
        // POINT(5, 5) inside the indexed polygon
        Org.Apache.Lucene.Document.Field[] pointFields = XYShape.CreateIndexableFields(FIELDNAME, 5, 5);
        int numDocs = Random().NextInt(1000);
        // index the same multi geometry many times
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            foreach (Org.Apache.Lucene.Document.Field f in polygonFields)
            {
                doc.Add(f);
            }

            for (int j = 0; j < 10; j++)
            {
                foreach (Org.Apache.Lucene.Document.Field f in pointFields)
                {
                    doc.Add(f);
                }
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        ///// search //////
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        // Contains is only true if the query geometry is inside a geometry and does not intersect with
        // any other geometry
        // belonging to the same document. In this case the query geometry contains the indexed polygon
        // but the point is
        // inside the query as well, hence the result is 0.
        XYPolygon polygonQuery = new XYPolygon(new float[] { 4, 6, 6, 4, 4 }, new float[] { 4, 4, 6, 6, 4 });
        Query query = XYShape.NewGeometryQuery(FIELDNAME, QueryRelation.CONTAINS, polygonQuery);
        AssertEquals(0, searcher.Count(query));
        XYRectangle rectangle = new XYRectangle(4, 6, 4, 6);
        query = XYShape.NewGeometryQuery(FIELDNAME, QueryRelation.CONTAINS, rectangle);
        AssertEquals(0, searcher.Count(query));
        XYCircle circle = new XYCircle(5, 5, 1);
        query = XYShape.NewGeometryQuery(FIELDNAME, QueryRelation.CONTAINS, circle);
        AssertEquals(0, searcher.Count(query));
        IOUtils.Dispose(w, reader, dir);
    }

    private static bool AreBoxDisjoint(XYRectangle r1, XYRectangle r2)
    {
        return (r1.minX <= r2.minX && r1.minY <= r2.minY && r1.maxX >= r2.maxX && r1.maxY >= r2.maxY);
    }

    private static XYPolygon ToPolygon(XYRectangle r)
    {
        return new XYPolygon(new float[] { r.minX, r.maxX, r.maxX, r.minX, r.minX }, new float[] { r.minY, r.minY, r.maxY, r.maxY, r.minY });
    }
}