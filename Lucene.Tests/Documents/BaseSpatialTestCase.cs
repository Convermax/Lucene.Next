using System.Text;
using Lucene.Geo;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public abstract class BaseSpatialTestCase<T> : LuceneTestCase
{
    /// <summary>
    /// name of the LatLonShape indexed field
    /// </summary>
    protected static readonly string FieldName = "shape";
    public readonly Encoder encoder;
    public readonly Validator validator;
    protected static readonly ShapeField.QueryRelation[] PointLineRelations = new[]
    {
        QueryRelation.Intersects,
        QueryRelation.Disjoint,
        QueryRelation.Contains
    };
    public BaseSpatialTestCase()
    {
        encoder = GetEncoder();
        validator = GetValidator();
    }

    // A particularly tricky adversary for BKD tree:
    public virtual void TestSameShapeManyTimes()
    {
        int numShapes = TestNightly ? AtLeast(50) : AtLeast(3);
        // Every doc has 2 points:
        object theShape = NextShape();
        object[] shapes = new object[numShapes];
        Arrays.Fill(shapes, theShape);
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

    [Nightly]
    public virtual void TestRandomBig()
    {
        DoTestRandom(20000);
    }

    protected virtual void DoTestRandom(int count)
    {
        int numShapes = AtLeast(count);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: number of " + GetShapeType() + " shapes=" + numShapes);
        }

        object[] shapes = new object[numShapes];
        for (int id = 0; id < numShapes; ++id)
        {
            int x = RandomIntBetween(0, 20);
            if (x == 17)
            {
                shapes[id] = null;
                if (Verbose)
                {
                    JavaSystem.Out.Println("  id=" + id + " is missing");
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

    protected abstract T GetShapeType();
    protected abstract object NextShape();
    protected abstract Encoder GetEncoder();
    /// <summary>
    /// creates the array of LatLonShape.Triangle values that are used to index the shape
    /// </summary>
    protected abstract Field[] CreateIndexableFields(string field, object shape);
    /// <summary>
    /// adds a shape to a provided document
    /// </summary>
    private void AddShapeToDoc(string field, Document doc, object shape)
    {
        Field[] fields = CreateIndexableFields(field, shape);
        foreach (Field f in fields)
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
    protected virtual ShapeField.QueryRelation[] GetSupportedQueryRelations()
    {
        return Enum.GetValues<QueryRelation>();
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
    protected abstract Query NewRectQuery(string field, ShapeField.QueryRelation queryRelation, double minX, double maxX, double minY, double maxY);
    /// <summary>
    /// factory method to create a new line query
    /// </summary>
    protected abstract Query NewLineQuery(string field, ShapeField.QueryRelation queryRelation, params object[] lines);
    /// <summary>
    /// factory method to create a new polygon query
    /// </summary>
    protected abstract Query NewPolygonQuery(string field, ShapeField.QueryRelation queryRelation, params object[] polygons);
    /// <summary>
    /// factory method to create a new point query
    /// </summary>
    protected abstract Query NewPointsQuery(string field, ShapeField.QueryRelation queryRelation, params object[] points);
    /// <summary>
    /// factory method to create a new distance query
    /// </summary>
    protected abstract Query NewDistanceQuery(string field, ShapeField.QueryRelation queryRelation, object circle);
    protected abstract IComponent2D ToLine2D(params object[] line);
    protected abstract IComponent2D ToPolygon2D(params object[] polygon);
    protected abstract IComponent2D ToPoint2D(params object[] points);
    protected abstract IComponent2D ToCircle2D(object circle);
    protected abstract IComponent2D ToRectangle2D(double minX, double maxX, double minY, double maxY);
    private void Verify(params object[] shapes)
    {
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < shapes.Length / 100)
        {
            iwc.SetMaxBufferedDocs(shapes.Length / 100);
        }

        Directory dir;
        if (shapes.Length > 1000)
        {
            dir = NewFSDirectory(CreateTempDir(GetType().GetSimpleName()));
        }
        else
        {
            dir = NewDirectory();
        }

        IndexWriter w = new IndexWriter(dir, iwc);
        // index random polygons
        IndexRandomShapes(w, shapes);
        // query testing
        IndexReader reader = DirectoryReader.Open(w);
        // test random bbox queries
        VerifyRandomQueries(reader, shapes);
        IOUtils.Dispose(w, reader, dir);
    }

    protected virtual void IndexRandomShapes(IndexWriter w, params object[] shapes)
    {
        HashSet<int> deleted = new HashSet<int>();
        for (int id = 0; id < shapes.Length; ++id)
        {
            Document doc = new Document();
            doc.Add(new StringField("id", "" + id, Field.Store.No));
            doc.Add(new NumericDocValuesField("id", id));
            if (shapes[id] != null)
            {
                AddShapeToDoc(FieldName, doc, shapes[id]);
            }

            w.AddDocument(doc);
            if (id > 0 && Random().NextInt(100) == 42)
            {
                int idToDelete = Random().NextInt(id);
                w.DeleteDocuments(new Term("id", "" + idToDelete));
                deleted.Add(idToDelete);
                if (Verbose)
                {
                    JavaSystem.Out.Println("   delete id=" + idToDelete);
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
        IBits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + (iter + 1) + " of " + iters + " s=" + s);
            }

            // BBox
            object rect = RandomQueryBox();
            ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), GetSupportedQueryRelations());
            Query query = NewRectQuery(FieldName, queryRelation, RectMinX(rect), RectMaxX(rect), RectMinY(rect), RectMaxY(rect));
            if (Verbose)
            {
                JavaSystem.Out.Println("  query=" + query + ", relation=" + queryRelation.Name());
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(reader, "id");
            for (int docID = 0; docID < maxDoc; ++docID)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)docIDToID.LongValue();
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
                    if (queryRelation == QueryRelation.Contains && RectCrossesDateline(rect))
                    {
                        // For contains we need to call the validator for each section.
                        // It is only expected if both sides are contained.
                        IComponent2D left = ToRectangle2D(minX, GeoUtils.MaxLonIncl, minY, maxY);
                        IComponent2D right = ToRectangle2D(GeoUtils.MinLonIncl, maxX, minY, maxY);
                        expected = validator.SetRelation(queryRelation).TestComponentQuery(left, shapes[id]) && validator.SetRelation(queryRelation).TestComponentQuery(right, shapes[id]);
                    }
                    else
                    {
                        IComponent2D component2D = ToRectangle2D(minX, maxX, minY, maxY);
                        expected = validator.SetRelation(queryRelation).TestComponentQuery(component2D, shapes[id]);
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

                    b.Append("  relation=" + queryRelation.Name() + "\n");
                    b.Append("  query=" + query + " docID=" + docID + "\n");
                    if (shapes[id] is object[])
                    {
                        b.Append("  shape=" + Arrays.ToString((object[])shapes[id]) + "\n");
                    }
                    else
                    {
                        b.Append("  shape=" + shapes[id] + "\n");
                    }

                    b.Append("  deleted?=" + (liveDocs != null && liveDocs[docID] == false));
                    b.Append("  rect=Rectangle(lat=" + encoder.QuantizeYCeil(RectMinY(rect)) + " TO " + encoder.QuantizeY(RectMaxY(rect)) + " lon=" + minX + " TO " + encoder.QuantizeX(RectMaxX(rect)) + ")\n");
                    if (true)
                    {
                        Fail("wrong hit (first of possibly more):\n\n" + b);
                    }
                    else
                    {
                        JavaSystem.Out.Println(b.ToString());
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
        IBits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + (iter + 1) + " of " + iters + " s=" + s);
            }

            // line
            object queryLine = RandomQueryLine(shapes);
            IComponent2D queryLine2D = ToLine2D(queryLine);
            ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), PointLineRelations);
            Query query = NewLineQuery(FieldName, queryRelation, queryLine);
            if (Verbose)
            {
                JavaSystem.Out.Println("  query=" + query + ", relation=" + queryRelation.Name());
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(reader, "id");
            for (int docID = 0; docID < maxDoc; ++docID)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)docIDToID.LongValue();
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
                    expected = validator.SetRelation(queryRelation).TestComponentQuery(queryLine2D, shapes[id]);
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

                    b.Append("  relation=" + queryRelation.Name() + "\n");
                    b.Append("  query=" + query + " docID=" + docID + "\n");
                    if (shapes[id] is object[])
                    {
                        b.Append("  shape=" + Arrays.ToString((object[])shapes[id]) + "\n");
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
                        JavaSystem.Out.Println(b.ToString());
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
        IBits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + (iter + 1) + " of " + iters + " s=" + s);
            }

            // Polygon
            object queryPolygon = RandomQueryPolygon();
            IComponent2D queryPoly2D = ToPolygon2D(queryPolygon);
            ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), Enum.GetValues<QueryRelation>());
            Query query = NewPolygonQuery(FieldName, queryRelation, queryPolygon);
            if (Verbose)
            {
                JavaSystem.Out.Println("  query=" + query + ", relation=" + queryRelation.Name());
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(reader, "id");
            for (int docID = 0; docID < maxDoc; ++docID)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)docIDToID.LongValue();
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
                    expected = validator.SetRelation(queryRelation).TestComponentQuery(queryPoly2D, shapes[id]);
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

                    b.Append("  relation=" + queryRelation.Name() + "\n");
                    b.Append("  query=" + query + " docID=" + docID + "\n");
                    if (shapes[id] is object[])
                    {
                        b.Append("  shape=" + Arrays.ToString((object[])shapes[id]) + "\n");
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
                        JavaSystem.Out.Println(b.ToString());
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
        IBits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + (iter + 1) + " of " + iters + " s=" + s);
            }

            object[] queryPoints = NextPoints();
            ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), Enum.GetValues<QueryRelation>());
            IComponent2D queryPoly2D;
            Query query;
            if (queryRelation == QueryRelation.Contains)
            {
                queryPoly2D = ToPoint2D(queryPoints[0]);
                query = NewPointsQuery(FieldName, queryRelation, queryPoints[0]);
            }
            else
            {
                queryPoly2D = ToPoint2D(queryPoints);
                query = NewPointsQuery(FieldName, queryRelation, queryPoints);
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  query=" + query + ", relation=" + queryRelation.Name());
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(reader, "id");
            for (int docID = 0; docID < maxDoc; ++docID)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)docIDToID.LongValue();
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
                    expected = validator.SetRelation(queryRelation).TestComponentQuery(queryPoly2D, shapes[id]);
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

                    b.Append("  relation=" + queryRelation.Name() + "\n");
                    b.Append("  query=" + query + " docID=" + docID + "\n");
                    if (shapes[id] is object[])
                    {
                        b.Append("  shape=" + Arrays.ToString((object[])shapes[id]) + "\n");
                    }
                    else
                    {
                        b.Append("  shape=" + shapes[id] + "\n");
                    }

                    b.Append("  deleted?=" + (liveDocs != null && liveDocs[docID] == false));
                    b.Append("  rect=Points(" + Arrays.ToString(queryPoints) + ")\n");
                    if (true)
                    {
                        Fail("wrong hit (first of possibly more):\n\n" + b);
                    }
                    else
                    {
                        JavaSystem.Out.Println(b.ToString());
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
        IBits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + (iter + 1) + " of " + iters + " s=" + s);
            }

            // Polygon
            object queryCircle = RandomQueryCircle();
            IComponent2D queryCircle2D = ToCircle2D(queryCircle);
            ShapeField.QueryRelation queryRelation = RandomPicks.RandomFrom(Random(), Enum.GetValues<QueryRelation>());
            Query query = NewDistanceQuery(FieldName, queryRelation, queryCircle);
            if (Verbose)
            {
                JavaSystem.Out.Println("  query=" + query + ", relation=" + queryRelation.Name());
            }

            FixedBitSet hits = SearchIndex(s, query, maxDoc);
            bool fail = false;
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(reader, "id");
            for (int docID = 0; docID < maxDoc; ++docID)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)docIDToID.LongValue();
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
                    expected = validator.SetRelation(queryRelation).TestComponentQuery(queryCircle2D, shapes[id]);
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

                    b.Append("  relation=" + queryRelation.Name() + "\n");
                    b.Append("  query=" + query + " docID=" + docID + "\n");
                    if (shapes[id] is object[])
                    {
                        b.Append("  shape=" + Arrays.ToString((object[])shapes[id]) + "\n");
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
                        JavaSystem.Out.Println(b.ToString());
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
    public abstract class Encoder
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
    public abstract class Validator
    {
        internal Encoder encoder;
        internal Validator(Encoder encoder)
        {
            this.encoder = encoder;
        }

        internal ShapeField.QueryRelation queryRelation = QueryRelation.Intersects;
        public abstract bool TestComponentQuery(IComponent2D line2d, object shape);
        public virtual Validator SetRelation(ShapeField.QueryRelation relation)
        {
            this.queryRelation = relation;
            return this;
        }

        public virtual bool TestComponentQuery(IComponent2D query, Field[] fields)
        {
            ShapeField.DecodedTriangle decodedTriangle = new ShapeField.DecodedTriangle();
            foreach (Field field in fields)
            {
                bool intersects;
                bool contains;
                ShapeField.DecodeTriangle(field.BinaryValue().bytes, decodedTriangle);
                switch (decodedTriangle.type)
                {
                    case DecodedTriangle.TYPE.Point:
                        {
                            double y = encoder.DecodeY(decodedTriangle.aY);
                            double x = encoder.DecodeX(decodedTriangle.aX);
                            intersects = query.Contains(x, y);
                            contains = intersects;
                            break;
                        }

                    case DecodedTriangle.TYPE.Line:
                        {
                            double aY = encoder.DecodeY(decodedTriangle.aY);
                            double aX = encoder.DecodeX(decodedTriangle.aX);
                            double bY = encoder.DecodeY(decodedTriangle.bY);
                            double bX = encoder.DecodeX(decodedTriangle.bX);
                            intersects = query.IntersectsLine(aX, aY, bX, bY);
                            contains = query.ContainsLine(aX, aY, bX, bY);
                            break;
                        }

                    case DecodedTriangle.TYPE.Triangle:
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
                        throw new ArgumentException("Unsupported triangle type :[" + decodedTriangle.type.Name() + "]");
                }

                AssertTrue((contains == intersects) || (contains == false && intersects == true));
                if (queryRelation == QueryRelation.Disjoint && intersects)
                {
                    return false;
                }
                else if (queryRelation == QueryRelation.Within && contains == false)
                {
                    return false;
                }
                else if (queryRelation == QueryRelation.Intersects && intersects)
                {
                    return true;
                }
            }

            return queryRelation == QueryRelation.Intersects ? false : true;
        }

        public virtual IComponent2D.WithinRelation TestWithinQuery(IComponent2D query, Field[] fields)
        {
            IComponent2D.WithinRelation answer = IComponent2D.WithinRelation.Disjoint;
            ShapeField.DecodedTriangle decodedTriangle = new ShapeField.DecodedTriangle();
            foreach (Field field in fields)
            {
                ShapeField.DecodeTriangle(field.BinaryValue().bytes, decodedTriangle);
                IComponent2D.WithinRelation relation;
                switch (decodedTriangle.type)
                {
                    case DecodedTriangle.TYPE.Point:
                        {
                            double y = encoder.DecodeY(decodedTriangle.aY);
                            double x = encoder.DecodeX(decodedTriangle.aX);
                            relation = query.WithinPoint(x, y);
                            break;
                        }

                    case DecodedTriangle.TYPE.Line:
                        {
                            double aY = encoder.DecodeY(decodedTriangle.aY);
                            double aX = encoder.DecodeX(decodedTriangle.aX);
                            double bY = encoder.DecodeY(decodedTriangle.bY);
                            double bX = encoder.DecodeX(decodedTriangle.bX);
                            relation = query.WithinLine(aX, aY, decodedTriangle.ab, bX, bY);
                            break;
                        }

                    case DecodedTriangle.TYPE.Triangle:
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
                        throw new ArgumentException("Unsupported triangle type :[" + decodedTriangle.type.Name() + "]");
                }

                if (relation == IComponent2D.WithinRelation.Notwithin)
                {
                    return relation;
                }
                else if (relation == IComponent2D.WithinRelation.Candidate)
                {
                    answer = IComponent2D.WithinRelation.Candidate;
                }
            }

            return answer;
        }
    }
}
