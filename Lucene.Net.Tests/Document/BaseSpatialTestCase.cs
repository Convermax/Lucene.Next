using static Org.Apache.Lucene.Document.ShapeField;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Search;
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
public abstract class BaseSpatialTestCase : LuceneTestCase
{
    /// <summary>
    /// name of the LatLonShape indexed field
    /// </summary>
    protected static readonly string FIELD_NAME = "shape";
    public readonly Encoder ENCODER;
    public readonly Validator VALIDATOR;
    protected static readonly Org.Apache.Lucene.Document.ShapeField.QueryRelation[] POINT_LINE_RELATIONS = new[]
    {
        QueryRelation.INTERSECTS,
        QueryRelation.DISJOINT,
        QueryRelation.CONTAINS
    };
    public BaseSpatialTestCase()
    {
        ENCODER = GetEncoder();
        VALIDATOR = GetValidator();
    }

    // A particularly tricky adversary for BKD tree:
    public virtual void TestSameShapeManyTimes()
    {
        int numShapes = TEST_NIGHTLY ? AtLeast(50) : AtLeast(3);
        // Every doc has 2 points:
        object theShape = NextShape();
        object[] shapes = new object[numShapes];
        DummyArrays.Fill(shapes, theShape);
        Verify(shapes);
    }

    // Force low cardinality leaves
    public virtual void TestLowCardinalityShapeManyTimes()
    {
        int numShapes = AtLeast(20);
        int cardinality = TestUtil.NextInt(Random(), 2, 20);
        object[] diffShapes = new object[cardinality];
        for (int i = 0; i < cardinality; i++)
        {
            diffShapes[i] = NextShape();
        }

        object[] shapes = new object[numShapes];
        for (int i = 0; i < numShapes; i++)
        {
            shapes[i] = diffShapes[Random().NextInt(cardinality)];
        }

        Verify(shapes);
    }

    public virtual void TestRandomTiny()
    {
        // Make sure single-leaf-node case is OK:
        DoTestRandom(10);
    }

    public virtual void TestRandomMedium()
    {
        DoTestRandom(AtLeast(20));
    }

    public virtual void TestRandomBig()
    {
        DoTestRandom(20000);
    }

    protected virtual void DoTestRandom(int count)
    {
        int numShapes = AtLeast(count);
        if (VERBOSE)
        {
            System.@out.Println("TEST: number of " + GetShapeType() + " shapes=" + numShapes);
        }

        object[] shapes = new object[numShapes];
        for (int id = 0; id < numShapes; ++id)
        {
            int x = RandomIntBetween(0, 20);
            if (x == 17)
            {
                shapes[id] = null;
                if (VERBOSE)
                {
                    System.@out.Println("  id=" + id + " is missing");
                }
            }
            else
            {
                // create a new shape
                shapes[id] = NextShape();
            }
        }

        Verify(shapes);
    }

    protected abstract object GetShapeType();
    protected abstract object NextShape();
    protected abstract Encoder GetEncoder();
    /// <summary>
    /// creates the array of LatLonShape.Triangle values that are used to index the shape
    /// </summary>
    protected abstract Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string field, object shape);
    /// <summary>
    /// adds a shape to a provided document
    /// </summary>
    private void AddShapeToDoc(string field, Org.Apache.Lucene.Document.Document doc, object shape)
    {
        Org.Apache.Lucene.Document.Field[] fields = CreateIndexableFields(field, shape);
        foreach (Org.Apache.Lucene.Document.Field f in fields)
        {
            doc.Add(f);
        }
    }

    /// <summary>
    /// return a semi-random line used for queries *
    /// </summary>
    protected abstract object NextLine();
    protected abstract object NextPolygon();
    protected abstract object RandomQueryBox();
    protected abstract object[] NextPoints();
    protected abstract object NextCircle();
    protected abstract double RectMinX(object rect);
    protected abstract double RectMaxX(object rect);
    protected abstract double RectMinY(object rect);
    protected abstract double RectMaxY(object rect);
    protected abstract bool RectCrossesDateline(object rect);
    protected virtual Org.Apache.Lucene.Document.ShapeField.QueryRelation[] GetSupportedQueryRelations()
    {
        return QueryRelation.Values();
    }

    /// <summary>
    /// return a semi-random line used for queries
    /// 
    /// <p>note: shapes parameter may be used to ensure some queries intersect indexed shapes
    /// </summary>
    protected virtual object RandomQueryLine(params object[] shapes)
    {
        return NextLine();
    }

    protected virtual object RandomQueryPolygon()
    {
        return NextPolygon();
    }

    protected virtual object RandomQueryCircle()
    {
        return NextCircle();
    }

    /// <summary>
    /// factory method to create a new bounding box query
    /// </summary>
    protected abstract Query NewRectQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, double minX, double maxX, double minY, double maxY);
    /// <summary>
    /// factory method to create a new line query
    /// </summary>
    protected abstract Query NewLineQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] lines);
    /// <summary>
    /// factory method to create a new polygon query
    /// </summary>
    protected abstract Query NewPolygonQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] polygons);
    /// <summary>
    /// factory method to create a new point query
    /// </summary>
    protected abstract Query NewPointsQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] points);
    /// <summary>
    /// factory method to create a new distance query
    /// </summary>
    protected abstract Query NewDistanceQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, object circle);
    protected abstract Component2D ToLine2D(params object[] line);
    protected abstract Component2D ToPolygon2D(params object[] polygon);
    protected abstract Component2D ToPoint2D(params object[] points);
    protected abstract Component2D ToCircle2D(object circle);
    protected abstract Component2D ToRectangle2D(double minX, double maxX, double minY, double maxY);
    private void Verify(params object[] shapes)
    {
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < shapes.Length / 100)
        {
            iwc.SetMaxBufferedDocs(shapes.Length / 100);
        }

        Org.Apache.Lucene.Store.Directory dir;
        if (shapes.Length > 1000)
        {
            dir = NewFSDirectory(CreateTempDir(GetType().GetSimpleName()));
        }
        else
        {
            dir = NewDirectory();
        }

        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        // index random polygons
        IndexRandomShapes(w, shapes);
        // query testing
        IndexReader reader = DirectoryReader.Open(w);
        // test random bbox queries
        VerifyRandomQueries(reader, shapes);
        IOUtils.Dispose(w, reader, dir);
    }

    protected virtual void IndexRandomShapes(Org.Apache.Lucene.Index.IndexWriter w, params object[] shapes)
    {
        HashSet<int> deleted = new HashSet();
        for (int id = 0; id < shapes.Length; ++id)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "" + id, Field.Store.NO));
            doc.Add(new NumericDocValuesField("id", id));
            if (shapes[id] != null)
            {
                AddShapeToDoc(FIELD_NAME, doc, shapes[id]);
            }

            w.AddDocument(doc);
            if (id > 0 && Random().NextInt(100) == 42)
            {
                int idToDelete = Random().NextInt(id);
                w.DeleteDocuments(new Term("id", "" + idToDelete));
                deleted.Add(idToDelete);
                if (VERBOSE)
                {
                    System.@out.Println("   delete id=" + idToDelete);
                }
            }
        }

        if (RandomBoolean())
        {
            w.ForceMerge(1);
        }
    }

    protected virtual void VerifyRandomQueries(IndexReader reader, params object[] shapes)
    {
        // test random bbox queries
        VerifyRandomBBoxQueries(reader, shapes);
        // test random line queries
        VerifyRandomLineQueries(reader, shapes);
        // test random polygon queries
        VerifyRandomPolygonQueries(reader, shapes);
        // test random point queries
        VerifyRandomPointQueries(reader, shapes);
        // test random distance queries
        VerifyRandomDistanceQueries(reader, shapes);
    }

    /// <summary>
    /// test random generated bounding boxes
    /// </summary>
    protected virtual void VerifyRandomBBoxQueries(IndexReader reader, params object[] shapes)
    {
        IndexSearcher s = NewSearcher(reader);
        int iters = ScaledIterationCount(shapes.Length);
        Bits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter=" + (iter + 1) + " of " + iters + " s=" + s);
            }

            // BBox
            object rect = RandomQueryBox();
            Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), GetSupportedQueryRelations());
            Query query = NewRectQuery(FIELD_NAME, queryRelation, RectMinX(rect), RectMaxX(rect), RectMinY(rect), RectMaxY(rect));
            if (VERBOSE)
            {
                System.@out.Println("  query=" + query + ", relation=" + queryRelation);
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(reader, "id");
            for (int docID = 0; docID < maxDoc; ++docID)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)(docIDToID.LongValue());
                bool expected;
                double minX = RectMinX(rect);
                double maxX = RectMaxX(rect);
                double minY = RectMinY(rect);
                double maxY = RectMaxY(rect);
                if (liveDocs != null && liveDocs[docID] == false)
                {
                    // document is deleted
                    expected = false;
                }
                else if (shapes[id] == null)
                {
                    expected = false;
                }
                else
                {
                    if (queryRelation == QueryRelation.CONTAINS && RectCrossesDateline(rect))
                    {
                        // For contains we need to call the validator for each section.
                        // It is only expected if both sides are contained.
                        Component2D left = ToRectangle2D(minX, GeoUtils.MAX_LON_INCL, minY, maxY);
                        Component2D right = ToRectangle2D(GeoUtils.MIN_LON_INCL, maxX, minY, maxY);
                        expected = VALIDATOR.SetRelation(queryRelation).TestComponentQuery(left, shapes[id]) && VALIDATOR.SetRelation(queryRelation).TestComponentQuery(right, shapes[id]);
                    }
                    else
                    {
                        Component2D component2D = ToRectangle2D(minX, maxX, minY, maxY);
                        expected = VALIDATOR.SetRelation(queryRelation).TestComponentQuery(component2D, shapes[id]);
                    }
                }

                if (hits[docID] != expected)
                {
                    StringBuilder b = new StringBuilder();
                    if (expected)
                    {
                        b.Append("FAIL: id=" + id + " should match but did not\n");
                    }
                    else
                    {
                        b.Append("FAIL: id=" + id + " should not match but did\n");
                    }

                    b.Append("  relation=" + queryRelation + "\n");
                    b.Append("  query=" + query + " docID=" + docID + "\n");
                    if (shapes[id] is object[])
                    {
                        b.Append("  shape=" + DummyArrays.ToString((object[])(shapes[id])) + "\n");
                    }
                    else
                    {
                        b.Append("  shape=" + shapes[id] + "\n");
                    }

                    b.Append("  deleted?=" + (liveDocs != null && liveDocs[docID] == false));
                    b.Append("  rect=Rectangle(lat=" + ENCODER.QuantizeYCeil(RectMinY(rect)) + " TO " + ENCODER.QuantizeY(RectMaxY(rect)) + " lon=" + minX + " TO " + ENCODER.QuantizeX(RectMaxX(rect)) + ")\n");
                    if (true)
                    {
                        Fail("wrong hit (first of possibly more):\n\n" + b);
                    }
                    else
                    {
                        System.@out.Println(b.ToString());
                        fail = true;
                    }
                }
            }

            if (fail)
            {
                Fail("some hits were wrong");
            }
        }
    }

    /// <summary>
    /// test random generated lines
    /// </summary>
    protected virtual void VerifyRandomLineQueries(IndexReader reader, params object[] shapes)
    {
        IndexSearcher s = NewSearcher(reader);
        int iters = ScaledIterationCount(shapes.Length);
        Bits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter=" + (iter + 1) + " of " + iters + " s=" + s);
            }

            // line
            object queryLine = RandomQueryLine(shapes);
            Component2D queryLine2D = ToLine2D(queryLine);
            Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), POINT_LINE_RELATIONS);
            Query query = NewLineQuery(FIELD_NAME, queryRelation, queryLine);
            if (VERBOSE)
            {
                System.@out.Println("  query=" + query + ", relation=" + queryRelation);
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(reader, "id");
            for (int docID = 0; docID < maxDoc; ++docID)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)(docIDToID.LongValue());
                bool expected;
                if (liveDocs != null && liveDocs[docID] == false)
                {
                    // document is deleted
                    expected = false;
                }
                else if (shapes[id] == null)
                {
                    expected = false;
                }
                else
                {
                    expected = VALIDATOR.SetRelation(queryRelation).TestComponentQuery(queryLine2D, shapes[id]);
                }

                if (hits[docID] != expected)
                {
                    StringBuilder b = new StringBuilder();
                    if (expected)
                    {
                        b.Append("FAIL: id=" + id + " should match but did not\n");
                    }
                    else
                    {
                        b.Append("FAIL: id=" + id + " should not match but did\n");
                    }

                    b.Append("  relation=" + queryRelation + "\n");
                    b.Append("  query=" + query + " docID=" + docID + "\n");
                    if (shapes[id] is object[])
                    {
                        b.Append("  shape=" + DummyArrays.ToString((object[])(shapes[id])) + "\n");
                    }
                    else
                    {
                        b.Append("  shape=" + shapes[id] + "\n");
                    }

                    b.Append("  deleted?=" + (liveDocs != null && liveDocs[docID] == false));
                    b.Append("  queryPolygon=" + queryLine);
                    if (true)
                    {
                        Fail("wrong hit (first of possibly more):\n\n" + b);
                    }
                    else
                    {
                        System.@out.Println(b.ToString());
                        fail = true;
                    }
                }
            }

            if (fail)
            {
                Fail("some hits were wrong");
            }
        }
    }

    /// <summary>
    /// test random generated polygons
    /// </summary>
    protected virtual void VerifyRandomPolygonQueries(IndexReader reader, params object[] shapes)
    {
        IndexSearcher s = NewSearcher(reader);
        int iters = ScaledIterationCount(shapes.Length);
        Bits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter=" + (iter + 1) + " of " + iters + " s=" + s);
            }

            // Polygon
            object queryPolygon = RandomQueryPolygon();
            Component2D queryPoly2D = ToPolygon2D(queryPolygon);
            Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), QueryRelation.Values());
            Query query = NewPolygonQuery(FIELD_NAME, queryRelation, queryPolygon);
            if (VERBOSE)
            {
                System.@out.Println("  query=" + query + ", relation=" + queryRelation);
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(reader, "id");
            for (int docID = 0; docID < maxDoc; ++docID)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)(docIDToID.LongValue());
                bool expected;
                if (liveDocs != null && liveDocs[docID] == false)
                {
                    // document is deleted
                    expected = false;
                }
                else if (shapes[id] == null)
                {
                    expected = false;
                }
                else
                {
                    expected = VALIDATOR.SetRelation(queryRelation).TestComponentQuery(queryPoly2D, shapes[id]);
                }

                if (hits[docID] != expected)
                {
                    StringBuilder b = new StringBuilder();
                    if (expected)
                    {
                        b.Append("FAIL: id=" + id + " should match but did not\n");
                    }
                    else
                    {
                        b.Append("FAIL: id=" + id + " should not match but did\n");
                    }

                    b.Append("  relation=" + queryRelation + "\n");
                    b.Append("  query=" + query + " docID=" + docID + "\n");
                    if (shapes[id] is object[])
                    {
                        b.Append("  shape=" + DummyArrays.ToString((object[])(shapes[id])) + "\n");
                    }
                    else
                    {
                        b.Append("  shape=" + shapes[id] + "\n");
                    }

                    b.Append("  deleted?=" + (liveDocs != null && liveDocs[docID] == false));
                    b.Append("  queryPolygon=" + queryPolygon);
                    if (true)
                    {
                        Fail("wrong hit (first of possibly more):\n\n" + b);
                    }
                    else
                    {
                        System.@out.Println(b.ToString());
                        fail = true;
                    }
                }
            }

            if (fail)
            {
                Fail("some hits were wrong");
            }
        }
    }

    /// <summary>
    /// test random generated point queries
    /// </summary>
    protected virtual void VerifyRandomPointQueries(IndexReader reader, params object[] shapes)
    {
        IndexSearcher s = NewSearcher(reader);
        int iters = ScaledIterationCount(shapes.Length);
        Bits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter=" + (iter + 1) + " of " + iters + " s=" + s);
            }

            object[] queryPoints = NextPoints();
            Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), QueryRelation.Values());
            Component2D queryPoly2D;
            Query query;
            if (queryRelation == QueryRelation.CONTAINS)
            {
                queryPoly2D = ToPoint2D(queryPoints[0]);
                query = NewPointsQuery(FIELD_NAME, queryRelation, queryPoints[0]);
            }
            else
            {
                queryPoly2D = ToPoint2D(queryPoints);
                query = NewPointsQuery(FIELD_NAME, queryRelation, queryPoints);
            }

            if (VERBOSE)
            {
                System.@out.Println("  query=" + query + ", relation=" + queryRelation);
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(reader, "id");
            for (int docID = 0; docID < maxDoc; ++docID)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)(docIDToID.LongValue());
                bool expected;
                if (liveDocs != null && liveDocs[docID] == false)
                {
                    // document is deleted
                    expected = false;
                }
                else if (shapes[id] == null)
                {
                    expected = false;
                }
                else
                {
                    expected = VALIDATOR.SetRelation(queryRelation).TestComponentQuery(queryPoly2D, shapes[id]);
                }

                if (hits[docID] != expected)
                {
                    StringBuilder b = new StringBuilder();
                    if (expected)
                    {
                        b.Append("FAIL: id=" + id + " should match but did not\n");
                    }
                    else
                    {
                        b.Append("FAIL: id=" + id + " should not match but did\n");
                    }

                    b.Append("  relation=" + queryRelation + "\n");
                    b.Append("  query=" + query + " docID=" + docID + "\n");
                    if (shapes[id] is object[])
                    {
                        b.Append("  shape=" + DummyArrays.ToString((object[])(shapes[id])) + "\n");
                    }
                    else
                    {
                        b.Append("  shape=" + shapes[id] + "\n");
                    }

                    b.Append("  deleted?=" + (liveDocs != null && liveDocs[docID] == false));
                    b.Append("  rect=Points(" + DummyArrays.ToString(queryPoints) + ")\n");
                    if (true)
                    {
                        Fail("wrong hit (first of possibly more):\n\n" + b);
                    }
                    else
                    {
                        System.@out.Println(b.ToString());
                        fail = true;
                    }
                }
            }

            if (fail)
            {
                Fail("some hits were wrong");
            }
        }
    }

    /// <summary>
    /// test random generated circles
    /// </summary>
    protected virtual void VerifyRandomDistanceQueries(IndexReader reader, params object[] shapes)
    {
        IndexSearcher s = NewSearcher(reader);
        int iters = ScaledIterationCount(shapes.Length);
        Bits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter=" + (iter + 1) + " of " + iters + " s=" + s);
            }

            // Polygon
            object queryCircle = RandomQueryCircle();
            Component2D queryCircle2D = ToCircle2D(queryCircle);
            Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), QueryRelation.Values());
            Query query = NewDistanceQuery(FIELD_NAME, queryRelation, queryCircle);
            if (VERBOSE)
            {
                System.@out.Println("  query=" + query + ", relation=" + queryRelation);
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(reader, "id");
            for (int docID = 0; docID < maxDoc; ++docID)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)(docIDToID.LongValue());
                bool expected;
                if (liveDocs != null && liveDocs[docID] == false)
                {
                    // document is deleted
                    expected = false;
                }
                else if (shapes[id] == null)
                {
                    expected = false;
                }
                else
                {
                    expected = VALIDATOR.SetRelation(queryRelation).TestComponentQuery(queryCircle2D, shapes[id]);
                }

                if (hits[docID] != expected)
                {
                    StringBuilder b = new StringBuilder();
                    if (expected)
                    {
                        b.Append("FAIL: id=" + id + " should match but did not\n");
                    }
                    else
                    {
                        b.Append("FAIL: id=" + id + " should not match but did\n");
                    }

                    b.Append("  relation=" + queryRelation + "\n");
                    b.Append("  query=" + query + " docID=" + docID + "\n");
                    if (shapes[id] is object[])
                    {
                        b.Append("  shape=" + DummyArrays.ToString((object[])(shapes[id])) + "\n");
                    }
                    else
                    {
                        b.Append("  shape=" + shapes[id] + "\n");
                    }

                    b.Append("  deleted?=" + (liveDocs != null && liveDocs[docID] == false));
                    b.Append("  distanceQuery=" + queryCircle.ToString());
                    if (true)
                    {
                        Fail("wrong hit (first of possibly more):\n\n" + b);
                    }
                    else
                    {
                        System.@out.Println(b.ToString());
                        fail = true;
                    }
                }
            }

            if (fail)
            {
                Fail("some hits were wrong");
            }
        }
    }

    private FixedBitSet SearchIndex(IndexSearcher s, Query query, int maxDoc)
    {
        return s.Search(query, FixedBitSetCollector.CreateManager(maxDoc));
    }

    protected abstract Validator GetValidator();
    protected abstract class Encoder
    {
        internal abstract double DecodeX(int encoded);
        internal abstract double DecodeY(int encoded);
        internal abstract double QuantizeX(double raw);
        internal abstract double QuantizeXCeil(double raw);
        internal abstract double QuantizeY(double raw);
        internal abstract double QuantizeYCeil(double raw);
    }

    private int ScaledIterationCount(int shapes)
    {
        if (shapes < 500)
        {
            return AtLeast(50);
        }
        else if (shapes < 5000)
        {
            return AtLeast(25);
        }
        else if (shapes < 25000)
        {
            return AtLeast(5);
        }
        else
        {
            return AtLeast(2);
        }
    }

    /// <summary>
    /// validator class used to test query results against "ground truth"
    /// </summary>
    protected abstract class Validator
    {
        internal Encoder encoder;
        internal Validator(Encoder encoder)
        {
            this.encoder = encoder;
        }

        protected Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation = QueryRelation.INTERSECTS;
        public abstract bool TestComponentQuery(Component2D line2d, object shape);
        public virtual Validator SetRelation(Org.Apache.Lucene.Document.ShapeField.QueryRelation relation)
        {
            this.queryRelation = relation;
            return this;
        }

        public virtual bool TestComponentQuery(Component2D query, Org.Apache.Lucene.Document.Field[] fields)
        {
            ShapeField.DecodedTriangle decodedTriangle = new ShapeField.DecodedTriangle();
            foreach (Org.Apache.Lucene.Document.Field field in fields)
            {
                bool intersects;
                bool contains;
                ShapeField.DecodeTriangle(field.BinaryValue().bytes, decodedTriangle);
                switch (decodedTriangle.type)
                {
                    case POINT:
                    {
                        double y = encoder.DecodeY(decodedTriangle.aY);
                        double x = encoder.DecodeX(decodedTriangle.aX);
                        intersects = query.Contains(x, y);
                        contains = intersects;
                        break;
                    }

                    case LINE:
                    {
                        double aY = encoder.DecodeY(decodedTriangle.aY);
                        double aX = encoder.DecodeX(decodedTriangle.aX);
                        double bY = encoder.DecodeY(decodedTriangle.bY);
                        double bX = encoder.DecodeX(decodedTriangle.bX);
                        intersects = query.IntersectsLine(aX, aY, bX, bY);
                        contains = query.ContainsLine(aX, aY, bX, bY);
                        break;
                    }

                    case TRIANGLE:
                    {
                        double aY = encoder.DecodeY(decodedTriangle.aY);
                        double aX = encoder.DecodeX(decodedTriangle.aX);
                        double bY = encoder.DecodeY(decodedTriangle.bY);
                        double bX = encoder.DecodeX(decodedTriangle.bX);
                        double cY = encoder.DecodeY(decodedTriangle.cY);
                        double cX = encoder.DecodeX(decodedTriangle.cX);
                        intersects = query.IntersectsTriangle(aX, aY, bX, bY, cX, cY);
                        contains = query.ContainsTriangle(aX, aY, bX, bY, cX, cY);
                        break;
                    }

                    default:
                        throw new ArgumentException("Unsupported triangle type :[" + decodedTriangle.type + "]");
                        break;
                }

                AssertTrue((contains == intersects) || (contains == false && intersects == true));
                if (queryRelation == QueryRelation.DISJOINT && intersects)
                {
                    return false;
                }
                else if (queryRelation == QueryRelation.WITHIN && contains == false)
                {
                    return false;
                }
                else if (queryRelation == QueryRelation.INTERSECTS && intersects)
                {
                    return true;
                }
            }

            return queryRelation == QueryRelation.INTERSECTS ? false : true;
        }

        protected virtual Component2D.WithinRelation TestWithinQuery(Component2D query, Org.Apache.Lucene.Document.Field[] fields)
        {
            Component2D.WithinRelation answer = Component2D.WithinRelation.DISJOINT;
            ShapeField.DecodedTriangle decodedTriangle = new ShapeField.DecodedTriangle();
            foreach (Org.Apache.Lucene.Document.Field field in fields)
            {
                ShapeField.DecodeTriangle(field.BinaryValue().bytes, decodedTriangle);
                Component2D.WithinRelation relation;
                switch (decodedTriangle.type)
                {
                    case POINT:
                    {
                        double y = encoder.DecodeY(decodedTriangle.aY);
                        double x = encoder.DecodeX(decodedTriangle.aX);
                        relation = query.WithinPoint(x, y);
                        break;
                    }

                    case LINE:
                    {
                        double aY = encoder.DecodeY(decodedTriangle.aY);
                        double aX = encoder.DecodeX(decodedTriangle.aX);
                        double bY = encoder.DecodeY(decodedTriangle.bY);
                        double bX = encoder.DecodeX(decodedTriangle.bX);
                        relation = query.WithinLine(aX, aY, decodedTriangle.ab, bX, bY);
                        break;
                    }

                    case TRIANGLE:
                    {
                        double aY = encoder.DecodeY(decodedTriangle.aY);
                        double aX = encoder.DecodeX(decodedTriangle.aX);
                        double bY = encoder.DecodeY(decodedTriangle.bY);
                        double bX = encoder.DecodeX(decodedTriangle.bX);
                        double cY = encoder.DecodeY(decodedTriangle.cY);
                        double cX = encoder.DecodeX(decodedTriangle.cX);
                        relation = query.WithinTriangle(aX, aY, decodedTriangle.ab, bX, bY, decodedTriangle.bc, cX, cY, decodedTriangle.ca);
                        break;
                    }

                    default:
                        throw new ArgumentException("Unsupported triangle type :[" + decodedTriangle.type + "]");
                        break;
                }

                if (relation == Component2D.WithinRelation.NOTWITHIN)
                {
                    return relation;
                }
                else if (relation == Component2D.WithinRelation.CANDIDATE)
                {
                    answer = Component2D.WithinRelation.CANDIDATE;
                }
            }

            return answer;
        }
    }
}