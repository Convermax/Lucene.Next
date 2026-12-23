using Lucene.Codecs;
using Lucene.Codecs.Lucene90;
using Lucene.Document;
using Lucene.Geo;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Bkd;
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

namespace Lucene.Tests.Geo;
public abstract class BaseGeoPointTestCase : LuceneTestCase
{
    protected static readonly string FIELD_NAME = "point";
    protected virtual double NextLongitude()
    {
        return GeoTestUtil.NextLongitude();
    }

    protected virtual double NextLatitude()
    {
        return GeoTestUtil.NextLatitude();
    }

    protected virtual Rectangle NextBox()
    {
        return GeoTestUtil.NextBox();
    }

    protected virtual Circle NextCircle()
    {
        return GeoTestUtil.NextCircle();
    }

    protected virtual Polygon NextPolygon()
    {
        return GeoTestUtil.NextPolygon();
    }

    protected virtual LatLonGeometry[] NextGeometry()
    {
        int length = Random().NextInt(4) + 1;
        LatLonGeometry[] geometries = new LatLonGeometry[length];
        for (int i = 0; i < length; i++)
        {
            LatLonGeometry geometry;
            switch (Random().NextInt(3))
            {
                case 0:
                    geometry = NextBox();
                    break;
                case 1:
                    geometry = NextCircle();
                    break;
                default:
                    geometry = NextPolygon();
                    break;
            }

            geometries[i] = geometry;
        }

        return geometries;
    }

    /// <summary>
    /// Valid values that should not cause exception
    /// </summary>
    public virtual void TestIndexExtremeValues()
    {
        Lucene.Document.Document document = new Lucene.Document.Document();
        AddPointToDoc("foo", document, 90.0, 180.0);
        AddPointToDoc("foo", document, 90.0, -180.0);
        AddPointToDoc("foo", document, -90.0, 180.0);
        AddPointToDoc("foo", document, -90.0, -180.0);
    }

    /// <summary>
    /// Invalid values
    /// </summary>
    public virtual void TestIndexOutOfRangeValues()
    {
        Lucene.Document.Document document = new Lucene.Document.Document();
        ArgumentException expected;
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, MathUtils.NextUp(90.0), 50.0);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid latitude"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, MathUtils.NextDown(-90.0), 50.0);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid latitude"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, 90.0, MathUtils.NextUp(180.0));
        }));
        AssertTrue(expected.GetMessage().Contains("invalid longitude"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, 90.0, MathUtils.NextDown(-180.0));
        }));
        AssertTrue(expected.GetMessage().Contains("invalid longitude"));
    }

    /// <summary>
    /// NaN: illegal
    /// </summary>
    public virtual void TestIndexNaNValues()
    {
        Lucene.Document.Document document = new Lucene.Document.Document();
        ArgumentException expected;
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, double.NaN, 50.0);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid latitude"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, 50.0, double.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid longitude"));
    }

    /// <summary>
    /// Inf: illegal
    /// </summary>
    public virtual void TestIndexInfValues()
    {
        Lucene.Document.Document document = new Lucene.Document.Document();
        ArgumentException expected;
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, double.PositiveInfinity, 50.0);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid latitude"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, double.NegativeInfinity, 50.0);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid latitude"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, 50.0, double.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid longitude"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, 50.0, double.NegativeInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid longitude"));
    }

    /// <summary>
    /// Add a single point and search for it in a box
    /// </summary>
     // NOTE: we don't currently supply an exact search, only ranges, because of the lossiness...
    public virtual void TestBoxBasics()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a doc with a point
        Lucene.Document.Document document = new Lucene.Document.Document();
        AddPointToDoc("field", document, 18.313694, -65.227444);
        writer.AddDocument(document);
        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(1, searcher.Count(NewRectQuery("field", 18, 19, -66, -65)));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// null field name not allowed
    /// </summary>
    public virtual void TestBoxNull()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NewRectQuery(null, 18, 19, -66, -65);
        }));
        AssertTrue(expected.GetMessage().Contains("field must not be null"));
    }

    // box should not accept invalid lat/lon
    public virtual void TestBoxInvalidCoordinates()
    {
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            NewRectQuery("field", -92.0, -91.0, 179.0, 181.0);
        }));
    }

    /// <summary>
    /// test we can search for a point
    /// </summary>
    public virtual void TestDistanceBasics()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a doc with a location
        Lucene.Document.Document document = new Lucene.Document.Document();
        AddPointToDoc("field", document, 18.313694, -65.227444);
        writer.AddDocument(document);
        // search within 50km and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(1, searcher.Count(NewDistanceQuery("field", 18, -65, 50000)));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// null field name not allowed
    /// </summary>
    public virtual void TestDistanceNull()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NewDistanceQuery(null, 18, -65, 50000);
        }));
        AssertTrue(expected.GetMessage().Contains("field must not be null"));
    }

    /// <summary>
    /// distance query should not accept invalid lat/lon as origin
    /// </summary>
    public virtual void TestDistanceIllegal()
    {
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            NewDistanceQuery("field", 92.0, 181.0, 120000);
        }));
    }

    /// <summary>
    /// negative distance queries are not allowed
    /// </summary>
    public virtual void TestDistanceNegative()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NewDistanceQuery("field", 18, 19, -1);
        }));
        AssertTrue(expected.GetMessage().Contains("radiusMeters"));
        AssertTrue(expected.GetMessage().Contains("invalid"));
    }

    /// <summary>
    /// NaN distance queries are not allowed
    /// </summary>
    public virtual void TestDistanceNaN()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NewDistanceQuery("field", 18, 19, double.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("radiusMeters"));
        AssertTrue(expected.GetMessage().Contains("invalid"));
    }

    /// <summary>
    /// Inf distance queries are not allowed
    /// </summary>
    public virtual void TestDistanceInf()
    {
        ArgumentException expected;
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NewDistanceQuery("field", 18, 19, double.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("radiusMeters"));
        AssertTrue(expected.GetMessage().Contains("invalid"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NewDistanceQuery("field", 18, 19, double.NegativeInfinity);
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("radiusMeters"));
        AssertTrue(expected.GetMessage().Contains("invalid"));
    }

    /// <summary>
    /// test we can search for a polygon
    /// </summary>
    public virtual void TestPolygonBasics()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a doc with a point
        Lucene.Document.Document document = new Lucene.Document.Document();
        AddPointToDoc("field", document, 18.313694, -65.227444);
        writer.AddDocument(document);
        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(1, searcher.Count(NewPolygonQuery("field", new Polygon(new double[] { 18, 18, 19, 19, 18 }, new double[] { -66, -65, -65, -66, -66 }))));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test we can search for a polygon with a hole (but still includes the doc)
    /// </summary>
    public virtual void TestPolygonHole()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a doc with a point
        Lucene.Document.Document document = new Lucene.Document.Document();
        AddPointToDoc("field", document, 18.313694, -65.227444);
        writer.AddDocument(document);
        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Polygon inner = new Polygon(new double[] { 18.5, 18.5, 18.7, 18.7, 18.5 }, new double[] { -65.7, -65.4, -65.4, -65.7, -65.7 });
        Polygon outer = new Polygon(new double[] { 18, 18, 19, 19, 18 }, new double[] { -66, -65, -65, -66, -66 }, inner);
        AssertEquals(1, searcher.Count(NewPolygonQuery("field", outer)));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test we can search for a polygon with a hole (that excludes the doc)
    /// </summary>
    public virtual void TestPolygonHoleExcludes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a doc with a point
        Lucene.Document.Document document = new Lucene.Document.Document();
        AddPointToDoc("field", document, 18.313694, -65.227444);
        writer.AddDocument(document);
        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Polygon inner = new Polygon(new double[] { 18.2, 18.2, 18.4, 18.4, 18.2 }, new double[] { -65.3, -65.2, -65.2, -65.3, -65.3 });
        Polygon outer = new Polygon(new double[] { 18, 18, 19, 19, 18 }, new double[] { -66, -65, -65, -66, -66 }, inner);
        AssertEquals(0, searcher.Count(NewPolygonQuery("field", outer)));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test we can search for a multi-polygon
    /// </summary>
    public virtual void TestMultiPolygonBasics()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a doc with a point
        Lucene.Document.Document document = new Lucene.Document.Document();
        AddPointToDoc("field", document, 18.313694, -65.227444);
        writer.AddDocument(document);
        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Polygon a = new Polygon(new double[] { 28, 28, 29, 29, 28 }, new double[] { -56, -55, -55, -56, -56 });
        Polygon b = new Polygon(new double[] { 18, 18, 19, 19, 18 }, new double[] { -66, -65, -65, -66, -66 });
        AssertEquals(1, searcher.Count(NewPolygonQuery("field", a, b)));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// null field name not allowed
    /// </summary>
    public virtual void TestPolygonNullField()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NewPolygonQuery(null, new Polygon(new double[] { 18, 18, 19, 19, 18 }, new double[] { -66, -65, -65, -66, -66 }));
        }));
        AssertTrue(expected.GetMessage().Contains("field must not be null"));
    }

    // A particularly tricky adversary for BKD tree:
    public virtual void TestSamePointManyTimes()
    {
        int numPoints = AtLeast(1000);
        // Every doc has 2 points:
        double theLat = NextLatitude();
        double theLon = NextLongitude();
        double[] lats = new double[numPoints];
        DummyArrays.Fill(lats, theLat);
        double[] lons = new double[numPoints];
        DummyArrays.Fill(lons, theLon);
        Verify(lats, lons);
    }

    // A particularly tricky adversary for BKD tree:
    public virtual void TestLowCardinality()
    {
        int numPoints = AtLeast(1000);
        int cardinality = TestUtil.NextInt(Random(), 2, 20);
        double[] diffLons = new double[cardinality];
        double[] diffLats = new double[cardinality];
        for (int i = 0; i < cardinality; i++)
        {
            diffLats[i] = NextLatitude();
            diffLons[i] = NextLongitude();
        }

        double[] lats = new double[numPoints];
        double[] lons = new double[numPoints];
        for (int i = 0; i < numPoints; i++)
        {
            int index = Random().NextInt(cardinality);
            lats[i] = diffLats[index];
            lons[i] = diffLons[index];
        }

        Verify(lats, lons);
    }

    public virtual void TestAllLatEqual()
    {
        int numPoints = AtLeast(1000);
        double lat = NextLatitude();
        double[] lats = new double[numPoints];
        double[] lons = new double[numPoints];
        bool haveRealDoc = false;
        for (int docID = 0; docID < numPoints; docID++)
        {
            int x = Random().NextInt(20);
            if (x == 17)
            {
                // Some docs don't have a point:
                lats[docID] = double.NaN;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  doc=" + docID + " is missing");
                }

                continue;
            }

            if (docID > 0 && x == 14 && haveRealDoc)
            {
                int oldDocID;
                while (true)
                {
                    oldDocID = Random().NextInt(docID);
                    if (double.IsNaN(lats[oldDocID]) == false)
                    {
                        break;
                    }
                }

                // Fully identical point:
                lons[docID] = lons[oldDocID];
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  doc=" + docID + " lat=" + lat + " lon=" + lons[docID] + " (same lat/lon as doc=" + oldDocID + ")");
                }
            }
            else
            {
                lons[docID] = NextLongitude();
                haveRealDoc = true;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  doc=" + docID + " lat=" + lat + " lon=" + lons[docID]);
                }
            }

            lats[docID] = lat;
        }

        Verify(lats, lons);
    }

    public virtual void TestAllLonEqual()
    {
        int numPoints = AtLeast(1000);
        double theLon = NextLongitude();
        double[] lats = new double[numPoints];
        double[] lons = new double[numPoints];
        bool haveRealDoc = false;
        for (int docID = 0; docID < numPoints; docID++)
        {
            int x = Random().NextInt(20);
            if (x == 17)
            {
                // Some docs don't have a point:
                lats[docID] = double.NaN;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  doc=" + docID + " is missing");
                }

                continue;
            }

            if (docID > 0 && x == 14 && haveRealDoc)
            {
                int oldDocID;
                while (true)
                {
                    oldDocID = Random().NextInt(docID);
                    if (double.IsNaN(lats[oldDocID]) == false)
                    {
                        break;
                    }
                }

                // Fully identical point:
                lats[docID] = lats[oldDocID];
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  doc=" + docID + " lat=" + lats[docID] + " lon=" + theLon + " (same lat/lon as doc=" + oldDocID + ")");
                }
            }
            else
            {
                lats[docID] = NextLatitude();
                haveRealDoc = true;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  doc=" + docID + " lat=" + lats[docID] + " lon=" + theLon);
                }
            }

            lons[docID] = theLon;
        }

        Verify(lats, lons);
    }

    public virtual void TestMultiValued()
    {
        int numPoints = AtLeast(1000);
        // Every doc has 2 points:
        double[] lats = new double[2 * numPoints];
        double[] lons = new double[2 * numPoints];
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // We rely on docID order:
        iwc.SetMergePolicy(NewLogMergePolicy());
        // and on seeds being able to reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        for (int id = 0; id < numPoints; id++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            lats[2 * id] = QuantizeLat(NextLatitude());
            lons[2 * id] = QuantizeLon(NextLongitude());
            doc.Add(new StringField("id", "" + id, Field.Store.YES));
            AddPointToDoc(FIELD_NAME, doc, lats[2 * id], lons[2 * id]);
            lats[2 * id + 1] = QuantizeLat(NextLatitude());
            lons[2 * id + 1] = QuantizeLon(NextLongitude());
            AddPointToDoc(FIELD_NAME, doc, lats[2 * id + 1], lons[2 * id + 1]);
            if (VERBOSE)
            {
                DummySystem.@out.Println("id=" + id);
                DummySystem.@out.Println("  lat=" + lats[2 * id] + " lon=" + lons[2 * id]);
                DummySystem.@out.Println("  lat=" + lats[2 * id + 1] + " lon=" + lons[2 * id + 1]);
            }

            w.AddDocument(doc);
        }

        // TODO: share w/ verify; just need parallel array of the expected ids
        if (Random().NextBoolean())
        {
            w.ForceMerge(1);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        int iters = AtLeast(25);
        for (int iter = 0; iter < iters; iter++)
        {
            Rectangle rect = NextBox();
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter + " rect=" + rect);
            }

            Query query = NewRectQuery(FIELD_NAME, rect.minLat, rect.maxLat, rect.minLon, rect.maxLon);
            FixedBitSet hits = SearchIndex(s, query, r.MaxDoc());
            bool fail = false;
            StoredFields storedFields = s.StoredFields();
            for (int docID = 0; docID < lats.Length / 2; docID++)
            {
                double latDoc1 = lats[2 * docID];
                double lonDoc1 = lons[2 * docID];
                double latDoc2 = lats[2 * docID + 1];
                double lonDoc2 = lons[2 * docID + 1];
                bool result1 = RectContainsPoint(rect, latDoc1, lonDoc1);
                bool result2 = RectContainsPoint(rect, latDoc2, lonDoc2);
                bool expected = result1 || result2;
                if (hits[docID] != expected)
                {
                    string id = storedFields.Document(docID)["id"];
                    if (expected)
                    {
                        DummySystem.@out.Println("TEST: id=" + id + " docID=" + docID + " should match but did not");
                    }
                    else
                    {
                        DummySystem.@out.Println("TEST: id=" + id + " docID=" + docID + " should not match but did");
                    }

                    DummySystem.@out.Println("  rect=" + rect);
                    DummySystem.@out.Println("  lat=" + latDoc1 + " lon=" + lonDoc1 + "\n  lat=" + latDoc2 + " lon=" + lonDoc2);
                    DummySystem.@out.Println("  result1=" + result1 + " result2=" + result2);
                    fail = true;
                }
            }

            if (fail)
            {
                Fail("some hits were wrong");
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomTiny()
    {
        // Make sure single-leaf-node case is OK:
        DoTestRandom(10);
    }

    public virtual void TestRandomMedium()
    {
        DoTestRandom(1000);
    }

    [Nightly]
    public virtual void TestRandomBig()
    {
        AssumeFalse("Direct codec can OOME on this test", TestUtil.GetDocValuesFormat(FIELD_NAME).Equals("Direct"));
        DoTestRandom(200000);
    }

    private void DoTestRandom(int count)
    {
        int numPoints = AtLeast(count);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: numPoints=" + numPoints);
        }

        double[] lats = new double[numPoints];
        double[] lons = new double[numPoints];
        bool haveRealDoc = false;
        for (int id = 0; id < numPoints; id++)
        {
            int x = Random().NextInt(20);
            if (x == 17)
            {
                // Some docs don't have a point:
                lats[id] = double.NaN;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  id=" + id + " is missing");
                }

                continue;
            }

            if (id > 0 && x < 3 && haveRealDoc)
            {
                int oldID;
                while (true)
                {
                    oldID = Random().NextInt(id);
                    if (double.IsNaN(lats[oldID]) == false)
                    {
                        break;
                    }
                }

                if (x == 0)
                {
                    // Identical lat to old point
                    lats[id] = lats[oldID];
                    lons[id] = NextLongitude();
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  id=" + id + " lat=" + lats[id] + " lon=" + lons[id] + " (same lat as doc=" + oldID + ")");
                    }
                }
                else if (x == 1)
                {
                    // Identical lon to old point
                    lats[id] = NextLatitude();
                    lons[id] = lons[oldID];
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  id=" + id + " lat=" + lats[id] + " lon=" + lons[id] + " (same lon as doc=" + oldID + ")");
                    }
                }
                else
                {
                    if (Asserts.Enabled && !(x == 2))
                        throw new InvalidOperationException("x==2");
                    // Fully identical point:
                    lats[id] = lats[oldID];
                    lons[id] = lons[oldID];
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  id=" + id + " lat=" + lats[id] + " lon=" + lons[id] + " (same lat/lon as doc=" + oldID + ")");
                    }
                }
            }
            else
            {
                lats[id] = NextLatitude();
                lons[id] = NextLongitude();
                haveRealDoc = true;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  id=" + id + " lat=" + lats[id] + " lon=" + lons[id]);
                }
            }
        }

        Verify(lats, lons);
    }

    /// <summary>
    /// Override this to quantize randomly generated lat, so the test won't fail due to quantization
    /// errors, which are 1) annoying to debug, and 2) should never affect "real" usage terribly.
    /// </summary>
    protected virtual double QuantizeLat(double lat)
    {
        return lat;
    }

    /// <summary>
    /// Override this to quantize randomly generated lon, so the test won't fail due to quantization
    /// errors, which are 1) annoying to debug, and 2) should never affect "real" usage terribly.
    /// </summary>
    protected virtual double QuantizeLon(double lon)
    {
        return lon;
    }

    protected abstract void AddPointToDoc(string field, Lucene.Document.Document doc, double lat, double lon);
    protected abstract Query NewRectQuery(string field, double minLat, double maxLat, double minLon, double maxLon);
    protected abstract Query NewDistanceQuery(string field, double centerLat, double centerLon, double radiusMeters);
    protected abstract Query NewPolygonQuery(string field, params Polygon[] polygon);
    protected abstract Query NewGeometryQuery(string field, params LatLonGeometry[] geometry);
    internal static bool RectContainsPoint(Rectangle rect, double pointLat, double pointLon)
    {
        if (Asserts.Enabled && !(double.IsNaN(pointLat) == false))
            throw new InvalidOperationException("Double.IsNaN(pointLat)==false");
        if (pointLat < rect.minLat || pointLat > rect.maxLat)
        {
            return false;
        }

        if (rect.minLon <= rect.maxLon)
        {
            return pointLon >= rect.minLon && pointLon <= rect.maxLon;
        }
        else
        {
            // Rect crosses dateline:
            return pointLon <= rect.maxLon || pointLon >= rect.minLon;
        }
    }

    private void Verify(double[] lats, double[] lons)
    {
        // quantize each value the same way the index does
        // NaN means missing for the doc!!!!!
        for (int i = 0; i < lats.Length; i++)
        {
            if (!double.IsNaN(lats[i]))
            {
                lats[i] = QuantizeLat(lats[i]);
            }
        }

        for (int i = 0; i < lons.Length; i++)
        {
            if (!double.IsNaN(lons[i]))
            {
                lons[i] = QuantizeLon(lons[i]);
            }
        }

        VerifyRandomRectangles(lats, lons);
        VerifyRandomDistances(lats, lons);
        VerifyRandomPolygons(lats, lons);
        VerifyRandomGeometries(lats, lons);
    }

    protected virtual void VerifyRandomRectangles(double[] lats, double[] lons)
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        // Else we can get O(N^2) merging:
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < lats.Length / 100)
        {
            iwc.SetMaxBufferedDocs(lats.Length / 100);
        }

        Lucene.Store.Directory dir;
        if (lats.Length > 100000)
        {
            // Avoid slow codecs like SimpleText
            iwc.SetCodec(TestUtil.GetDefaultCodec());
            dir = NewFSDirectory(CreateTempDir(GetType().GetSimpleName()));
        }
        else
        {
            dir = NewDirectory();
        }

        HashSet<int> deleted = new HashSet<int>();
        // RandomIndexWriter is too slow here:
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        IndexPoints(lats, lons, deleted, w);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        int iters = AtLeast(25);
        Bits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter + " s=" + s);
            }

            Rectangle rect = NextBox();
            Query query = NewRectQuery(FIELD_NAME, rect.minLat, rect.maxLat, rect.minLon, rect.maxLon);
            if (VERBOSE)
            {
                DummySystem.@out.Println("  query=" + query);
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(r, "id");
            for (int docID = 0; docID < maxDoc; docID++)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)(docIDToID.LongValue());
                bool expected;
                if (liveDocs != null && liveDocs[docID] == false)
                {
                    // document is deleted
                    expected = false;
                }
                else if (double.IsNaN(lats[id]))
                {
                    expected = false;
                }
                else
                {
                    expected = RectContainsPoint(rect, lats[id], lons[id]);
                }

                if (hits[docID] != expected)
                {
                    BuildError(docID, expected, id, lats, lons, query, liveDocs, ((b) => b.Append("  rect=").Append(rect)));
                    fail = true;
                }
            }

            if (fail)
            {
                Fail("some hits were wrong");
            }
        }

        IOUtils.Dispose(r, dir);
    }

    protected virtual void VerifyRandomDistances(double[] lats, double[] lons)
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        // Else we can get O(N^2) merging:
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < lats.Length / 100)
        {
            iwc.SetMaxBufferedDocs(lats.Length / 100);
        }

        Lucene.Store.Directory dir;
        if (lats.Length > 100000)
        {
            // Avoid slow codecs like SimpleText
            iwc.SetCodec(TestUtil.GetDefaultCodec());
            dir = NewFSDirectory(CreateTempDir(GetType().GetSimpleName()));
        }
        else
        {
            dir = NewDirectory();
        }

        HashSet<int> deleted = new HashSet<int>();
        // RandomIndexWriter is too slow here:
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        IndexPoints(lats, lons, deleted, w);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        int iters = AtLeast(25);
        Bits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter + " s=" + s);
            }

            // Distance
            double centerLat = NextLatitude();
            double centerLon = NextLongitude();
            // So the query can cover at most 50% of the earth's surface:
            double radiusMeters = Random().NextDouble() * GeoUtils.EARTH_MEAN_RADIUS_METERS * Math.PI / 2.0 + 1.0;
            if (VERBOSE)
            {
                DecimalFormat df = new DecimalFormat("#,###.00", DecimalFormatSymbols.GetInstance(Locale.ENGLISH));
                DummySystem.@out.Println("  radiusMeters = " + df.Format(radiusMeters));
            }

            Query query = NewDistanceQuery(FIELD_NAME, centerLat, centerLon, radiusMeters);
            if (VERBOSE)
            {
                DummySystem.@out.Println("  query=" + query);
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(r, "id");
            for (int docID = 0; docID < maxDoc; docID++)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)(docIDToID.LongValue());
                bool expected;
                if (liveDocs != null && liveDocs[docID] == false)
                {
                    // document is deleted
                    expected = false;
                }
                else if (double.IsNaN(lats[id]))
                {
                    expected = false;
                }
                else
                {
                    expected = SloppyMath.HaversinMeters(centerLat, centerLon, lats[id], lons[id]) <= radiusMeters;
                }

                if (hits[docID] != expected)
                {
                    Action<StringBuilder> explain = ((b) =>
                    {
                        if (double.IsNaN(lats[id]) == false)
                        {
                            double distanceMeters = SloppyMath.HaversinMeters(centerLat, centerLon, lats[id], lons[id]);
                            b.Append("  centerLat=").Append(centerLat).Append(" centerLon=").Append(centerLon).Append(" distanceMeters=").Append(distanceMeters).Append(" vs radiusMeters=").Append(radiusMeters);
                        }
                    });
                    BuildError(docID, expected, id, lats, lons, query, liveDocs, explain);
                    fail = true;
                }
            }

            if (fail)
            {
                Fail("some hits were wrong");
            }
        }

        IOUtils.Dispose(r, dir);
    }

    protected virtual void VerifyRandomPolygons(double[] lats, double[] lons)
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        // Else we can get O(N^2) merging:
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < lats.Length / 100)
        {
            iwc.SetMaxBufferedDocs(lats.Length / 100);
        }

        Lucene.Store.Directory dir;
        if (lats.Length > 100000)
        {
            // Avoid slow codecs like SimpleText
            iwc.SetCodec(TestUtil.GetDefaultCodec());
            dir = NewFSDirectory(CreateTempDir(GetType().GetSimpleName()));
        }
        else
        {
            dir = NewDirectory();
        }

        HashSet<int> deleted = new HashSet<int>();
        // RandomIndexWriter is too slow here:
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        IndexPoints(lats, lons, deleted, w);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        // We can't wrap with "exotic" readers because points needs to work:
        IndexSearcher s = NewSearcher(r);
        int iters = AtLeast(75);
        Bits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter + " s=" + s);
            }

            // Polygon
            Polygon polygon = NextPolygon();
            Query query = NewPolygonQuery(FIELD_NAME, polygon);
            if (VERBOSE)
            {
                DummySystem.@out.Println("  query=" + query);
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(r, "id");
            for (int docID = 0; docID < maxDoc; docID++)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)(docIDToID.LongValue());
                bool expected;
                if (liveDocs != null && liveDocs[docID] == false)
                {
                    // document is deleted
                    expected = false;
                }
                else if (double.IsNaN(lats[id]))
                {
                    expected = false;
                }
                else
                {
                    expected = GeoTestUtil.ContainsSlowly(polygon, lats[id], lons[id]);
                }

                if (hits[docID] != expected)
                {
                    BuildError(docID, expected, id, lats, lons, query, liveDocs, ((b) => b.Append("  polygon=").Append(polygon)));
                    fail = true;
                }
            }

            if (fail)
            {
                Fail("some hits were wrong");
            }
        }

        IOUtils.Dispose(r, dir);
    }

    protected virtual void VerifyRandomGeometries(double[] lats, double[] lons)
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        // Else we can get O(N^2) merging:
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < lats.Length / 100)
        {
            iwc.SetMaxBufferedDocs(lats.Length / 100);
        }

        Lucene.Store.Directory dir;
        if (lats.Length > 100000)
        {
            // Avoid slow codecs like SimpleText
            iwc.SetCodec(TestUtil.GetDefaultCodec());
            dir = NewFSDirectory(CreateTempDir(GetType().GetSimpleName()));
        }
        else
        {
            dir = NewDirectory();
        }

        HashSet<int> deleted = new HashSet<int>();
        // RandomIndexWriter is too slow here:
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        IndexPoints(lats, lons, deleted, w);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        // We can't wrap with "exotic" readers because points needs to work:
        IndexSearcher s = NewSearcher(r);
        int iters = AtLeast(75);
        Bits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter + " s=" + s);
            }

            // Polygon
            LatLonGeometry[] geometries = NextGeometry();
            Query query = NewGeometryQuery(FIELD_NAME, geometries);
            if (VERBOSE)
            {
                DummySystem.@out.Println("  query=" + query);
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            Component2D component2D = LatLonGeometry.Create(geometries);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(r, "id");
            for (int docID = 0; docID < maxDoc; docID++)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)(docIDToID.LongValue());
                bool expected;
                if (liveDocs != null && liveDocs[docID] == false)
                {
                    // document is deleted
                    expected = false;
                }
                else if (double.IsNaN(lats[id]))
                {
                    expected = false;
                }
                else
                {
                    expected = component2D.Contains(QuantizeLon(lons[id]), QuantizeLat(lats[id]));
                }

                if (hits[docID] != expected)
                {
                    BuildError(docID, expected, id, lats, lons, query, liveDocs, ((b) => b.Append("  geometry=").Append(DummyArrays.ToString(geometries))));
                    fail = true;
                }
            }

            if (fail)
            {
                Fail("some hits were wrong");
            }
        }

        IOUtils.Dispose(r, dir);
    }

    private void IndexPoints(double[] lats, double[] lons, HashSet<int> deleted, Lucene.Index.IndexWriter w)
    {
        for (int id = 0; id < lats.Length; id++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "" + id, Field.Store.NO));
            doc.Add(new NumericDocValuesField("id", id));
            if (double.IsNaN(lats[id]) == false)
            {
                AddPointToDoc(FIELD_NAME, doc, lats[id], lons[id]);
            }

            w.AddDocument(doc);
            if (id > 0 && Random().NextInt(100) == 42)
            {
                int idToDelete = Random().NextInt(id);
                w.DeleteDocuments(new Term("id", "" + idToDelete));
                deleted.Add(idToDelete);
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  delete id=" + idToDelete);
                }
            }
        }

        if (Random().NextBoolean())
        {
            w.ForceMerge(1);
        }
    }

    private FixedBitSet SearchIndex(IndexSearcher s, Query query, int maxDoc)
    {
        return s.Search(query, FixedBitSetCollector.CreateManager(maxDoc));
    }

    private void BuildError(int docID, bool expected, int id, double[] lats, double[] lons, Query query, Bits liveDocs, Action<StringBuilder> explain)
    {
        StringBuilder b = new StringBuilder();
        if (expected)
        {
            b.Append("FAIL: id=").Append(id).Append(" should match but did not\n");
        }
        else
        {
            b.Append("FAIL: id=").Append(id).Append(" should not match but did\n");
        }

        b.Append("  query=").Append(query).Append(" docID=").Append(docID).Append("\n");
        b.Append("  lat=").Append(lats[id]).Append(" lon=").Append(lons[id]).Append("\n");
        b.Append("  deleted?=").Append(liveDocs != null && liveDocs[docID] == false);
        explain.Accept(b);
        if (true)
        {
            Fail("wrong hit (first of possibly more):\n\n" + b);
        }
        else
        {
            DummySystem.@out.Println(b.ToString());
        }
    }

    public virtual void TestRectBoundariesAreInclusive()
    {
        Rectangle rect;
        // TODO: why this dateline leniency???
        while (true)
        {
            rect = NextBox();
            if (rect.CrossesDateline() == false)
            {
                break;
            }
        }

        // this test works in quantized space: for testing inclusiveness of exact edges it must be aware
        // of index-time quantization!
        rect = new Rectangle(QuantizeLat(rect.minLat), QuantizeLat(rect.maxLat), QuantizeLon(rect.minLon), QuantizeLon(rect.maxLon));
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        for (int x = 0; x < 3; x++)
        {
            double lat;
            if (x == 0)
            {
                lat = rect.minLat;
            }
            else if (x == 1)
            {
                lat = QuantizeLat((rect.minLat + rect.maxLat) / 2.0);
            }
            else
            {
                lat = rect.maxLat;
            }

            for (int y = 0; y < 3; y++)
            {
                double lon;
                if (y == 0)
                {
                    lon = rect.minLon;
                }
                else if (y == 1)
                {
                    if (x == 1)
                    {
                        continue;
                    }

                    lon = QuantizeLon((rect.minLon + rect.maxLon) / 2.0);
                }
                else
                {
                    lon = rect.maxLon;
                }

                Lucene.Document.Document doc = new Lucene.Document.Document();
                AddPointToDoc(FIELD_NAME, doc, lat, lon);
                w.AddDocument(doc);
            }
        }

        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r, false);
        // exact edge cases
        AssertEquals(8, s.Count(NewRectQuery(FIELD_NAME, rect.minLat, rect.maxLat, rect.minLon, rect.maxLon)));
        // expand 1 ulp in each direction if possible and test a slightly larger box!
        if (rect.minLat != -90)
        {
            AssertEquals(8, s.Count(NewRectQuery(FIELD_NAME, MathUtils.NextDown(rect.minLat), rect.maxLat, rect.minLon, rect.maxLon)));
        }

        if (rect.maxLat != 90)
        {
            AssertEquals(8, s.Count(NewRectQuery(FIELD_NAME, rect.minLat, MathUtils.NextUp(rect.maxLat), rect.minLon, rect.maxLon)));
        }

        if (rect.minLon != -180)
        {
            AssertEquals(8, s.Count(NewRectQuery(FIELD_NAME, rect.minLat, rect.maxLat, MathUtils.NextDown(rect.minLon), rect.maxLon)));
        }

        if (rect.maxLon != 180)
        {
            AssertEquals(8, s.Count(NewRectQuery(FIELD_NAME, rect.minLat, rect.maxLat, rect.minLon, MathUtils.NextUp(rect.maxLon))));
        }

        // now shrink 1 ulp in each direction if possible: it should not include bogus stuff
        // we can't shrink if values are already at extremes, and
        // we can't do this if rectangle is actually a line or we will create a cross-dateline query
        if (rect.minLat != 90 && rect.maxLat != -90 && rect.minLon != 80 && rect.maxLon != -180 && rect.minLon != rect.maxLon)
        {
            // note we put points on "sides" not just "corners" so we just shrink all 4 at once for now:
            // it should exclude all points!
            AssertEquals(0, s.Count(NewRectQuery(FIELD_NAME, MathUtils.NextUp(rect.minLat), MathUtils.NextDown(rect.maxLat), MathUtils.NextUp(rect.minLon), MathUtils.NextDown(rect.maxLon))));
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Run a few iterations with just 10 docs, hopefully easy to debug
    /// </summary>
    public virtual void TestRandomDistance()
    {
        int numIters = AtLeast(1);
        for (int iters = 0; iters < numIters; iters++)
        {
            DoRandomDistanceTest(10, 100);
        }
    }

    /// <summary>
    /// Runs with thousands of docs
    /// </summary>
    [Nightly]
    public virtual void TestRandomDistanceHuge()
    {
        for (int iters = 0; iters < 10; iters++)
        {
            DoRandomDistanceTest(2000, 100);
        }
    }

    private void DoRandomDistanceTest(int numDocs, int numQueries)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        int pointsInLeaf = 2 + Random().NextInt(4);
        Codec @in = TestUtil.GetDefaultCodec();
        iwc.SetCodec(new AnonymousFilterCodec(@in.GetName(), @in, pointsInLeaf));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        for (int i = 0; i < numDocs; i++)
        {
            double latRaw = NextLatitude();
            double lonRaw = NextLongitude();
            // pre-normalize up front, so we can just use quantized value for testing and do simple exact
            // comparisons
            double lat = QuantizeLat(latRaw);
            double lon = QuantizeLon(lonRaw);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            AddPointToDoc("field", doc, lat, lon);
            doc.Add(new StoredField("lat", lat));
            doc.Add(new StoredField("lon", lon));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        StoredFields storedFields = reader.StoredFields();
        for (int i = 0; i < numQueries; i++)
        {
            double lat = NextLatitude();
            double lon = NextLongitude();
            double radius = 50000000D * Random().NextDouble();
            System.BitSet expected = new System.BitSet();
            for (int doc = 0; doc < reader.MaxDoc(); doc++)
            {
                double docLatitude = storedFields.Document(doc).GetField("lat").NumericValue().DoubleValue();
                double docLongitude = storedFields.Document(doc).GetField("lon").NumericValue().DoubleValue();
                double distance = SloppyMath.HaversinMeters(lat, lon, docLatitude, docLongitude);
                if (distance <= radius)
                {
                    expected.Set(doc);
                }
            }

            TopDocs topDocs = searcher.Search(NewDistanceQuery("field", lat, lon, radius), reader.MaxDoc(), Sort.INDEXORDER);
            System.BitSet actual = new System.BitSet();
            foreach (ScoreDoc doc in topDocs.scoreDocs)
            {
                actual.Set(doc.doc);
            }

            try
            {
                AssertEquals(expected, actual);
            }
            catch (InvalidOperationException e)
            {
                DummySystem.@out.Println("center: (" + lat + "," + lon + "), radius=" + radius);
                for (int doc = 0; doc < reader.MaxDoc(); doc++)
                {
                    double docLatitude = storedFields.Document(doc).GetField("lat").NumericValue().DoubleValue();
                    double docLongitude = storedFields.Document(doc).GetField("lon").NumericValue().DoubleValue();
                    double distance = SloppyMath.HaversinMeters(lat, lon, docLatitude, docLongitude);
                    DummySystem.@out.Println("" + doc + ": (" + docLatitude + "," + docLongitude + "), distance=" + distance);
                }

                throw;
            }
        }

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousPointsFormat : PointsFormat
    {
        private int pointsInLeaf;

        public AnonymousPointsFormat(int pointsInLeaf)
        {
            this.pointsInLeaf = pointsInLeaf;
        }

        public override PointsWriter FieldsWriter(SegmentWriteState writeState)
        {
            return new Lucene90PointsWriter(writeState, pointsInLeaf, BKDWriter.DEFAULT_MAX_MB_SORT_IN_HEAP);
        }

        public override PointsReader FieldsReader(SegmentReadState readState)
        {
            return new Lucene90PointsReader(readState);
        }
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        private readonly int pointsInLeaf;

        public AnonymousFilterCodec(string name, Codec @delegate, int pointsInLeaf) : base(name, @delegate)
        {
            this.pointsInLeaf = pointsInLeaf;
        }

        public override PointsFormat PointsFormat()
        {
            return new AnonymousPointsFormat(pointsInLeaf);
        }
    }

    public virtual void TestEquals()
    {
        Query q1, q2;
        Rectangle rect = NextBox();
        q1 = NewRectQuery("field", rect.minLat, rect.maxLat, rect.minLon, rect.maxLon);
        q2 = NewRectQuery("field", rect.minLat, rect.maxLat, rect.minLon, rect.maxLon);
        AssertEquals(q1, q2);
        // for "impossible" ranges LatLonPoint.newBoxQuery will return MatchNoDocsQuery
        // changing the field is unrelated to that.
        if (q1 is MatchNoDocsQuery == false)
        {
            AssertFalse(q1.Equals(NewRectQuery("field2", rect.minLat, rect.maxLat, rect.minLon, rect.maxLon)));
        }

        double lat = NextLatitude();
        double lon = NextLongitude();
        q1 = NewDistanceQuery("field", lat, lon, 10000.0);
        q2 = NewDistanceQuery("field", lat, lon, 10000.0);
        AssertEquals(q1, q2);
        AssertFalse(q1.Equals(NewDistanceQuery("field2", lat, lon, 10000.0)));
        double[] lats = new double[5];
        double[] lons = new double[5];
        lats[0] = rect.minLat;
        lons[0] = rect.minLon;
        lats[1] = rect.maxLat;
        lons[1] = rect.minLon;
        lats[2] = rect.maxLat;
        lons[2] = rect.maxLon;
        lats[3] = rect.minLat;
        lons[3] = rect.maxLon;
        lats[4] = rect.minLat;
        lons[4] = rect.minLon;
        q1 = NewPolygonQuery("field", new Polygon(lats, lons));
        q2 = NewPolygonQuery("field", new Polygon(lats, lons));
        AssertEquals(q1, q2);
        AssertFalse(q1.Equals(NewPolygonQuery("field2", new Polygon(lats, lons))));
    }

    /// <summary>
    /// return topdocs over a small set of points in field "point"
    /// </summary>
    private TopDocs SearchSmallSet(Query query, int size)
    {
        // this is a simple systematic test, indexing these points
        // TODO: fragile: does not understand quantization in any way yet uses extremely high precision!
        double[][] pts = new double[][]
        {
            new[]
            {
                32.763420,
                -96.774
            },
            new[]
            {
                32.7559529921407,
                -96.7759895324707
            },
            new[]
            {
                32.77866942010977,
                -96.77701950073242
            },
            new[]
            {
                32.7756745755423,
                -96.7706036567688
            },
            new[]
            {
                27.703618681345585,
                -139.73458170890808
            },
            new[]
            {
                32.94823588839368,
                -96.4538113027811
            },
            new[]
            {
                33.06047141970814,
                -96.65084838867188
            },
            new[]
            {
                32.778650,
                -96.7772
            },
            new[]
            {
                -88.56029371730983,
                -177.23537676036358
            },
            new[]
            {
                33.541429799076354,
                -26.779373834241003
            },
            new[]
            {
                26.774024500421728,
                -77.35379276106497
            },
            new[]
            {
                -90.0,
                -14.796283808944777
            },
            new[]
            {
                32.94823588839368,
                -178.8538113027811
            },
            new[]
            {
                32.94823588839368,
                178.8538113027811
            },
            new[]
            {
                40.720611,
                -73.998776
            },
            new[]
            {
                -44.5,
                -179.5
            }
        };
        Lucene.Store.Directory directory = NewDirectory();
        // TODO: must these simple tests really rely on docid order?
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 100, 1000));
        iwc.SetMergePolicy(NewLogMergePolicy());
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, iwc);
        foreach (double[] p in pts)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            AddPointToDoc("point", doc, p[0], p[1]);
            writer.AddDocument(doc);
        }

        // add explicit multi-valued docs
        for (int i = 0; i < pts.Length; i += 2)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            AddPointToDoc("point", doc, pts[i][0], pts[i][1]);
            AddPointToDoc("point", doc, pts[i + 1][0], pts[i + 1][1]);
            writer.AddDocument(doc);
        }

        // index random string documents
        for (int i = 0; i < Random().NextInt(10); ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("string", Convert.ToString(i), Field.Store.NO));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        TopDocs topDocs = searcher.Search(query, size);
        reader.Dispose();
        directory.Dispose();
        return topDocs;
    }

    public virtual void TestSmallSetRect()
    {
        TopDocs td = SearchSmallSet(NewRectQuery("point", 32.778, 32.779, -96.778, -96.777), 5);
        AssertEquals(4, td.totalHits.value);
    }

    public virtual void TestSmallSetDateline()
    {
        TopDocs td = SearchSmallSet(NewRectQuery("point", -45.0, -44.0, 179.0, -179.0), 20);
        AssertEquals(2, td.totalHits.value);
    }

    public virtual void TestSmallSetMultiValued()
    {
        TopDocs td = SearchSmallSet(NewRectQuery("point", 32.755, 32.776, -96.454, -96.770), 20);
        // 3 single valued docs + 2 multi-valued docs
        AssertEquals(5, td.totalHits.value);
    }

    public virtual void TestSmallSetWholeMap()
    {
        TopDocs td = SearchSmallSet(NewRectQuery("point", GeoUtils.MIN_LAT_INCL, GeoUtils.MAX_LAT_INCL, GeoUtils.MIN_LON_INCL, GeoUtils.MAX_LON_INCL), 20);
        AssertEquals(24, td.totalHits.value);
    }

    public virtual void TestSmallSetPoly()
    {
        TopDocs td = SearchSmallSet(NewPolygonQuery("point", new Polygon(new double[] { 33.073130, 32.9942669, 32.938386, 33.0374494, 33.1369762, 33.1162747, 33.073130, 33.073130 }, new double[] { -96.7682647, -96.8280029, -96.6288757, -96.4929199, -96.6041564, -96.7449188, -96.76826477, -96.7682647 })), 5);
        AssertEquals(2, td.totalHits.value);
    }

    public virtual void TestSmallSetPolyWholeMap()
    {
        TopDocs td = SearchSmallSet(NewPolygonQuery("point", new Polygon(new double[] { GeoUtils.MIN_LAT_INCL, GeoUtils.MAX_LAT_INCL, GeoUtils.MAX_LAT_INCL, GeoUtils.MIN_LAT_INCL, GeoUtils.MIN_LAT_INCL }, new double[] { GeoUtils.MIN_LON_INCL, GeoUtils.MIN_LON_INCL, GeoUtils.MAX_LON_INCL, GeoUtils.MAX_LON_INCL, GeoUtils.MIN_LON_INCL })), 20);
        AssertEquals("testWholeMap failed", 24, td.totalHits.value);
    }

    public virtual void TestSmallSetDistance()
    {
        TopDocs td = SearchSmallSet(NewDistanceQuery("point", 32.94823588839368, -96.4538113027811, 6000), 20);
        AssertEquals(2, td.totalHits.value);
    }

    public virtual void TestSmallSetTinyDistance()
    {
        TopDocs td = SearchSmallSet(NewDistanceQuery("point", 40.720611, -73.998776, 1), 20);
        AssertEquals(2, td.totalHits.value);
    }

    /// <summary>
    /// see https://issues.apache.org/jira/browse/LUCENE-6905
    /// </summary>
    public virtual void TestSmallSetDistanceNotEmpty()
    {
        TopDocs td = SearchSmallSet(NewDistanceQuery("point", -88.56029371730983, -177.23537676036358, 7757.999232959935), 20);
        AssertEquals(2, td.totalHits.value);
    }

    /// <summary>
    /// Explicitly large
    /// </summary>
    public virtual void TestSmallSetHugeDistance()
    {
        TopDocs td = SearchSmallSet(NewDistanceQuery("point", 32.94823588839368, -96.4538113027811, 6000000), 20);
        AssertEquals(16, td.totalHits.value);
    }

    public virtual void TestSmallSetDistanceDateline()
    {
        TopDocs td = SearchSmallSet(NewDistanceQuery("point", 32.94823588839368, -179.9538113027811, 120000), 20);
        AssertEquals(3, td.totalHits.value);
    }

    public virtual void TestNarrowPolygonCloseToNorthPole()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        // index point closes to Lat 90
        Lucene.Document.Document doc = new Lucene.Document.Document();
        int @base = int.MaxValue;
        AddPointToDoc(FIELD_NAME, doc, GeoEncodingUtils.DecodeLatitude(@base - 2), GeoEncodingUtils.DecodeLongitude(@base - 2));
        w.AddDocument(doc);
        w.Flush();
        // query testing
        IndexReader reader = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(reader);
        double minLat = GeoEncodingUtils.DecodeLatitude(@base - 3);
        double maxLat = GeoEncodingUtils.DecodeLatitude(@base);
        double minLon = GeoEncodingUtils.DecodeLongitude(@base - 3);
        double maxLon = GeoEncodingUtils.DecodeLongitude(@base);
        Query query = NewPolygonQuery(FIELD_NAME, new Polygon(new double[] { minLat, minLat, maxLat, maxLat, minLat }, new double[] { minLon, maxLon, maxLon, minLon, minLon }));
        AssertEquals(1, s.Count(query));
        IOUtils.Dispose(w, reader, dir);
    }
}