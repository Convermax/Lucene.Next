using static Org.Apache.Lucene.Geo.GeoEncodingUtils;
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
public class TestLatLonShape : LuceneTestCase
{
    protected static string FIELDNAME = "field";
    /// <summary>
    /// quantizes a latitude value to be consistent with index encoding
    /// </summary>
    protected static double QuantizeLat(double rawLat)
    {
        return DecodeLatitude(EncodeLatitude(rawLat));
    }

    /// <summary>
    /// quantizes a longitude value to be consistent with index encoding
    /// </summary>
    protected static double QuantizeLon(double rawLon)
    {
        return DecodeLongitude(EncodeLongitude(rawLon));
    }

    protected virtual void AddPolygonsToDoc(string field, Org.Apache.Lucene.Document.Document doc, Polygon polygon)
    {
        Org.Apache.Lucene.Document.Field[] fields = LatLonShape.CreateIndexableFields(field, polygon, Random().NextBoolean());
        foreach (Org.Apache.Lucene.Document.Field f in fields)
        {
            doc.Add(f);
        }
    }

    protected virtual void AddLineToDoc(string field, Org.Apache.Lucene.Document.Document doc, Line line)
    {
        Org.Apache.Lucene.Document.Field[] fields = LatLonShape.CreateIndexableFields(field, line);
        foreach (Org.Apache.Lucene.Document.Field f in fields)
        {
            doc.Add(f);
        }
    }

    protected virtual Query NewRectQuery(string field, double minLat, double maxLat, double minLon, double maxLon)
    {
        return LatLonShape.NewBoxQuery(field, QueryRelation.INTERSECTS, minLat, maxLat, minLon, maxLon);
    }

    public virtual void TestRandomPolygons()
    {
        int numVertices;
        int numPolys = RandomNumbers.RandomIntBetween(Random(), 10, 20);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Polygon polygon;
        Org.Apache.Lucene.Document.Document document;
        for (int i = 0; i < numPolys; i++)
        {
            document = new Org.Apache.Lucene.Document.Document();
            numVertices = TestUtil.NextInt(Random(), 100000, 200000);
            polygon = GeoTestUtil.CreateRegularPolygon(0, 0, AtLeast(1000000), numVertices);
            AddPolygonsToDoc(FIELDNAME, document, polygon);
            writer.AddDocument(document);
        }

        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(0, searcher.Count(NewRectQuery("field", -89.9, -89.8, -179.9, -179.8D)));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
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
        Polygon p = GeoTestUtil.CreateRegularPolygon(0, 90, AtLeast(1000000), numVertices);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, p);
        writer.AddDocument(document);
        // add a line document
        document = new Org.Apache.Lucene.Document.Document();
        // add a line string
        double[] lats = new double[p.NumPoints() - 1];
        double[] lons = new double[p.NumPoints() - 1];
        for (int i = 0; i < lats.Length; ++i)
        {
            lats[i] = p.GetPolyLat(i);
            lons[i] = p.GetPolyLon(i);
        }

        Line l = new Line(lats, lons);
        AddLineToDoc(FIELDNAME, document, l);
        writer.AddDocument(document);
        ////// search /////
        // search an intersecting bbox
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        double minLat = Math.Min(lats[0], lats[1]);
        double minLon = Math.Min(lons[0], lons[1]);
        double maxLat = Math.Max(lats[0], lats[1]);
        double maxLon = Math.Max(lons[0], lons[1]);
        Query q = NewRectQuery(FIELDNAME, minLat, maxLat, minLon, maxLon);
        AssertEquals(2, searcher.Count(q));
        // search a disjoint bbox
        q = NewRectQuery(FIELDNAME, p.minLat - 1D, p.minLat + 1, p.minLon - 1D, p.minLon + 1D);
        AssertEquals(0, searcher.Count(q));
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestBasicContains()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a random polygon document
        double[] polyLats = new double[]
        {
            -10,
            -10,
            10,
            10,
            -10
        };
        double[] polyLons = new double[]
        {
            -10,
            10,
            10,
            -10,
            -10
        };
        Polygon p = new Polygon(polyLats, polyLons);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, p);
        writer.AddDocument(document);
        // add a line document
        document = new Org.Apache.Lucene.Document.Document();
        // add a line string
        double[] lats = new double[p.NumPoints() - 1];
        double[] lons = new double[p.NumPoints() - 1];
        for (int i = 0; i < lats.Length; ++i)
        {
            lats[i] = p.GetPolyLat(i);
            lons[i] = p.GetPolyLon(i);
        }

        Line l = new Line(lats, lons);
        AddLineToDoc(FIELDNAME, document, l);
        writer.AddDocument(document);
        ////// search /////
        // search a Polygon
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        polyLats = new double[]
        {
            -5,
            -5,
            5,
            5,
            -5
        };
        polyLons = new double[]
        {
            -5,
            5,
            5,
            -5,
            -5
        };
        Polygon query = new Polygon(polyLats, polyLons);
        Query q = LatLonShape.NewPolygonQuery(FIELDNAME, QueryRelation.CONTAINS, query);
        AssertEquals(1, searcher.Count(q));
        // search a bounding box
        searcher = NewSearcher(reader);
        q = LatLonShape.NewBoxQuery(FIELDNAME, QueryRelation.CONTAINS, 0, 0, 0, 0);
        AssertEquals(1, searcher.Count(q));
        IOUtils.Dispose(reader, dir);
    }

    /// <summary>
    /// test random polygons with a single hole
    /// </summary>
    public virtual void TestPolygonWithHole()
    {
        int numVertices = TestUtil.NextInt(Random(), 50, 100);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a random polygon with a hole
        Polygon inner = new Polygon(new double[] { -1D, -1D, 1D, 1D, -1D }, new double[] { -91D, -89D, -89D, -91.0, -91.0 });
        Polygon outer = GeoTestUtil.CreateRegularPolygon(0, -90, AtLeast(1000000), numVertices);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, new Polygon(outer.GetPolyLats(), outer.GetPolyLons(), inner));
        writer.AddDocument(document);
        ///// search //////
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        // search a bbox in the hole
        Query q = NewRectQuery(FIELDNAME, inner.minLat + 1E-6, inner.maxLat - 1E-6, inner.minLon + 1E-6, inner.maxLon - 1E-6);
        AssertEquals(0, searcher.Count(q));
        IOUtils.Dispose(reader, dir);
    }

    /// <summary>
    /// test we can search for a point with a large number of vertices
    /// </summary>
    public virtual void TestLargeVertexPolygon()
    {
        int numVertices = TEST_NIGHTLY ? TestUtil.NextInt(Random(), 200000, 500000) : TestUtil.NextInt(Random(), 20000, 50000);
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < numVertices / 100)
        {
            iwc.SetMaxBufferedDocs(numVertices / 100);
        }

        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir(GetType().GetSimpleName()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        // add a random polygon without a hole
        Polygon p = GeoTestUtil.CreateRegularPolygon(0, 90, AtLeast(1000000), numVertices);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, p);
        writer.AddDocument(document);
        // add a random polygon with a hole
        Polygon inner = new Polygon(new double[] { -1D, -1D, 1D, 1D, -1D }, new double[] { -91D, -89D, -89D, -91.0, -91.0 });
        Polygon outer = GeoTestUtil.CreateRegularPolygon(0, -90, AtLeast(1000000), numVertices);
        document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, new Polygon(outer.GetPolyLats(), outer.GetPolyLons(), inner));
        writer.AddDocument(document);
        ////// search /////
        // search an intersecting bbox
        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = NewRectQuery(FIELDNAME, -1D, 1D, p.minLon, p.maxLon);
        AssertEquals(1, searcher.Count(q));
        // search a disjoint bbox
        q = NewRectQuery(FIELDNAME, p.minLat - 1D, p.minLat + 1, p.minLon - 1D, p.minLon + 1D);
        AssertEquals(0, searcher.Count(q));
        // search a bbox in the hole
        q = NewRectQuery(FIELDNAME, inner.minLat + 1E-6, inner.maxLat - 1E-6, inner.minLon + 1E-6, inner.maxLon - 1E-6);
        AssertEquals(0, searcher.Count(q));
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestWithinDateLine()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Polygon indexPoly1 = new Polygon(new double[] { -7.5D, 15D, 15D, 0D, -7.5D }, new double[] { -180D, -180D, -176D, -176D, -180D });
        Polygon indexPoly2 = new Polygon(new double[] { 15D, -7.5D, -15D, -10D, 15D, 15D }, new double[] { 180D, 180D, 176D, 174D, 176D, 180D });
        AddPolygonsToDoc("test", doc, indexPoly1);
        AddPolygonsToDoc("test", doc, indexPoly2);
        w.AddDocument(doc);
        w.ForceMerge(1);
        ///// search //////
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Polygon[] searchPoly = new Polygon[]
        {
            new Polygon(new double[] { -20D, 20D, 20D, -20D, -20D }, new double[] { -180D, -180D, -170D, -170D, -180D }),
            new Polygon(new double[] { 20D, -20D, -20D, 20D, 20D }, new double[] { 180D, 180D, 170D, 170D, 180D })
        };
        Query q = LatLonShape.NewPolygonQuery("test", QueryRelation.WITHIN, searchPoly);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewPolygonQuery("test", QueryRelation.INTERSECTS, searchPoly);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewPolygonQuery("test", QueryRelation.DISJOINT, searchPoly);
        AssertEquals(0, searcher.Count(q));
        q = LatLonShape.NewPolygonQuery("test", QueryRelation.CONTAINS, searchPoly);
        AssertEquals(0, searcher.Count(q));
        q = LatLonShape.NewBoxQuery("test", QueryRelation.WITHIN, -20, 20, 170, -170);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewBoxQuery("test", QueryRelation.INTERSECTS, -20, 20, 170, -170);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewBoxQuery("test", QueryRelation.DISJOINT, -20, 20, 170, -170);
        AssertEquals(0, searcher.Count(q));
        q = LatLonShape.NewBoxQuery("test", QueryRelation.CONTAINS, -20, 20, 170, -170);
        AssertEquals(0, searcher.Count(q));
        IOUtils.Dispose(w, reader, dir);
    }

    public virtual void TestContainsDateLine()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Polygon indexPoly1 = new Polygon(new double[] { -2D, -2D, 2D, 2D, -2D }, new double[] { 178D, 180D, 180D, 178D, 178D });
        Polygon indexPoly2 = new Polygon(new double[] { -2D, -2D, 2D, 2D, -2D }, new double[] { -180D, -178D, -178D, -180D, -180D });
        AddPolygonsToDoc("test", doc, indexPoly1);
        AddPolygonsToDoc("test", doc, indexPoly2);
        w.AddDocument(doc);
        w.ForceMerge(1);
        ///// search //////
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Polygon[] searchPoly = new Polygon[]
        {
            new Polygon(new double[] { -1D, -1D, 1D, 1D, -1D }, new double[] { 179D, 180D, 180D, 179D, 179D }),
            new Polygon(new double[] { -1D, -1D, 1D, 1D, -1D }, new double[] { -180D, -179D, -179D, -180D, -180D })
        };
        Query q;
        q = LatLonShape.NewPolygonQuery("test", QueryRelation.INTERSECTS, searchPoly);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewPolygonQuery("test", QueryRelation.DISJOINT, searchPoly);
        AssertEquals(0, searcher.Count(q));
        q = LatLonShape.NewPolygonQuery("test", QueryRelation.WITHIN, searchPoly);
        AssertEquals(0, searcher.Count(q));
        q = LatLonShape.NewBoxQuery("test", QueryRelation.INTERSECTS, -1, 1, 179, -179);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewBoxQuery("test", QueryRelation.WITHIN, -1, 1, 179, -179);
        AssertEquals(0, searcher.Count(q));
        q = LatLonShape.NewBoxQuery("test", QueryRelation.DISJOINT, -1, 1, 179, -179);
        AssertEquals(0, searcher.Count(q));
        IOUtils.Dispose(w, reader, dir);
    }

    public virtual void TestLUCENE8454()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Polygon poly = new Polygon(new double[] { -1.490648725633769E-132D, 90D, 90D, -1.490648725633769E-132D }, new double[] { 0D, 0D, 180D, 0D });
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, poly);
        writer.AddDocument(document);
        ///// search //////
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        // search a bbox in the hole
        Query q = LatLonShape.NewBoxQuery(FIELDNAME, QueryRelation.DISJOINT, -29.46555603761226D, 0.0D, 8.381903171539307E-8D, 0.9999999403953552D);
        AssertEquals(1, searcher.Count(q));
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestPointIndexAndQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        Point p = GeoTestUtil.NextPoint();
        double qLat = GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(p.GetLat()));
        double qLon = GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(p.GetLon()));
        p = new Point(qLat, qLon);
        Org.Apache.Lucene.Document.Field[] fields = LatLonShape.CreateIndexableFields(FIELDNAME, p.GetLat(), p.GetLon());
        foreach (Org.Apache.Lucene.Document.Field f in fields)
        {
            document.Add(f);
        }

        writer.AddDocument(document);
        //// search
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher s = NewSearcher(r);
        // search by same point
        Query q = LatLonShape.NewPointQuery(FIELDNAME, QueryRelation.INTERSECTS, new double[] { p.GetLat(), p.GetLon() });
        AssertEquals(1, s.Count(q));
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestLUCENE8669()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Polygon indexPoly1 = new Polygon(new double[] { -7.5D, 15D, 15D, 0D, -7.5D }, new double[] { -180D, -180D, -176D, -176D, -180D });
        Polygon indexPoly2 = new Polygon(new double[] { 15D, -7.5D, -15D, -10D, 15D, 15D }, new double[] { 180D, 180D, 176D, 174D, 176D, 180D });
        AddPolygonsToDoc(FIELDNAME, doc, indexPoly1);
        AddPolygonsToDoc(FIELDNAME, doc, indexPoly2);
        w.AddDocument(doc);
        w.ForceMerge(1);
        ///// search //////
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Polygon[] searchPoly = new Polygon[]
        {
            new Polygon(new double[] { -20D, 20D, 20D, -20D, -20D }, new double[] { -180D, -180D, -170D, -170D, -180D }),
            new Polygon(new double[] { 20D, -20D, -20D, 20D, 20D }, new double[] { 180D, 180D, 170D, 170D, 180D })
        };
        Query q = LatLonShape.NewPolygonQuery(FIELDNAME, QueryRelation.WITHIN, searchPoly);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewPolygonQuery(FIELDNAME, QueryRelation.INTERSECTS, searchPoly);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewPolygonQuery(FIELDNAME, QueryRelation.DISJOINT, searchPoly);
        AssertEquals(0, searcher.Count(q));
        q = LatLonShape.NewBoxQuery(FIELDNAME, QueryRelation.WITHIN, -20, 20, 170, -170);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewBoxQuery(FIELDNAME, QueryRelation.INTERSECTS, -20, 20, 170, -170);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewBoxQuery(FIELDNAME, QueryRelation.DISJOINT, -20, 20, 170, -170);
        AssertEquals(0, searcher.Count(q));
        IOUtils.Dispose(w, reader, dir);
    }

    public virtual void TestLUCENE8679()
    {
        double alat = 1.401298464324817E-45;
        double alon = 24.76789767911785;
        double blat = 34.26468306870807;
        double blon = -52.67048754768767;
        Polygon polygon = new Polygon(new double[] { -14.448264200949083, 0, 0, -14.448264200949083, -14.448264200949083 }, new double[] { 0.9999999403953552, 0.9999999403953552, 124.50086371762484, 124.50086371762484, 0.9999999403953552 });
        Component2D polygon2D = LatLonGeometry.Create(polygon);
        bool intersects = polygon2D.IntersectsTriangle(QuantizeLon(alon), QuantizeLat(blat), QuantizeLon(blon), QuantizeLat(blat), QuantizeLon(alon), QuantizeLat(alat));
        AssertTrue(intersects);
        intersects = polygon2D.IntersectsTriangle(QuantizeLon(alon), QuantizeLat(blat), QuantizeLon(alon), QuantizeLat(alat), QuantizeLon(blon), QuantizeLat(blat));
        AssertTrue(intersects);
    }

    public virtual void TestTriangleTouchingEdges()
    {
        Polygon p = new Polygon(new double[] { 0, 0, 1, 1, 0 }, new double[] { 0, 1, 1, 0, 0 });
        Component2D polygon2D = LatLonGeometry.Create(p);
        // 3 shared points
        bool containsTriangle = polygon2D.ContainsTriangle(QuantizeLon(0.5), QuantizeLat(0), QuantizeLon(1), QuantizeLat(0.5), QuantizeLon(0.5), QuantizeLat(1));
        bool intersectsTriangle = polygon2D.IntersectsTriangle(QuantizeLon(0.5), QuantizeLat(0), QuantizeLon(1), QuantizeLat(0.5), QuantizeLon(0.5), QuantizeLat(1));
        AssertTrue(intersectsTriangle);
        AssertTrue(containsTriangle);
        // 2 shared points
        containsTriangle = polygon2D.ContainsTriangle(QuantizeLon(0.5), QuantizeLat(0), QuantizeLon(1), QuantizeLat(0.5), QuantizeLon(0.5), QuantizeLat(0.75));
        intersectsTriangle = polygon2D.IntersectsTriangle(QuantizeLon(0.5), QuantizeLat(0), QuantizeLon(1), QuantizeLat(0.5), QuantizeLon(0.5), QuantizeLat(0.75));
        AssertTrue(intersectsTriangle);
        AssertTrue(containsTriangle);
        // 1 shared point
        containsTriangle = polygon2D.ContainsTriangle(QuantizeLon(0.5), QuantizeLat(0.5), QuantizeLon(0.5), QuantizeLat(0), QuantizeLon(0.75), QuantizeLat(0.75));
        intersectsTriangle = polygon2D.IntersectsTriangle(QuantizeLon(0.5), QuantizeLat(0), QuantizeLon(1), QuantizeLat(0.5), QuantizeLon(0.5), QuantizeLat(0.75));
        AssertTrue(intersectsTriangle);
        AssertTrue(containsTriangle);
        // 1 shared point but out
        containsTriangle = polygon2D.ContainsTriangle(QuantizeLon(1), QuantizeLat(0.5), QuantizeLon(2), QuantizeLat(0), QuantizeLon(2), QuantizeLat(2));
        intersectsTriangle = polygon2D.IntersectsTriangle(QuantizeLon(1), QuantizeLat(0.5), QuantizeLon(2), QuantizeLat(0), QuantizeLon(2), QuantizeLat(2));
        AssertTrue(intersectsTriangle);
        AssertFalse(containsTriangle);
        // 1 shared point but crossing
        containsTriangle = polygon2D.ContainsTriangle(QuantizeLon(0.5), QuantizeLat(0), QuantizeLon(2), QuantizeLat(0.5), QuantizeLon(0.5), QuantizeLat(1));
        intersectsTriangle = polygon2D.IntersectsTriangle(QuantizeLon(0.5), QuantizeLat(0), QuantizeLon(2), QuantizeLat(0.5), QuantizeLon(0.5), QuantizeLat(1));
        AssertTrue(intersectsTriangle);
        AssertFalse(containsTriangle);
        // share one edge
        containsTriangle = polygon2D.ContainsTriangle(QuantizeLon(0), QuantizeLat(0), QuantizeLon(0), QuantizeLat(1), QuantizeLon(0.5), QuantizeLat(0.5));
        intersectsTriangle = polygon2D.IntersectsTriangle(QuantizeLon(0), QuantizeLat(0), QuantizeLon(0), QuantizeLat(1), QuantizeLon(0.5), QuantizeLat(0.5));
        AssertTrue(intersectsTriangle);
        AssertTrue(containsTriangle);
        // share one edge outside
        containsTriangle = polygon2D.ContainsTriangle(QuantizeLon(0), QuantizeLat(1), QuantizeLon(1.5), QuantizeLat(1.5), QuantizeLon(1), QuantizeLat(1));
        intersectsTriangle = polygon2D.IntersectsTriangle(QuantizeLon(0), QuantizeLat(1), QuantizeLon(1.5), QuantizeLat(1.5), QuantizeLon(1), QuantizeLat(1));
        AssertTrue(intersectsTriangle);
        AssertFalse(containsTriangle);
    }

    public virtual void TestLUCENE8736()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        // test polygons:
        Polygon indexPoly1 = new Polygon(new double[] { 4D, 4D, 3D, 3D, 4D }, new double[] { 3D, 4D, 4D, 3D, 3D });
        Polygon indexPoly2 = new Polygon(new double[] { 2D, 2D, 1D, 1D, 2D }, new double[] { 6D, 7D, 7D, 6D, 6D });
        Polygon indexPoly3 = new Polygon(new double[] { 1D, 1D, 0D, 0D, 1D }, new double[] { 3D, 4D, 4D, 3D, 3D });
        Polygon indexPoly4 = new Polygon(new double[] { 2D, 2D, 1D, 1D, 2D }, new double[] { 0D, 1D, 1D, 0D, 0D });
        // index polygons:
        Org.Apache.Lucene.Document.Document doc;
        AddPolygonsToDoc(FIELDNAME, doc = new Org.Apache.Lucene.Document.Document(), indexPoly1);
        w.AddDocument(doc);
        AddPolygonsToDoc(FIELDNAME, doc = new Org.Apache.Lucene.Document.Document(), indexPoly2);
        w.AddDocument(doc);
        AddPolygonsToDoc(FIELDNAME, doc = new Org.Apache.Lucene.Document.Document(), indexPoly3);
        w.AddDocument(doc);
        AddPolygonsToDoc(FIELDNAME, doc = new Org.Apache.Lucene.Document.Document(), indexPoly4);
        w.AddDocument(doc);
        w.ForceMerge(1);
        ///// search //////
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Polygon[] searchPoly = new Polygon[]
        {
            new Polygon(new double[] { 4D, 4D, 0D, 0D, 4D }, new double[] { 0D, 7D, 7D, 0D, 0D })
        };
        Query q = LatLonShape.NewPolygonQuery(FIELDNAME, QueryRelation.WITHIN, searchPoly);
        AssertEquals(4, searcher.Count(q));
        IOUtils.Dispose(w, reader, dir);
    }

    public virtual void TestTriangleCrossingPolygonVertices()
    {
        Polygon p = new Polygon(new double[] { 0, 0, -5, -10, -5, 0 }, new double[] { -1, 1, 5, 0, -5, -1 });
        Component2D polygon2D = LatLonGeometry.Create(p);
        bool intersectsTriangle = polygon2D.IntersectsTriangle(QuantizeLon(-5), QuantizeLat(0), QuantizeLon(10), QuantizeLat(0), QuantizeLon(-5), QuantizeLat(-15));
        AssertTrue(intersectsTriangle);
    }

    public virtual void TestLineCrossingPolygonVertices()
    {
        Polygon p = new Polygon(new double[] { 0, -1, 0, 1, 0 }, new double[] { -1, 0, 1, 0, -1 });
        Component2D polygon2D = LatLonGeometry.Create(p);
        bool intersectsTriangle = polygon2D.IntersectsTriangle(QuantizeLon(-1.5), QuantizeLat(0), QuantizeLon(1.5), QuantizeLat(0), QuantizeLon(-1.5), QuantizeLat(0));
        AssertTrue(intersectsTriangle);
    }

    public virtual void TestLineSharedLine()
    {
        Line l = new Line(new double[] { 0, 0, 0, 0 }, new double[] { -2, -1, 0, 1 });
        Component2D l2d = LatLonGeometry.Create(l);
        bool intersectsLine = l2d.IntersectsLine(QuantizeLon(-5), QuantizeLat(0), QuantizeLon(5), QuantizeLat(0));
        AssertTrue(intersectsLine);
    }

    public virtual void TestLUCENE9055()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        // test polygons:
        // [5, 5], [10, 6], [10, 10], [5, 10], [5, 5] ]
        Polygon indexPoly1 = new Polygon(new double[] { 5D, 6D, 10D, 10D, 5D }, new double[] { 5D, 10D, 10D, 5D, 5D });
        // [ [6, 6], [9, 6], [9, 9], [6, 9], [6, 6] ]
        Polygon indexPoly2 = new Polygon(new double[] { 6D, 6D, 9D, 9D, 6D }, new double[] { 6D, 9D, 9D, 6D, 6D });
        // index polygons:
        Org.Apache.Lucene.Document.Document doc;
        AddPolygonsToDoc(FIELDNAME, doc = new Org.Apache.Lucene.Document.Document(), indexPoly1);
        w.AddDocument(doc);
        AddPolygonsToDoc(FIELDNAME, doc = new Org.Apache.Lucene.Document.Document(), indexPoly2);
        w.AddDocument(doc);
        w.ForceMerge(1);
        ///// search //////
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        // [ [0, 0], [5, 5], [7, 7] ]
        Line searchLine = new Line(new double[] { 0, 5, 7 }, new double[] { 0, 5, 7 });
        Query q = LatLonShape.NewLineQuery(FIELDNAME, QueryRelation.INTERSECTS, searchLine);
        AssertEquals(2, searcher.Count(q));
        IOUtils.Dispose(w, reader, dir);
    }

    public virtual void TestIndexAndQuerySamePolygon()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Polygon polygon;
        while (true)
        {
            try
            {
                polygon = GeoTestUtil.NextPolygon();
                // quantize the polygon
                double[] lats = new double[polygon.NumPoints()];
                double[] lons = new double[polygon.NumPoints()];
                for (int i = 0; i < polygon.NumPoints(); i++)
                {
                    lats[i] = GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(polygon.GetPolyLat(i)));
                    lons[i] = GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(polygon.GetPolyLon(i)));
                }

                polygon = new Polygon(lats, lons);
                Tessellator.Tessellate(polygon, Random().NextBoolean());
                break;
            }
            catch (Exception e)
            {
            }
        }

        AddPolygonsToDoc(FIELDNAME, doc, polygon);
        w.AddDocument(doc);
        w.ForceMerge(1);
        ///// search //////
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = LatLonShape.NewPolygonQuery(FIELDNAME, QueryRelation.WITHIN, polygon);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewPolygonQuery(FIELDNAME, QueryRelation.INTERSECTS, polygon);
        AssertEquals(1, searcher.Count(q));
        q = LatLonShape.NewPolygonQuery(FIELDNAME, QueryRelation.DISJOINT, polygon);
        AssertEquals(0, searcher.Count(q));
        IOUtils.Dispose(w, reader, dir);
    }

    public virtual void TestPointIndexAndDistanceQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        Point p = GeoTestUtil.NextPoint();
        Org.Apache.Lucene.Document.Field[] fields = LatLonShape.CreateIndexableFields(FIELDNAME, p.GetLat(), p.GetLon());
        foreach (Org.Apache.Lucene.Document.Field f in fields)
        {
            document.Add(f);
        }

        writer.AddDocument(document);
        //// search
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher s = NewSearcher(r);
        double lat = GeoTestUtil.NextLatitude();
        double lon = GeoTestUtil.NextLongitude();
        double radiusMeters = Random().NextDouble() * GeoUtils.EARTH_MEAN_RADIUS_METERS * Math.PI / 2.0 + 1.0;
        Circle circle = new Circle(lat, lon, radiusMeters);
        Component2D circle2D = LatLonGeometry.Create(circle);
        int expected;
        int expectedDisjoint;
        if (circle2D.Contains(p.GetLon(), p.GetLat()))
        {
            expected = 1;
            expectedDisjoint = 0;
        }
        else
        {
            expected = 0;
            expectedDisjoint = 1;
        }

        Query q = LatLonShape.NewDistanceQuery(FIELDNAME, QueryRelation.INTERSECTS, circle);
        AssertEquals(expected, s.Count(q));
        q = LatLonShape.NewDistanceQuery(FIELDNAME, QueryRelation.WITHIN, circle);
        AssertEquals(expected, s.Count(q));
        q = LatLonShape.NewDistanceQuery(FIELDNAME, QueryRelation.DISJOINT, circle);
        AssertEquals(expectedDisjoint, s.Count(q));
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestLucene9239()
    {
        double[] lats = new double[]
        {
            -22.350172194105966,
            90.0,
            90.0,
            -22.350172194105966,
            -22.350172194105966
        };
        double[] lons = new double[]
        {
            49.931598911327825,
            49.931598911327825,
            51.40819689137876,
            51.408196891378765,
            49.931598911327825
        };
        Polygon polygon = new Polygon(lats, lons);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, polygon);
        writer.AddDocument(document);
        //// search
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher s = NewSearcher(r);
        Circle circle = new Circle(78.01086555431775, 0.9513280497489234, 1097753.4254892308);
        // Circle is not within the polygon
        Query q = LatLonShape.NewDistanceQuery(FIELDNAME, QueryRelation.CONTAINS, circle);
        AssertEquals(0, s.Count(q));
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestContainsWrappingBooleanQuery()
    {
        double[] lats = new double[]
        {
            -30,
            -30,
            30,
            30,
            -30
        };
        double[] lons = new double[]
        {
            -30,
            30,
            30,
            -30,
            -30
        };
        Polygon polygon = new Polygon(lats, lons);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, polygon);
        writer.AddDocument(document);
        //// search
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher s = NewSearcher(r);
        LatLonGeometry[] geometries = new LatLonGeometry[]
        {
            new Rectangle(0, 1, 0, 1),
            new Point(4, 4)
        };
        // geometries within the polygon
        Query q = LatLonShape.NewGeometryQuery(FIELDNAME, QueryRelation.CONTAINS, geometries);
        TopDocs topDocs = s.Search(q, 1);
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertEquals(1.0, topDocs.scoreDocs[0].score, 0.0);
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestContainsGeometryCollectionIntersectsPoint()
    {
        Polygon polygon = new Polygon(new double[] { -64, -64, 64, 64, -64 }, new double[] { -132, 132, 132, -132, -132 });
        DoTestContainsGeometryCollectionIntersects(LatLonShape.CreateIndexableFields(FIELDNAME, polygon), LatLonShape.CreateIndexableFields(FIELDNAME, 5, 5));
    }

    public virtual void TestContainsGeometryCollectionIntersectsLine()
    {
        Polygon polygon = new Polygon(new double[] { -64, -64, 64, 64, -64 }, new double[] { -132, 132, 132, -132, -132 });
        Line line = new Line(new double[] { 5, 5.1 }, new double[] { 5, 5.1 });
        DoTestContainsGeometryCollectionIntersects(LatLonShape.CreateIndexableFields(FIELDNAME, polygon), LatLonShape.CreateIndexableFields(FIELDNAME, line));
    }

    public virtual void TestContainsGeometryCollectionIntersectsPolygon()
    {
        Polygon polygon = new Polygon(new double[] { -64, -64, 64, 64, -64 }, new double[] { -132, 132, 132, -132, -132 });
        Polygon polygonInside = new Polygon(new double[] { 5, 5, 5.1, 5.1, 5 }, new double[] { 5, 5.1, 5.1, 5, 5 });
        DoTestContainsGeometryCollectionIntersects(LatLonShape.CreateIndexableFields(FIELDNAME, polygon), LatLonShape.CreateIndexableFields(FIELDNAME, polygonInside));
    }

    public virtual void TestFlatPolygonDoesNotContainIntersectingLine()
    {
        // Create line intersecting very flat polygon (but not contained)
        double[] lons = new double[]
        {
            -0.001,
            -0.001,
            0.001,
            0.001,
            -0.001
        };
        double[] lats = new double[]
        {
            1E-10,
            0,
            -1E-10,
            0,
            1E-10
        };
        Polygon polygon = new Polygon(lats, lons);
        Line line = new Line(new double[] { 0.0, 0.001 }, new double[] { 0.0, 0.0 });
        // Index the polygon
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        AddPolygonsToDoc(FIELDNAME, document, polygon);
        writer.AddDocument(document);
        // search
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher s = NewSearcher(r);
        // search for line within the polygon
        Query q = LatLonShape.NewGeometryQuery(FIELDNAME, QueryRelation.CONTAINS, line);
        TopDocs topDocs = s.Search(q, 1);
        AssertEquals("Polygon should not contain the line,", 0, topDocs.scoreDocs.Length);
        // cleanup
        IOUtils.Dispose(r, dir);
    }

    private void DoTestContainsGeometryCollectionIntersects(Org.Apache.Lucene.Document.Field[] containsFields, Org.Apache.Lucene.Document.Field[] intersectsField)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = Random().NextInt(1000);
        // index the same multi geometry many times
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            foreach (Org.Apache.Lucene.Document.Field f in containsFields)
            {
                doc.Add(f);
            }

            for (int j = 0; j < 10; j++)
            {
                foreach (Org.Apache.Lucene.Document.Field f in intersectsField)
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
        // belonging to the same document. In this case the query geometry contains the indexed fields
        // but the intersectsFields are
        // inside the query as well, hence the result is 0.
        Polygon polygonQuery = new Polygon(new double[] { 4, 4, 6, 6, 4 }, new double[] { 4, 6, 6, 4, 4 });
        Query query = LatLonShape.NewGeometryQuery(FIELDNAME, QueryRelation.CONTAINS, polygonQuery);
        AssertEquals(0, searcher.Count(query));
        Rectangle rectangle = new Rectangle(4.0, 6.0, 4.0, 6.0);
        query = LatLonShape.NewGeometryQuery(FIELDNAME, QueryRelation.CONTAINS, rectangle);
        AssertEquals(0, searcher.Count(query));
        Circle circle = new Circle(5, 5, 10000);
        query = LatLonShape.NewGeometryQuery(FIELDNAME, QueryRelation.CONTAINS, circle);
        AssertEquals(0, searcher.Count(query));
        IOUtils.Dispose(w, reader, dir);
    }
}