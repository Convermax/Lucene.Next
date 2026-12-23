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
public abstract class BaseXYPointTestCase : LuceneTestCase
{
    protected static readonly string FIELD_NAME = "point";
    protected virtual float NextX()
    {
        return ShapeTestUtil.NextFloat(Random());
    }

    protected virtual float NextY()
    {
        return ShapeTestUtil.NextFloat(Random());
    }

    protected virtual XYRectangle NextBox()
    {
        return ShapeTestUtil.NextBox(Random());
    }

    protected virtual XYPolygon NextPolygon()
    {
        return ShapeTestUtil.NextPolygon();
    }

    protected virtual XYGeometry[] NextGeometry()
    {
        int len = Random().NextInt(4) + 1;
        XYGeometry[] geometries = new XYGeometry[len];
        for (int i = 0; i < len; i++)
        {
            switch (Random().NextInt(3))
            {
                case 0:
                    geometries[i] = new XYPoint(NextX(), NextY());
                    break;
                case 1:
                    geometries[i] = NextBox();
                    break;
                default:
                    geometries[i] = NextPolygon();
                    break;
            }
        }

        return geometries;
    }

    /// <summary>
    /// Valid values that should not cause exception
    /// </summary>
    public virtual void TestIndexExtremeValues()
    {
        Lucene.Document.Document document = new Lucene.Document.Document();
        AddPointToDoc("foo", document, float.MaxValue, float.MaxValue);
        AddPointToDoc("foo", document, float.MaxValue, -float.MaxValue);
        AddPointToDoc("foo", document, -float.MaxValue, float.MaxValue);
        AddPointToDoc("foo", document, -float.MaxValue, -float.MaxValue);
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
            AddPointToDoc("foo", document, float.NaN, 50.0F);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, 50.0F, float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value"));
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
            AddPointToDoc("foo", document, float.PositiveInfinity, 0.0F);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, float.NegativeInfinity, 0.0F);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, 0.0F, float.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AddPointToDoc("foo", document, 0.0F, float.NegativeInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid value"));
    }

    /// <summary>
    /// Add a single point and search for it in a box
    /// </summary>
    public virtual void TestBoxBasics()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a doc with a point
        Lucene.Document.Document document = new Lucene.Document.Document();
        AddPointToDoc("field", document, 18.313694F, -65.227444F);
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

    // box should not accept invalid x/y
    public virtual void TestBoxInvalidCoordinates()
    {
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            NewRectQuery("field", float.NaN, float.NaN, float.NaN, float.NaN);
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
        AddPointToDoc("field", document, 18.313694F, -65.227444F);
        writer.AddDocument(document);
        // search within 50km and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(1, searcher.Count(NewDistanceQuery("field", 18, -65, 20)));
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
    /// distance query should not accept invalid x/y as origin
    /// </summary>
    public virtual void TestDistanceIllegal()
    {
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            NewDistanceQuery("field", float.NaN, float.NaN, 120000);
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
        AssertTrue(expected.GetMessage().Contains("radius"));
    }

    /// <summary>
    /// NaN distance queries are not allowed
    /// </summary>
    public virtual void TestDistanceNaN()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NewDistanceQuery("field", 18, 19, float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("radius"));
        AssertTrue(expected.GetMessage().Contains("NaN"));
    }

    /// <summary>
    /// Inf distance queries are not allowed
    /// </summary>
    public virtual void TestDistanceInf()
    {
        ArgumentException expected;
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NewDistanceQuery("field", 18, 19, float.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("radius"));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("finite"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NewDistanceQuery("field", 18, 19, float.NegativeInfinity);
        }));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("radius"));
        AssertTrue(expected.GetMessage(), expected.GetMessage().Contains("bigger than 0"));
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
        AddPointToDoc("field", document, 18.313694F, -65.227444F);
        writer.AddDocument(document);
        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(1, searcher.Count(NewPolygonQuery("field", new XYPolygon(new float[] { 18, 18, 19, 19, 18 }, new float[] { -66, -65, -65, -66, -66 }))));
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
        AddPointToDoc("field", document, 18.313694F, -65.227444F);
        writer.AddDocument(document);
        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        XYPolygon inner = new XYPolygon(new float[] { 18.5F, 18.5F, 18.7F, 18.7F, 18.5F }, new float[] { -65.7F, -65.4F, -65.4F, -65.7F, -65.7F });
        XYPolygon outer = new XYPolygon(new float[] { 18, 18, 19, 19, 18 }, new float[] { -66, -65, -65, -66, -66 }, inner);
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
        AddPointToDoc("field", document, 18.313694F, -65.227444F);
        writer.AddDocument(document);
        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        XYPolygon inner = new XYPolygon(new float[] { 18.2F, 18.2F, 18.4F, 18.4F, 18.2F }, new float[] { -65.3F, -65.2F, -65.2F, -65.3F, -65.3F });
        XYPolygon outer = new XYPolygon(new float[] { 18, 18, 19, 19, 18 }, new float[] { -66, -65, -65, -66, -66 }, inner);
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
        AddPointToDoc("field", document, 18.313694F, -65.227444F);
        writer.AddDocument(document);
        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        XYPolygon a = new XYPolygon(new float[] { 28, 28, 29, 29, 28 }, new float[] { -56, -55, -55, -56, -56 });
        XYPolygon b = new XYPolygon(new float[] { 18, 18, 19, 19, 18 }, new float[] { -66, -65, -65, -66, -66 });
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
            NewPolygonQuery(null, new XYPolygon(new float[] { 18, 18, 19, 19, 18 }, new float[] { -66, -65, -65, -66, -66 }));
        }));
        AssertTrue(expected.GetMessage().Contains("field must not be null"));
    }

    // A particularly tricky adversary for BKD tree:
    public virtual void TestSamePointManyTimes()
    {
        int numPoints = AtLeast(1000);
        // Every doc has 2 points:
        float theX = NextX();
        float theY = NextY();
        float[] xs = new float[numPoints];
        DummyArrays.Fill(xs, theX);
        float[] ys = new float[numPoints];
        DummyArrays.Fill(ys, theY);
        Verify(xs, ys);
    }

    // A particularly tricky adversary for BKD tree:
    public virtual void TestLowCardinality()
    {
        int numPoints = AtLeast(1000);
        int cardinality = TestUtil.NextInt(Random(), 2, 20);
        float[] diffXs = new float[cardinality];
        float[] diffYs = new float[cardinality];
        for (int i = 0; i < cardinality; i++)
        {
            diffXs[i] = NextX();
            diffYs[i] = NextY();
        }

        float[] xs = new float[numPoints];
        float[] ys = new float[numPoints];
        for (int i = 0; i < numPoints; i++)
        {
            int index = Random().NextInt(cardinality);
            xs[i] = diffXs[index];
            ys[i] = diffYs[index];
        }

        Verify(xs, ys);
    }

    public virtual void TestAllYEqual()
    {
        int numPoints = AtLeast(1000);
        float y = NextY();
        float[] xs = new float[numPoints];
        float[] ys = new float[numPoints];
        bool haveRealDoc = false;
        for (int docID = 0; docID < numPoints; docID++)
        {
            int x = Random().NextInt(20);
            if (x == 17)
            {
                // Some docs don't have a point:
                ys[docID] = float.NaN;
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
                    if (float.IsNaN(ys[oldDocID]) == false)
                    {
                        break;
                    }
                }

                // Fully identical point:
                ys[docID] = xs[oldDocID];
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  doc=" + docID + " y=" + y + " x=" + xs[docID] + " (same x/y as doc=" + oldDocID + ")");
                }
            }
            else
            {
                xs[docID] = NextX();
                haveRealDoc = true;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  doc=" + docID + " y=" + y + " x=" + xs[docID]);
                }
            }

            ys[docID] = y;
        }

        Verify(xs, ys);
    }

    public virtual void TestAllXEqual()
    {
        int numPoints = AtLeast(1000);
        float theX = NextX();
        float[] xs = new float[numPoints];
        float[] ys = new float[numPoints];
        bool haveRealDoc = false;
        for (int docID = 0; docID < numPoints; docID++)
        {
            int x = Random().NextInt(20);
            if (x == 17)
            {
                // Some docs don't have a point:
                ys[docID] = float.NaN;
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
                    if (float.IsNaN(ys[oldDocID]) == false)
                    {
                        break;
                    }
                }

                // Fully identical point:
                ys[docID] = ys[oldDocID];
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  doc=" + docID + " y=" + ys[docID] + " x=" + theX + " (same X/y as doc=" + oldDocID + ")");
                }
            }
            else
            {
                ys[docID] = NextY();
                haveRealDoc = true;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  doc=" + docID + " y=" + ys[docID] + " x=" + theX);
                }
            }

            xs[docID] = theX;
        }

        Verify(xs, ys);
    }

    public virtual void TestMultiValued()
    {
        int numPoints = AtLeast(1000);
        // Every doc has 2 points:
        float[] xs = new float[2 * numPoints];
        float[] ys = new float[2 * numPoints];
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
            xs[2 * id] = NextX();
            ys[2 * id] = NextY();
            doc.Add(new StringField("id", "" + id, Field.Store.YES));
            AddPointToDoc(FIELD_NAME, doc, xs[2 * id], ys[2 * id]);
            xs[2 * id + 1] = NextX();
            ys[2 * id + 1] = NextY();
            AddPointToDoc(FIELD_NAME, doc, xs[2 * id + 1], ys[2 * id + 1]);
            if (VERBOSE)
            {
                DummySystem.@out.Println("id=" + id);
                DummySystem.@out.Println("  x=" + xs[2 * id] + " y=" + ys[2 * id]);
                DummySystem.@out.Println("  x=" + xs[2 * id + 1] + " y=" + ys[2 * id + 1]);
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
            XYRectangle rect = NextBox();
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter + " rect=" + rect);
            }

            Query query = NewRectQuery(FIELD_NAME, rect.minX, rect.maxX, rect.minY, rect.maxY);
            FixedBitSet hits = SearchIndex(s, query, r.MaxDoc());
            bool fail = false;
            StoredFields storedFields = s.StoredFields();
            for (int docID = 0; docID < ys.Length / 2; docID++)
            {
                float yDoc1 = ys[2 * docID];
                float xDoc1 = xs[2 * docID];
                float yDoc2 = ys[2 * docID + 1];
                float xDoc2 = xs[2 * docID + 1];
                bool result1 = RectContainsPoint(rect, xDoc1, yDoc1);
                bool result2 = RectContainsPoint(rect, xDoc2, yDoc2);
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
                    DummySystem.@out.Println("  x=" + xDoc1 + " y=" + yDoc1 + "\n  x=" + xDoc2 + " y=" + yDoc2);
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

        float[] xs = new float[numPoints];
        float[] ys = new float[numPoints];
        bool haveRealDoc = false;
        for (int id = 0; id < numPoints; id++)
        {
            int x = Random().NextInt(20);
            if (x == 17)
            {
                // Some docs don't have a point:
                ys[id] = float.NaN;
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
                    if (float.IsNaN(ys[oldID]) == false)
                    {
                        break;
                    }
                }

                if (x == 0)
                {
                    // Identical x to old point
                    ys[id] = ys[oldID];
                    xs[id] = NextX();
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  id=" + id + " x=" + xs[id] + " y=" + ys[id] + " (same x as doc=" + oldID + ")");
                    }
                }
                else if (x == 1)
                {
                    // Identical y to old point
                    ys[id] = NextY();
                    xs[id] = xs[oldID];
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  id=" + id + " x=" + xs[id] + " y=" + ys[id] + " (same y as doc=" + oldID + ")");
                    }
                }
                else
                {
                    if (Asserts.Enabled && !(x == 2))
                        throw new InvalidOperationException("x==2");
                    // Fully identical point:
                    xs[id] = xs[oldID];
                    ys[id] = ys[oldID];
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  id=" + id + " x=" + xs[id] + " y=" + ys[id] + " (same X/y as doc=" + oldID + ")");
                    }
                }
            }
            else
            {
                xs[id] = NextX();
                ys[id] = NextY();
                haveRealDoc = true;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  id=" + id + " x=" + xs[id] + " y=" + ys[id]);
                }
            }
        }

        Verify(xs, ys);
    }

    protected abstract void AddPointToDoc(string field, Lucene.Document.Document doc, float x, float y);
    protected abstract Query NewRectQuery(string field, float minX, float maxX, float minY, float maxY);
    protected abstract Query NewDistanceQuery(string field, float centerX, float centerY, float radius);
    protected abstract Query NewPolygonQuery(string field, params XYPolygon[] polygon);
    protected abstract Query NewGeometryQuery(string field, params XYGeometry[] geometries);
    internal static bool RectContainsPoint(XYRectangle rect, double x, double y)
    {
        if (y < rect.minY || y > rect.maxY)
        {
            return false;
        }

        return x >= rect.minX && x <= rect.maxX;
    }

    internal static double CartesianDistance(double x1, double y1, double x2, double y2)
    {
        double diffX = x1 - x2;
        double diffY = y1 - y2;
        return Math.Sqrt(diffX * diffX + diffY * diffY);
    }

    private void Verify(float[] xs, float[] ys)
    {
        // NaN means missing for the doc!!!!!
        VerifyRandomRectangles(xs, ys);
        VerifyRandomDistances(xs, ys);
        VerifyRandomPolygons(xs, ys);
        VerifyRandomGeometries(xs, ys);
    }

    protected virtual void VerifyRandomRectangles(float[] xs, float[] ys)
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        // Else we can get O(N^2) merging:
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < xs.Length / 100)
        {
            iwc.SetMaxBufferedDocs(xs.Length / 100);
        }

        Lucene.Store.Directory dir;
        if (xs.Length > 100000)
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
        IndexPoints(xs, ys, deleted, w);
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

            XYRectangle rect = NextBox();
            Query query = NewRectQuery(FIELD_NAME, rect.minX, rect.maxX, rect.minY, rect.maxY);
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
                else if (float.IsNaN(xs[id]) || float.IsNaN(ys[id]))
                {
                    expected = false;
                }
                else
                {
                    expected = RectContainsPoint(rect, xs[id], ys[id]);
                }

                if (hits[docID] != expected)
                {
                    BuildError(docID, expected, id, xs, ys, query, liveDocs, ((b) => b.Append("  rect=").Append(rect)));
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

    protected virtual void VerifyRandomDistances(float[] xs, float[] ys)
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        // Else we can get O(N^2) merging:
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < xs.Length / 100)
        {
            iwc.SetMaxBufferedDocs(xs.Length / 100);
        }

        Lucene.Store.Directory dir;
        if (xs.Length > 100000)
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
        IndexPoints(xs, ys, deleted, w);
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
            float centerX = NextX();
            float centerY = NextY();
            float radius = 0F;
            while (radius == 0F)
            {
                // So the query can cover at most 50% of the cartesian space:
                radius = Random().NextFloat() * float.MaxValue / 2;
            }

            if (VERBOSE)
            {
                DecimalFormat df = new DecimalFormat("#,###.00", DecimalFormatSymbols.GetInstance(Locale.ENGLISH));
                DummySystem.@out.Println("  radius = " + df.Format(radius));
            }

            Query query = NewDistanceQuery(FIELD_NAME, centerX, centerY, radius);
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
                else if (float.IsNaN(xs[id]) || float.IsNaN(ys[id]))
                {
                    expected = false;
                }
                else
                {
                    expected = CartesianDistance(centerX, centerY, xs[id], ys[id]) <= radius;
                }

                if (hits[docID] != expected)
                {
                    float finalRadius = radius;
                    Action<StringBuilder> explain = ((b) =>
                    {
                        if (double.IsNaN(xs[id]) == false)
                        {
                            double distance = CartesianDistance(centerX, centerY, xs[id], ys[id]);
                            b.Append("  centerX=").Append(centerX).Append(" centerY=").Append(centerY).Append(" distance=").Append(distance).Append(" vs radius=").Append(finalRadius);
                        }
                    });
                    BuildError(docID, expected, id, xs, ys, query, liveDocs, explain);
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

    protected virtual void VerifyRandomPolygons(float[] xs, float[] ys)
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        // Else we can get O(N^2) merging:
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < xs.Length / 100)
        {
            iwc.SetMaxBufferedDocs(xs.Length / 100);
        }

        Lucene.Store.Directory dir;
        if (xs.Length > 100000)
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
        IndexPoints(xs, ys, deleted, w);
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
            XYPolygon polygon = NextPolygon();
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
                else if (float.IsNaN(xs[id]) || float.IsNaN(ys[id]))
                {
                    expected = false;
                }
                else
                {
                    expected = ShapeTestUtil.ContainsSlowly(polygon, xs[id], ys[id]);
                }

                if (hits[docID] != expected)
                {
                    BuildError(docID, expected, id, xs, ys, query, liveDocs, ((b) => b.Append("  polygon=").Append(polygon)));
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

    protected virtual void VerifyRandomGeometries(float[] xs, float[] ys)
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        // Else we can get O(N^2) merging:
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < xs.Length / 100)
        {
            iwc.SetMaxBufferedDocs(xs.Length / 100);
        }

        Lucene.Store.Directory dir;
        if (xs.Length > 100000)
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
        IndexPoints(xs, ys, deleted, w);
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

            // geometries
            XYGeometry[] geometries = NextGeometry();
            Query query = NewGeometryQuery(FIELD_NAME, geometries);
            Component2D component2D = XYGeometry.Create(geometries);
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
                else if (float.IsNaN(xs[id]) || float.IsNaN(ys[id]))
                {
                    expected = false;
                }
                else
                {
                    expected = component2D.Contains(xs[id], ys[id]);
                }

                if (hits[docID] != expected)
                {
                    BuildError(docID, expected, id, xs, ys, query, liveDocs, ((b) => b.Append("  geometry=").Append(DummyArrays.ToString(geometries))));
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

    private void IndexPoints(float[] xs, float[] ys, HashSet<int> deleted, Lucene.Index.IndexWriter w)
    {
        for (int id = 0; id < xs.Length; id++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "" + id, Field.Store.NO));
            doc.Add(new NumericDocValuesField("id", id));
            if (float.IsNaN(xs[id]) == false && float.IsNaN(ys[id]) == false)
            {
                AddPointToDoc(FIELD_NAME, doc, xs[id], ys[id]);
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

    private void BuildError(int docID, bool expected, int id, float[] xs, float[] ys, Query query, Bits liveDocs, Action<StringBuilder> explain)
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
        b.Append("  x=").Append(xs[id]).Append(" y=").Append(ys[id]).Append("\n");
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
        XYRectangle rect = ShapeTestUtil.NextBox(Random());
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        for (int i = 0; i < 3; i++)
        {
            float y;
            if (i == 0)
            {
                y = rect.minY;
            }
            else if (i == 1)
            {
                y = (float)((((double)(rect.minY) + rect.maxY) / 2.0));
            }
            else
            {
                y = rect.maxY;
            }

            for (int j = 0; j < 3; j++)
            {
                float x;
                if (j == 0)
                {
                    x = rect.minX;
                }
                else if (j == 1)
                {
                    if (i == 1)
                    {
                        continue;
                    }

                    x = (float)((((double)(rect.minX) + rect.maxX) / 2.0));
                }
                else
                {
                    x = rect.maxX;
                }

                Lucene.Document.Document doc = new Lucene.Document.Document();
                AddPointToDoc(FIELD_NAME, doc, x, y);
                w.AddDocument(doc);
            }
        }

        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r, false);
        // exact edge cases
        AssertEquals(8, s.Count(NewRectQuery(FIELD_NAME, rect.minX, rect.maxX, rect.minY, rect.maxY)));
        // expand 1 ulp in each direction if possible and test a slightly larger box!
        if (rect.minX != -float.MaxValue)
        {
            AssertEquals(8, s.Count(NewRectQuery(FIELD_NAME, MathUtils.NextDown(rect.minX), rect.maxX, rect.minY, rect.maxY)));
        }

        if (rect.maxX != float.MaxValue)
        {
            AssertEquals(8, s.Count(NewRectQuery(FIELD_NAME, rect.minX, MathUtils.NextUp(rect.maxX), rect.minY, rect.maxY)));
        }

        if (rect.minY != -float.MaxValue)
        {
            AssertEquals(8, s.Count(NewRectQuery(FIELD_NAME, rect.minX, rect.maxX, MathUtils.NextDown(rect.minY), rect.maxY)));
        }

        if (rect.maxY != float.MaxValue)
        {
            AssertEquals(8, s.Count(NewRectQuery(FIELD_NAME, rect.minX, rect.maxX, rect.minY, MathUtils.NextUp(rect.maxY))));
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
            float x = NextX();
            float y = NextY();
            Lucene.Document.Document doc = new Lucene.Document.Document();
            AddPointToDoc("field", doc, x, y);
            doc.Add(new StoredField("x", x));
            doc.Add(new StoredField("y", y));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        StoredFields storedFields = reader.StoredFields();
        for (int i = 0; i < numQueries; i++)
        {
            XYCircle circle = ShapeTestUtil.NextCircle();
            float x = circle.GetX();
            float y = circle.GetY();
            float radius = circle.GetRadius();
            System.BitSet expected = new System.BitSet();
            for (int doc = 0; doc < reader.MaxDoc(); doc++)
            {
                float docX = storedFields.Document(doc).GetField("x").NumericValue().FloatValue();
                float docY = storedFields.Document(doc).GetField("y").NumericValue().FloatValue();
                double distance = CartesianDistance(x, y, docX, docY);
                if (distance <= radius)
                {
                    expected.Set(doc);
                }
            }

            TopDocs topDocs = searcher.Search(NewDistanceQuery("field", x, y, radius), reader.MaxDoc(), Sort.INDEXORDER);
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
                DummySystem.@out.Println("center: (" + x + "," + y + "), radius=" + radius);
                for (int doc = 0; doc < reader.MaxDoc(); doc++)
                {
                    float docX = storedFields.Document(doc).GetField("x").NumericValue().FloatValue();
                    float docY = storedFields.Document(doc).GetField("y").NumericValue().FloatValue();
                    double distance = CartesianDistance(x, y, docX, docY);
                    DummySystem.@out.Println(doc + ": (" + x + "," + y + "), distance=" + distance);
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
        private int pointsInLeaf;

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
        XYRectangle rect = NextBox();
        q1 = NewRectQuery("field", rect.minX, rect.maxX, rect.minY, rect.maxY);
        q2 = NewRectQuery("field", rect.minX, rect.maxX, rect.minY, rect.maxY);
        AssertEquals(q1, q2);
        float x = NextX();
        float y = NextY();
        q1 = NewDistanceQuery("field", x, y, 10000.0F);
        q2 = NewDistanceQuery("field", x, y, 10000.0F);
        AssertEquals(q1, q2);
        AssertFalse(q1.Equals(NewDistanceQuery("field2", x, y, 10000.0F)));
        float[] xs = new float[5];
        float[] ys = new float[5];
        xs[0] = rect.minX;
        ys[0] = rect.minY;
        xs[1] = rect.maxX;
        ys[1] = rect.minY;
        xs[2] = rect.maxX;
        ys[2] = rect.maxY;
        xs[3] = rect.minX;
        ys[3] = rect.maxY;
        xs[4] = rect.minX;
        ys[4] = rect.minY;
        q1 = NewPolygonQuery("field", new XYPolygon(xs, ys));
        q2 = NewPolygonQuery("field", new XYPolygon(xs, ys));
        AssertEquals(q1, q2);
        AssertFalse(q1.Equals(NewPolygonQuery("field2", new XYPolygon(xs, ys))));
    }

    /// <summary>
    /// return topdocs over a small set of points in field "point"
    /// </summary>
    private TopDocs SearchSmallSet(Query query, int size)
    {
        // this is a simple systematic test, indexing these points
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
            AddPointToDoc("point", doc, (float)(p[0]), (float)(p[1]));
            writer.AddDocument(doc);
        }

        // add explicit multi-valued docs
        for (int i = 0; i < pts.Length; i += 2)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            AddPointToDoc("point", doc, (float)(pts[i][0]), (float)(pts[i][1]));
            AddPointToDoc("point", doc, (float)(pts[i + 1][0]), (float)(pts[i + 1][1]));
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
        TopDocs td = SearchSmallSet(NewRectQuery("point", 32.778F, 32.779F, -96.778F, -96.777F), 5);
        AssertEquals(4, td.totalHits.value);
    }

    public virtual void TestSmallSetRect2()
    {
        TopDocs td = SearchSmallSet(NewRectQuery("point", -45.0F, -44.0F, -180.0F, 180.0F), 20);
        AssertEquals(2, td.totalHits.value);
    }

    public virtual void TestSmallSetMultiValued()
    {
        TopDocs td = SearchSmallSet(NewRectQuery("point", 32.755F, 32.776F, -180F, 180.770F), 20);
        // 3 single valued docs + 2 multi-valued docs
        AssertEquals(5, td.totalHits.value);
    }

    public virtual void TestSmallSetWholeSpace()
    {
        TopDocs td = SearchSmallSet(NewRectQuery("point", -float.MaxValue, float.MaxValue, -float.MaxValue, float.MaxValue), 20);
        AssertEquals(24, td.totalHits.value);
    }

    public virtual void TestSmallSetPoly()
    {
        TopDocs td = SearchSmallSet(NewPolygonQuery("point", new XYPolygon(new float[] { 33.073130F, 32.9942669F, 32.938386F, 33.0374494F, 33.1369762F, 33.1162747F, 33.073130F, 33.073130F }, new float[] { -96.7682647F, -96.8280029F, -96.6288757F, -96.4929199F, -96.6041564F, -96.7449188F, -96.76826477F, -96.7682647F })), 5);
        AssertEquals(2, td.totalHits.value);
    }

    public virtual void TestSmallSetPolyWholeSpace()
    {
        TopDocs td = SearchSmallSet(NewPolygonQuery("point", new XYPolygon(new float[] { -float.MaxValue, float.MaxValue, float.MaxValue, -float.MaxValue, -float.MaxValue }, new float[] { -float.MaxValue, -float.MaxValue, float.MaxValue, float.MaxValue, -float.MaxValue })), 20);
        AssertEquals("testWholeMap failed", 24, td.totalHits.value);
    }

    public virtual void TestSmallSetDistance()
    {
        TopDocs td = SearchSmallSet(NewDistanceQuery("point", 32.94823588839368F, -96.4538113027811F, 6.0F), 20);
        AssertEquals(11, td.totalHits.value);
    }

    public virtual void TestSmallSetTinyDistance()
    {
        TopDocs td = SearchSmallSet(NewDistanceQuery("point", 40.720611F, -73.998776F, 0.1F), 20);
        AssertEquals(2, td.totalHits.value);
    }

    /// <summary>
    /// Explicitly large
    /// </summary>
    public virtual void TestSmallSetHugeDistance()
    {
        TopDocs td = SearchSmallSet(NewDistanceQuery("point", 32.948235F, -96.45381F, float.MaxValue), 20);
        AssertEquals(24, td.totalHits.value);
    }
}