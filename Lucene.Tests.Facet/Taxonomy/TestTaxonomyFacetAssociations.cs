using Lucene.Documents;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Test for associations
/// </summary>
public class TestTaxonomyFacetAssociations : FacetTestCase
{
    private static Directory dir;
    private static IndexReader reader;
    private static Directory taxoDir;
    private static TaxonomyReader taxoReader;

    private static FacetsConfig config;

    private static Dictionary<string, IList<int>> randomIntValues;
    private static Dictionary<string, IList<float>> randomFloatValues;
    private static Dictionary<string, IList<int>> randomIntSingleValued;
    private static Dictionary<string, IList<float>> randomFloatSingleValued;

    [BeforeClass]
    public static void BeforeClass()
    {
        dir = NewDirectory();
        taxoDir = NewDirectory();
        // preparations - index, taxonomy, content
        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);

        // Cannot mix ints & floats in the same indexed field:
        config = new FacetsConfig();
        config.SetIndexFieldName("int", "$facets.int");
        config.SetMultiValued("int", true);
        config.SetIndexFieldName("int_random", "$facets.int");
        config.SetMultiValued("int_random", true);
        config.SetIndexFieldName("int_single_valued", "$facets.int");
        config.SetIndexFieldName("float", "$facets.float");
        config.SetMultiValued("float", true);
        config.SetIndexFieldName("float_random", "$facets.float");
        config.SetMultiValued("float_random", true);
        config.SetIndexFieldName("float_single_valued", "$facets.float");

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        // index documents, 50% have only 'b' and all have 'a'
        for (int i = 0; i < 110; i++)
        {
            Document doc = new Document();
            // every 11th document is added empty, this used to cause the association
            // aggregators to go into an infinite loop
            if (i % 11 != 0)
            {
                doc.Add(new IntAssociationFacetField(2, "int", "a"));
                doc.Add(new FloatAssociationFacetField(0.5F, "float", "a"));
                if (i % 2 == 0)
                { // 50
                    doc.Add(new IntAssociationFacetField(3, "int", "b"));
                    doc.Add(new FloatAssociationFacetField(0.2F, "float", "b"));
                }
            }

            doc.Add(new TextField("match", "yes", Field.Store.No));
            writer.AddDocument(config.Build(taxoWriter, doc));
        }

        // Also index random content for more random testing:
        string[] paths = new string[] { "a", "b", "c" };
        int count = Random().NextInt(1000);
        randomIntValues = new Dictionary<string, IList<int>>();
        randomFloatValues = new Dictionary<string, IList<float>>();
        randomIntSingleValued = new Dictionary<string, IList<int>>();
        randomFloatSingleValued = new Dictionary<string, IList<float>>();
        for (int i = 0; i < count; i++)
        {
            Document doc = new Document();

            if (Random().NextInt(10) >= 2)
            { // occasionally don't add any fields
                // Add up to five ordinals + values for each doc. Note that duplicates are totally fine:
                for (int j = 0; j < 5; j++)
                {
                    string p = paths[Random().NextInt(3)];
                    if (Random().NextBoolean())
                    { // maybe index an int association with the dim
                        int nextInt = AtLeast(1);
                        randomIntValues.ComputeIfAbsent(p, _ => new List<int>()).Add(nextInt);
                        doc.Add(new IntAssociationFacetField(nextInt, "int_random", p));
                    }

                    if (Random().NextBoolean())
                    { // maybe index a float association with the dim
                        float nextFloat = Random().NextFloat() * 10000F;
                        doc.Add(new FloatAssociationFacetField(nextFloat, "float_random", p));
                    }
                }

                // Also, (maybe) add to the single-valued association fields:
                string pathLocal = paths[Random().NextInt(3)];
                if (Random().NextBoolean())
                {
                    int nextInt = AtLeast(1);
                    randomIntSingleValued.ComputeIfAbsent(pathLocal, _ => new List<int>()).Add(nextInt);
                    doc.Add(new IntAssociationFacetField(nextInt, "int_single_valued", pathLocal));
                }

                if (Random().NextBoolean())
                {
                    float nextFloat = Random().NextFloat() * 10000F;
                    doc.Add(new FloatAssociationFacetField(nextFloat, "float_single_valued", pathLocal));
                }
            }

            doc.Add(new TextField("match", "yes", Field.Store.No));
            writer.AddDocument(config.Build(taxoWriter, doc));
        }

        // Add more random labels and documents to randomly make the test run on sparse/dense
        // aggregation values.
        count = Random().NextInt(10_000);
        for (int i = 0; i < count; i++)
        {
            Document doc = new Document();
            doc.Add(new FacetField("random_dim_" + i, "path"));
            doc.Add(new TextField("match", "no", Field.Store.No));
            writer.AddDocument(config.Build(taxoWriter, doc));
        }

        taxoWriter.Dispose();
        reader = writer.GetReader();
        writer.Dispose();
        taxoReader = new DirectoryTaxonomyReader(taxoDir);

        // To avoid floating point precision issues, it's useful to keep track of the values in the
        // exact same order they appear when iterating the doc values in the index. This ensures we
        // sum them in the same order when determining expected values for tests cases and when the
        // actual facets implementation sums them. See LUCENE-10530:
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            BinaryDocValues dv = DocValues.GetBinary(ctx.Reader, "$facets.float");
            for (int doc = dv.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = dv.NextDoc())
            {
                BytesRef bytesRef = dv.BinaryValue;
                byte[] bytes = bytesRef.Bytes;
                int end = bytesRef.Offset + bytesRef.Length;
                int offset = bytesRef.Offset;
                while (offset < end)
                {
                    int ord = (int)BitUtil.VhBeInt.Get(bytes, offset);
                    offset += 4;
                    float value = (float)BitUtil.VhBeFloat.Get(bytes, offset);
                    offset += 4;
                    FacetLabel label = taxoReader.GetPath(ord);
                    string dim = label.Components[0];
                    string child = label.Components[1];
                    if ("float_random".Equals(dim))
                    {
                        randomFloatValues.ComputeIfAbsent(child, _ => new List<float>()).Add(value);
                    }
                    else if ("float_single_valued".Equals(dim))
                    {
                        randomFloatSingleValued.ComputeIfAbsent(child, _ => new List<float>()).Add(value);
                    }
                }
            }
        }
    }

    [AfterClass]
    public static void AfterClass()
    {
        reader.Dispose();
        reader = null;
        dir.Dispose();
        dir = null;
        taxoReader.Dispose();
        taxoReader = null;
        taxoDir.Dispose();
        taxoDir = null;
    }

    public virtual void TestIntSumAssociation()
    {
        IndexSearcher searcher = NewSearcher(reader);
        FacetsCollector fc = searcher.Search(new TermQuery(new Term("match", "yes")), new FacetsCollectorManager());

        Facets facets = new TaxonomyFacetIntAssociations("$facets.int", taxoReader, config, fc, AssociationAggregationFunction.Sum);
        AssertEquals("dim=int path=[] value=-1 childCount=2\n  a (200)\n  b (150)\n", facets.GetTopChildren(10, "int").ToString());
        AssertFacetResult(facets.GetAllChildren("int"), "int", new string[0], 2, -1, new Dictionary<string, int> { { "a", 100 }, { "b", 50 } }, new LabelAndValue("a", 200), new LabelAndValue("b", 150));
        AssertEquals("Wrong count for category 'a'!", 200, facets.GetSpecificValue("int", "a").IntValue);
        AssertEquals("Wrong count for category 'b'!", 150, facets.GetSpecificValue("int", "b").IntValue);

        // test getAllDims and getTopDims
        IList<FacetResult> topDims = facets.GetTopDims(10, 10);
        IList<FacetResult> allDims = facets.GetAllDims(10);
        AssertEquals(topDims, allDims);
    }

    public virtual void TestIntAssociationRandom()
    {
        IndexSearcher searcher = NewSearcher(reader);
        FacetsCollector fc = searcher.Search(new TermQuery(new Term("match", "yes")), new FacetsCollectorManager());

        Dictionary<string, int> expected;
        Facets facets;

        // SUM:
        facets = new TaxonomyFacetIntAssociations("$facets.int", taxoReader, config, fc, AssociationAggregationFunction.Sum);
        expected = new Dictionary<string, int>();
        foreach (KeyValuePair<string, IList<int>> e in randomIntValues.GetEntrySet())
        {
            expected.Put(e.Key, e.Value.Sum());
        }

        ValidateInts("int_random", expected, AssociationAggregationFunction.Sum, true, facets);
        expected = new Dictionary<string, int>();
        foreach (KeyValuePair<string, IList<int>> e in randomIntSingleValued.GetEntrySet())
        {
            expected.Put(e.Key, e.Value.Sum());
        }

        ValidateInts("int_single_valued", expected, AssociationAggregationFunction.Sum, false, facets);

        // test getAllDims and getTopDims
        IList<FacetResult> allDims = facets.GetAllDims(10);
        IList<FacetResult> topDims = facets.GetTopDims(10, 10);
        AssertEquals(topDims, allDims);

        // MAX:
        facets = new TaxonomyFacetIntAssociations("$facets.int", taxoReader, config, fc, AssociationAggregationFunction.Max);
        expected = new Dictionary<string, int>();
        foreach (KeyValuePair<string, IList<int>> e in randomIntValues.GetEntrySet())
        {
            expected.Put(e.Key, e.Value.Count == 0 ? 0 : e.Value.Max());
        }

        ValidateInts("int_random", expected, AssociationAggregationFunction.Max, true, facets);
        expected = new Dictionary<string, int>();
        foreach (KeyValuePair<string, IList<int>> e in randomIntSingleValued.GetEntrySet())
        {
            expected.Put(e.Key, e.Value.Count == 0 ? 0 : e.Value.Max());
        }

        ValidateInts("int_single_valued", expected, AssociationAggregationFunction.Max, false, facets);

        // test getAllDims and getTopDims
        topDims = facets.GetTopDims(10, 10);
        allDims = facets.GetAllDims(10);
        AssertEquals(topDims, allDims);
    }

    public virtual void TestFloatSumAssociation()
    {
        IndexSearcher searcher = NewSearcher(reader);
        FacetsCollector fc = searcher.Search(new TermQuery(new Term("match", "yes")), new FacetsCollectorManager());

        Facets facets = new TaxonomyFacetFloatAssociations("$facets.float", taxoReader, config, fc, AssociationAggregationFunction.Sum);
        AssertEquals("dim=float path=[] value=-1.0 childCount=2\n  a (50.0)\n  b (9.999995)\n", facets.GetTopChildren(10, "float").ToString());

        AssertFacetResult(facets.GetAllChildren("float"), "float", new string[0], 2, -1F, new Dictionary<string, int> { { "a", 100 }, { "b", 50 } }, new LabelAndValue("a", 50.0F), new LabelAndValue("b", 9.999995F));

        AssertEquals("Wrong count for category 'a'!", 50F, facets.GetSpecificValue("float", "a").FloatValue, 0.00001);
        AssertEquals("Wrong count for category 'b'!", 10F, facets.GetSpecificValue("float", "b").FloatValue, 0.00001);

        // test getAllDims and getTopDims
        IList<FacetResult> topDims = facets.GetTopDims(10, 10);
        IList<FacetResult> allDims = facets.GetAllDims(10);
        AssertFloatFacetResultsEqual(topDims, allDims);
    }

    public virtual void TestFloatAssociationRandom()
    {
        // disabling search concurrency because validateFloats relies on ordering which requires
        // sequential execution
        IndexSearcher searcher = NewSearcher(reader, true, true, false);
        FacetsCollector fc = searcher.Search(new TermQuery(new Term("match", "yes")), new FacetsCollectorManager());

        Dictionary<string, float> expected;
        Facets facets;

        // SUM:
        facets = new TaxonomyFacetFloatAssociations("$facets.float", taxoReader, config, fc, AssociationAggregationFunction.Sum);
        expected = new Dictionary<string, float>();
        foreach (KeyValuePair<string, IList<float>> e in randomFloatValues.GetEntrySet())
        {
            float sum = 0F;
            foreach (float v in e.Value)
                sum += v;
            expected.Put(e.Key, sum);
        }

        ValidateFloats("float_random", expected, AssociationAggregationFunction.Sum, true, facets);
        expected = new Dictionary<string, float>();
        foreach (KeyValuePair<string, IList<float>> e in randomFloatSingleValued.GetEntrySet())
        {
            float sum = 0F;
            foreach (float v in e.Value)
                sum += v;
            expected.Put(e.Key, sum);
        }

        ValidateFloats("float_single_valued", expected, AssociationAggregationFunction.Sum, false, facets);

        // test getAllDims and getTopDims
        IList<FacetResult> topDims = facets.GetTopDims(10, 10);
        IList<FacetResult> allDims = facets.GetAllDims(10);
        AssertFloatFacetResultsEqual(topDims, allDims);

        // MAX:
        facets = new TaxonomyFacetFloatAssociations("$facets.float", taxoReader, config, fc, AssociationAggregationFunction.Max);
        expected = new Dictionary<string, float>();
        foreach (KeyValuePair<string, IList<float>> e in randomFloatValues.GetEntrySet())
        {
            expected.Put(e.Key, e.Value.Count == 0 ? 0F : e.Value.Max());
        }

        ValidateFloats("float_random", expected, AssociationAggregationFunction.Max, true, facets);
        expected = new Dictionary<string, float>();
        foreach (KeyValuePair<string, IList<float>> e in randomFloatSingleValued.GetEntrySet())
        {
            expected.Put(e.Key, e.Value.Count == 0 ? 0F : e.Value.Max());
        }

        ValidateFloats("float_single_valued", expected, AssociationAggregationFunction.Max, false, facets);

        // test getAllDims and getTopDims
        topDims = facets.GetTopDims(10, 10);
        allDims = facets.GetAllDims(10);
        AssertFloatFacetResultsEqual(topDims, allDims);
    }

    /// <summary>
    /// Make sure we can test both int and float assocs in one index, as long as we send each to a
    /// different field.
    /// </summary>
    public virtual void TestIntAndFloatAssociation()
    {
        IndexSearcher searcher = NewSearcher(reader);
        FacetsCollector fc = searcher.Search(new TermQuery(new Term("match", "yes")), new FacetsCollectorManager());

        Facets facets = new TaxonomyFacetFloatAssociations("$facets.float", taxoReader, config, fc, AssociationAggregationFunction.Sum);
        AssertEquals("Wrong count for category 'a'!", 50F, facets.GetSpecificValue("float", "a").FloatValue, 0.00001);
        AssertEquals("Wrong count for category 'b'!", 10F, facets.GetSpecificValue("float", "b").FloatValue, 0.00001);

        facets = new TaxonomyFacetIntAssociations("$facets.int", taxoReader, config, fc, AssociationAggregationFunction.Sum);
        AssertEquals("Wrong count for category 'a'!", 200, facets.GetSpecificValue("int", "a").IntValue);
        AssertEquals("Wrong count for category 'b'!", 150, facets.GetSpecificValue("int", "b").IntValue);
    }

    public virtual void TestWrongIndexFieldName()
    {
        IndexSearcher searcher = NewSearcher(reader);
        FacetsCollector fc = searcher.Search(new TermQuery(new Term("match", "yes")), new FacetsCollectorManager());
        Facets facets = new TaxonomyFacetFloatAssociations("wrong_field", taxoReader, config, fc, AssociationAggregationFunction.Sum);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetSpecificValue("float"));

        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(10, "float"));

        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetAllChildren("float"));
    }

    public virtual void TestMixedTypesInSameIndexField()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        FacetsConfig config = new FacetsConfig();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new IntAssociationFacetField(14, "a", "x"));
        doc.Add(new FloatAssociationFacetField(55.0F, "b", "y"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => writer.AddDocument(config.Build(taxoWriter, doc)));
        writer.Dispose();
        IOUtils.Dispose(taxoWriter, dir, taxoDir);
    }

    public virtual void TestNoHierarchy()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("a", true);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new IntAssociationFacetField(14, "a", "x"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => writer.AddDocument(config.Build(taxoWriter, doc)));

        writer.Dispose();
        IOUtils.Dispose(taxoWriter, dir, taxoDir);
    }

    public virtual void TestRequireDimCount()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        FacetsConfig config = new FacetsConfig();
        config.SetRequireDimCount("a", true);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new IntAssociationFacetField(14, "a", "x"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => writer.AddDocument(config.Build(taxoWriter, doc)));

        writer.Dispose();
        IOUtils.Dispose(taxoWriter, dir, taxoDir);
    }

    public virtual void TestIntSumAssociationDrillDown()
    {
        IndexSearcher searcher = NewSearcher(reader);
        DrillDownQuery q = new DrillDownQuery(config);
        q.Add("int", "b");
        FacetsCollector fc = searcher.Search(q, new FacetsCollectorManager());

        Facets facets = new TaxonomyFacetIntAssociations("$facets.int", taxoReader, config, fc, AssociationAggregationFunction.Sum);
        AssertEquals("dim=int path=[] value=-1 childCount=2\n  b (150)\n  a (100)\n", facets.GetTopChildren(10, "int").ToString());

        AssertEquals("dim=int path=[] value=-1 childCount=2\n  a (100)\n  b (150)\n", SortAllChildren(facets.GetAllChildren("int")).ToString());

        AssertFacetResult(facets.GetAllChildren("int"), "int", new string[0], 2, -1, new LabelAndValue("a", 100), new LabelAndValue("b", 150));

        AssertEquals("Wrong count for category 'a'!", 100, facets.GetSpecificValue("int", "a").IntValue);
        AssertEquals("Wrong count for category 'b'!", 150, facets.GetSpecificValue("int", "b").IntValue);
    }

    public virtual void TestNonPositiveAggregations()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);

        FacetsConfig config = new FacetsConfig();
        config.SetIndexFieldName("a", "$float_facets");
        config.SetIndexFieldName("b", "$int_facets");

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document d;

        d = new Document();
        // Positive association
        d.Add(new FloatAssociationFacetField(1F, "a", "1"));
        d.Add(new IntAssociationFacetField(1, "b", "1"));
        writer.AddDocument(config.Build(taxoWriter, d));

        d = new Document();
        // Zero association
        d.Add(new FloatAssociationFacetField(0F, "a", "2"));
        d.Add(new IntAssociationFacetField(0, "b", "2"));
        writer.AddDocument(config.Build(taxoWriter, d));

        d = new Document();
        // Negative association
        d.Add(new FloatAssociationFacetField(-1F, "a", "3"));
        d.Add(new IntAssociationFacetField(-1, "b", "3"));
        writer.AddDocument(config.Build(taxoWriter, d));

        IndexReader reader = writer.GetReader();
        IOUtils.Dispose(taxoWriter, writer);

        IndexSearcher searcher = NewSearcher(reader);
        Query q = MatchAllDocsQuery.Instance;
        FacetsCollector fc = searcher.Search(q, new FacetsCollectorManager());

        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        FloatTaxonomyFacets floatFacets = new TaxonomyFacetFloatAssociations("$float_facets", taxoReader, config, fc, AssociationAggregationFunction.Sum);
        IntTaxonomyFacets intFacets = new TaxonomyFacetIntAssociations("$int_facets", taxoReader, config, fc, AssociationAggregationFunction.Sum);

        // "2" and "3" are included in the result despite having non-positive values associated to them.
        AssertEquals("dim=a path=[] value=0.0 childCount=3\n  1 (1.0)\n  2 (0.0)\n  3 (-1.0)\n", floatFacets.GetTopChildren(10, "a").ToString());
        AssertEquals("dim=b path=[] value=0 childCount=3\n  1 (1)\n  2 (0)\n  3 (-1)\n", intFacets.GetTopChildren(10, "b").ToString());

        IOUtils.Dispose(taxoReader, reader, taxoDir, dir);
    }

    public virtual void TestAggregationCounts()
    {
        Directory taxoDir = NewDirectory();

        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);

        FacetsConfig config = new FacetsConfig();
        config.SetIndexFieldName("a", "$int_facets");

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document d;

        d = new Document();
        d.Add(new IntAssociationFacetField(1, "a", "1"));
        writer.AddDocument(config.Build(taxoWriter, d));

        d = new Document();
        d.Add(new IntAssociationFacetField(5, "a", "2"));
        writer.AddDocument(config.Build(taxoWriter, d));

        d = new Document();
        d.Add(new IntAssociationFacetField(1, "a", "1"));
        writer.AddDocument(config.Build(taxoWriter, d));

        IndexReader reader = writer.GetReader();
        IOUtils.Dispose(taxoWriter, writer);

        IndexSearcher searcher = NewSearcher(reader);
        Query q = MatchAllDocsQuery.Instance;
        FacetsCollector fc = searcher.Search(q, new FacetsCollectorManager());

        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IntTaxonomyFacets intFacets = new TaxonomyFacetIntAssociations("$int_facets", taxoReader, config, fc, AssociationAggregationFunction.Sum);

        FacetResult result = intFacets.GetTopChildren(10, "a");
        AssertEquals("dim=a path=[] value=7 childCount=2\n  2 (5)\n  1 (2)\n", result.ToString());
        AssertEquals(1, result.LabelValues[0].Count);
        AssertEquals(2, result.LabelValues[1].Count);

        IOUtils.Dispose(taxoReader, reader, taxoDir);
    }

    private void ValidateInts(string dim, Dictionary<string, int> expected, AssociationAggregationFunction aggregationFunction, bool isMultiValued, Facets facets)
    {
        int aggregatedValue = 0;
        foreach (KeyValuePair<string, int> e in expected.GetEntrySet())
        {
            int value = e.Value;
            AssertEquals(value, facets.GetSpecificValue(dim, e.Key).IntValue);
            aggregatedValue = aggregationFunction.Aggregate(aggregatedValue, value);
        }

        if (isMultiValued)
        {
            aggregatedValue = -1;
        }

        FacetResult facetResult = facets.GetTopChildren(10, dim);
        FacetResult allChildrenResult = facets.GetAllChildren(dim);

        if (expected.IsEmpty())
        {
            // If we hit the rare random case where nothing is indexed for the dim, we expect a null
            // facetResult (see: LUCENE-10529)
            AssertNull(facetResult);
            AssertNull(allChildrenResult);
        }
        else
        {
            AssertEquals(dim, facetResult.Dim);
            AssertEquals(dim, allChildrenResult.Dim);
            AssertEquals(aggregatedValue, facetResult.Value.IntValue);
            AssertEquals(aggregatedValue, allChildrenResult.Value.IntValue);
            AssertEquals(expected.Count, facetResult.ChildCount);
            AssertEquals(expected.Count, allChildrenResult.ChildCount);
        }
    }

    private void ValidateFloats(string dim, Dictionary<string, float> expected, AssociationAggregationFunction aggregationFunction, bool isMultiValued, Facets facets)
    {
        float aggregatedValue = 0F;
        foreach (KeyValuePair<string, float> e in expected.GetEntrySet())
        {
            float value = e.Value;
            // We can expect the floats to be exactly equal here since we're ensuring that we sum them
            // in the same order when determining expected values and when computing facets. See
            // LUCENE-10530. This though requires sequential execution.
            AssertEquals(value, facets.GetSpecificValue(dim, e.Key).FloatValue, 0F);
            aggregatedValue = aggregationFunction.Aggregate(aggregatedValue, value);
        }

        if (isMultiValued)
        {
            aggregatedValue = -1;
        }

        FacetResult facetResult = facets.GetTopChildren(10, dim);
        FacetResult allChildrenResult = facets.GetAllChildren(dim);

        if (expected.IsEmpty())
        {
            // If we hit the rare random case where nothing is indexed for the dim, we expect a null
            // facetResult (see: LUCENE-10529)
            AssertNull(facetResult);
            AssertNull(allChildrenResult);
        }
        else
        {
            AssertEquals(dim, facetResult.Dim);
            AssertEquals(dim, allChildrenResult.Dim);
            AssertEquals(aggregatedValue, facetResult.Value.FloatValue, 1F);
            AssertEquals(aggregatedValue, allChildrenResult.Value.FloatValue, 1F);
            AssertEquals(expected.Count, facetResult.ChildCount);
            AssertEquals(expected.Count, allChildrenResult.ChildCount);
        }
    }

    private void AssertFloatFacetResultsEqual(IList<FacetResult> expected, IList<FacetResult> actual)
    {
        AssertEquals(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            FacetResult expectedResult = expected[i];
            FacetResult actualResult = actual[i];

            AssertEquals(expectedResult.Dim, actualResult.Dim);
            AssertArrayEquals(expectedResult.Path, actualResult.Path);
            AssertFloatUlpEquals((float)expectedResult.Value, (float)actualResult.Value, (short)2);
            AssertEquals(expectedResult.ChildCount, actualResult.ChildCount);
        }
    }

    // since we have no insight into the ordinals assigned to the values, we sort labels by value and
    // count in
    // ascending order in order to compare with expected results
    private static FacetResult SortAllChildren(FacetResult allChildrenResult)
    {
        Array.Sort(allChildrenResult.LabelValues, Comparer<LabelAndValue>.Create((a, b) =>
        {
            int cmp = string.CompareOrdinal(a.Label, b.Label);
            return cmp != 0 ? cmp : a.Value.LongValue.CompareTo(b.Value.LongValue);
        }));
        return allChildrenResult;
    }
}
