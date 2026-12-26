using Lucene.Documents;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.ValueSources;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy;

public class TestTaxonomyFacetValueSource : FacetTestCase
{
    public virtual void TestBasic()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // Writes facet ords to a separate directory from the
        // main index:
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        FacetsConfig config = new FacetsConfig();

        // Reused across documents, to add the necessary facet
        // fields:
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("num", 10));
        doc.Add(new FacetField("Author", "Bob"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new NumericDocValuesField("num", 20));
        doc.Add(new FacetField("Author", "Lisa"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new NumericDocValuesField("num", 30));
        doc.Add(new FacetField("Author", "Lisa"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new NumericDocValuesField("num", 40));
        doc.Add(new FacetField("Author", "Susan"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new NumericDocValuesField("num", 45));
        doc.Add(new FacetField("Author", "Frank"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());
        writer.Dispose();

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);
        taxoWriter.Dispose();

        // MatchAllDocsQuery is for "browsing" (counts facets
        // for all non-deleted docs in the index); normally
        // you'd use a "normal" query and one of the
        // Facets.search utility methods:
        FacetsCollector c = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        FacetsConfig facetsConfig = new FacetsConfig();
        DoubleValuesSource valuesSource = DoubleValuesSource.FromIntField("num");

        // Test SUM:
        Facets facets = new TaxonomyFacetFloatAssociations(taxoReader, facetsConfig, c, AssociationAggregationFunction.Sum, valuesSource);
        // Retrieve & verify results:
        AssertEquals("dim=Author path=[] value=145.0 childCount=4\n  Lisa (50.0)\n  Frank (45.0)\n  Susan (40.0)\n  Bob (10.0)\n", facets.GetTopChildren(10, "Author").ToString());

        // Test MAX:
        facets = new TaxonomyFacetFloatAssociations(taxoReader, facetsConfig, c, AssociationAggregationFunction.Max, valuesSource);
        AssertEquals("dim=Author path=[] value=45.0 childCount=4\n  Frank (45.0)\n  Susan (40.0)\n  Lisa (30.0)\n  Bob (10.0)\n", facets.GetTopChildren(10, "Author").ToString());

        // test getTopChildren(0, dim)
        Facets f = facets;
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => f.GetTopChildren(0, "Author"));

        taxoReader.Dispose();
        searcher.IndexReader.Dispose();
        dir.Dispose();
        taxoDir.Dispose();
    }

    // LUCENE-5333
    public virtual void TestSparseFacets()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // Writes facet ords to a separate directory from the
        // main index:
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        FacetsConfig config = new FacetsConfig();

        Document doc = new Document();
        doc.Add(new NumericDocValuesField("num", 10));
        doc.Add(new FacetField("a", "foo1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        doc = new Document();
        doc.Add(new NumericDocValuesField("num", 20));
        doc.Add(new FacetField("a", "foo2"));
        doc.Add(new FacetField("b", "bar1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        doc = new Document();
        doc.Add(new NumericDocValuesField("num", 30));
        doc.Add(new FacetField("a", "foo3"));
        doc.Add(new FacetField("b", "bar2"));
        doc.Add(new FacetField("c", "baz1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());
        writer.Dispose();

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);
        taxoWriter.Dispose();

        FacetsCollector c = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new TaxonomyFacetFloatAssociations(taxoReader, new FacetsConfig(), c, AssociationAggregationFunction.Sum, DoubleValuesSource.FromIntField("num"));

        // Ask for top 10 labels for any dims that have counts:
        IList<FacetResult> results = facets.GetAllDims(10);

        // test getAllDims(0)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetAllDims(0));

        AssertEquals(3, results.Count);
        AssertEquals("dim=a path=[] value=60.0 childCount=3\n  foo3 (30.0)\n  foo2 (20.0)\n  foo1 (10.0)\n", results[0].ToString());
        AssertEquals("dim=b path=[] value=50.0 childCount=2\n  bar2 (30.0)\n  bar1 (20.0)\n", results[1].ToString());
        AssertEquals("dim=c path=[] value=30.0 childCount=1\n  baz1 (30.0)\n", results[2].ToString());

        // test default implementation of getTopDims
        IList<FacetResult> topNDimsResult = facets.GetTopDims(2, 1);
        AssertEquals(2, topNDimsResult.Count);
        AssertEquals("dim=a path=[] value=60.0 childCount=3\n  foo3 (30.0)\n", topNDimsResult[0].ToString());
        AssertEquals("dim=b path=[] value=50.0 childCount=2\n  bar2 (30.0)\n", topNDimsResult[1].ToString());

        // test getTopDims(10, 10) and expect same results from getAllDims(10)
        IList<FacetResult> allDimsResults = facets.GetTopDims(10, 10);
        AssertEquals(results, allDimsResults);

        // test getTopDims(0, 1)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopDims(0, 1));

        // test getTopDims(1, 0) with topNChildren = 0
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopDims(1, 0));

        IOUtils.Dispose(searcher.IndexReader, taxoReader, dir, taxoDir);
    }

    public virtual void TestWrongIndexFieldName()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // Writes facet ords to a separate directory from the
        // main index:
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetIndexFieldName("a", "$facets2");

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new NumericDocValuesField("num", 10));
        doc.Add(new FacetField("a", "foo1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());
        writer.Dispose();

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);
        taxoWriter.Dispose();

        FacetsCollector c = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new TaxonomyFacetFloatAssociations(taxoReader, config, c, AssociationAggregationFunction.Sum, DoubleValuesSource.FromIntField("num"));

        // Ask for top 10 labels for any dims that have counts:
        IList<FacetResult> results = facets.GetAllDims(10);
        AssertTrue(results.IsEmpty());

        // test default implementation of getTopDims
        IList<FacetResult> topDimsResults = facets.GetTopDims(10, 10);
        AssertTrue(topDimsResults.IsEmpty());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetSpecificValue("a"));

        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(10, "a"));

        IOUtils.Dispose(searcher.IndexReader, taxoReader, dir, taxoDir);
    }

    public virtual void TestScoreAggregator()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        IndexWriter iw = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));

        FacetsConfig config = new FacetsConfig();

        for (int i = AtLeast(30); i > 0; --i)
        {
            Document doc = new Document();
            if (Random().NextBoolean())
            { // don't match all documents
                doc.Add(new StringField("f", "v", Field.Store.No));
            }

            doc.Add(new FacetField("dim", "a"));
            iw.AddDocument(config.Build(taxoWriter, doc));
        }

        DirectoryReader r = DirectoryReader.Open(iw);
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        BoostQuery csq = new BoostQuery(new ConstantScoreQuery(MatchAllDocsQuery.Instance), 2F);

        FacetsCollectorManager.FacetsResult facetsResult = FacetsCollectorManager.Search(NewSearcher(r), csq, 10, new FacetsCollectorManager(true));
        TopDocs td = facetsResult.TopDocs;
        FacetsCollector fc = facetsResult.FacetsCollector;
        AssertTrue(fc.KeepScores);

        // Test SUM:
        Facets facets = new TaxonomyFacetFloatAssociations(taxoReader, config, fc, AssociationAggregationFunction.Sum, DoubleValuesSource.Scores);
        int expected = (int)(csq.Boost * td.TotalHits.Value);
        AssertEquals(expected, facets.GetSpecificValue("dim", "a").IntValue);

        // Test MAX:
        facets = new TaxonomyFacetFloatAssociations(taxoReader, config, fc, AssociationAggregationFunction.Max, DoubleValuesSource.Scores);
        expected = (int)csq.Boost;
        AssertEquals(expected, facets.GetSpecificValue("dim", "a").IntValue);

        iw.Dispose();
        IOUtils.Dispose(taxoWriter, taxoReader, taxoDir, r, indexDir);
    }

    public virtual void TestNoScore()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        IndexWriter iw = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FacetsConfig config = new FacetsConfig();
        for (int i = 0; i < 4; i++)
        {
            Document doc = new Document();
            doc.Add(new NumericDocValuesField("price", (i + 1)));
            doc.Add(new FacetField("a", JavaText.Format(i % 2)));
            iw.AddDocument(config.Build(taxoWriter, doc));
        }

        DirectoryReader r = DirectoryReader.Open(iw);
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        FacetsCollector sfc = NewSearcher(r).Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        // Test SUM:
        Facets facets = new TaxonomyFacetFloatAssociations(taxoReader, config, sfc, AssociationAggregationFunction.Sum, DoubleValuesSource.FromLongField("price"));
        AssertEquals("dim=a path=[] value=10.0 childCount=2\n  1 (6.0)\n  0 (4.0)\n", facets.GetTopChildren(10, "a").ToString());

        // Test MAX:
        facets = new TaxonomyFacetFloatAssociations(taxoReader, config, sfc, AssociationAggregationFunction.Max, DoubleValuesSource.FromLongField("price"));
        AssertEquals("dim=a path=[] value=4.0 childCount=2\n  1 (4.0)\n  0 (3.0)\n", facets.GetTopChildren(10, "a").ToString());

        iw.Dispose();
        IOUtils.Dispose(taxoWriter, taxoReader, taxoDir, r, indexDir);
    }

    public virtual void TestWithScore()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        IndexWriter iw = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));

        FacetsConfig config = new FacetsConfig();

        // Add a doc without the price field to exercise the bug found in LUCENE-10491:
        Document doc = new Document();
        iw.AddDocument(config.Build(taxoWriter, doc));

        for (int i = 0; i < 4; i++)
        {
            doc = new Document();
            doc.Add(new NumericDocValuesField("price", (i + 1)));
            doc.Add(new FacetField("a", JavaText.Format(i % 2)));
            iw.AddDocument(config.Build(taxoWriter, doc));
        }

        DirectoryReader r = DirectoryReader.Open(iw);
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        // score documents by their 'price' field - makes asserting the correct counts for the
        // categories easier
        Query q = new FunctionQuery(new LongFieldSource("price"));
        FacetsCollector fc = FacetsCollectorManager.Search(NewSearcher(r), q, 10, new FacetsCollectorManager(true)).FacetsCollector;
        AssertTrue(fc.KeepScores);

        // Test SUM:
        Facets facets = new TaxonomyFacetFloatAssociations(taxoReader, config, fc, AssociationAggregationFunction.Sum, DoubleValuesSource.Scores);
        AssertEquals("dim=a path=[] value=10.0 childCount=2\n  1 (6.0)\n  0 (4.0)\n", facets.GetTopChildren(10, "a").ToString());

        // Test MAX:
        facets = new TaxonomyFacetFloatAssociations(taxoReader, config, fc, AssociationAggregationFunction.Max, DoubleValuesSource.Scores);
        AssertEquals("dim=a path=[] value=4.0 childCount=2\n  1 (4.0)\n  0 (3.0)\n", facets.GetTopChildren(10, "a").ToString());

        iw.Dispose();
        IOUtils.Dispose(taxoWriter, taxoReader, taxoDir, r, indexDir);
    }

    public virtual void TestRollupValues()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        IndexWriter iw = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("a", true);
        // config.setRequireDimCount("a", true);
        for (int i = 0; i < 4; i++)
        {
            Document doc = new Document();
            doc.Add(new NumericDocValuesField("price", (i + 1)));
            doc.Add(new FacetField("a", JavaText.Format(i % 2), "1"));
            iw.AddDocument(config.Build(taxoWriter, doc));
        }

        DirectoryReader r = DirectoryReader.Open(iw);
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        FacetsCollector sfc = NewSearcher(r).Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
        // Test SUM:
        Facets facets = new TaxonomyFacetFloatAssociations(taxoReader, config, sfc, AssociationAggregationFunction.Sum, DoubleValuesSource.FromLongField("price"));
        AssertEquals("dim=a path=[] value=10.0 childCount=2\n  1 (6.0)\n  0 (4.0)\n", facets.GetTopChildren(10, "a").ToString());

        // Test MAX:
        facets = new TaxonomyFacetFloatAssociations(taxoReader, config, sfc, AssociationAggregationFunction.Max, DoubleValuesSource.FromLongField("price"));
        AssertEquals("dim=a path=[] value=4.0 childCount=2\n  1 (4.0)\n  0 (3.0)\n", facets.GetTopChildren(10, "a").ToString());

        iw.Dispose();
        IOUtils.Dispose(taxoWriter, taxoReader, taxoDir, r, indexDir);
    }

    // LUCENE-10495
    public virtual void TestChildrenAndSiblingsLoaded()
    {
        bool[] shouldLoad = new bool[] { false, true };
        foreach (bool load in shouldLoad)
        {
            Directory indexDir = NewDirectory();
            Directory taxoDir = NewDirectory();

            DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
            IndexWriter iw = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
            FacetsConfig config = new FacetsConfig();

            config.SetHierarchical("a", true);
            config.SetMultiValued("a", load == false);
            config.SetRequireDimCount("a", true);

            Document doc = new Document();
            doc.Add(new FacetField("a", "1", "2"));
            iw.AddDocument(config.Build(taxoWriter, doc));

            DirectoryReader r = DirectoryReader.Open(iw);
            DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

            FacetsCollector sfc = NewSearcher(r).Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

            TaxonomyFacets facets = new TaxonomyFacetFloatAssociations(taxoReader, config, sfc, AssociationAggregationFunction.Max, DoubleValuesSource.FromLongField("price"));

            AssertEquals(load, facets.ChildrenLoaded());
            AssertEquals(load, facets.SiblingsLoaded());

            iw.Dispose();
            IOUtils.Dispose(taxoWriter, taxoReader, taxoDir, r, indexDir);
        }
    }

    public virtual void TestCountAndSumScore()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        IndexWriter iw = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FacetsConfig config = new FacetsConfig();
        config.SetIndexFieldName("b", "$b");

        for (int i = AtLeast(30); i > 0; --i)
        {
            Document doc = new Document();
            doc.Add(new StringField("f", "v", Field.Store.No));
            doc.Add(new FacetField("a", "1"));
            doc.Add(new FacetField("b", "1"));
            iw.AddDocument(config.Build(taxoWriter, doc));
        }

        DirectoryReader r = DirectoryReader.Open(iw);
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        FacetsCollector fc = FacetsCollectorManager.Search(NewSearcher(r), MatchAllDocsQuery.Instance, 10, new FacetsCollectorManager(true)).FacetsCollector;
        AssertTrue(fc.KeepScores);

        Facets facets1 = GetTaxonomyFacetCounts(taxoReader, config, fc);
        Facets facets2 = new TaxonomyFacetFloatAssociations("$b", taxoReader, config, fc, AssociationAggregationFunction.Sum, DoubleValuesSource.Scores);

        AssertEquals(r.MaxDoc, facets1.GetTopChildren(10, "a").Value.IntValue);
        AssertEquals(r.MaxDoc, facets2.GetTopChildren(10, "b").Value.DoubleValue, 1E-10);
        iw.Dispose();
        IOUtils.Dispose(taxoWriter, taxoReader, taxoDir, r, indexDir);
    }

    public virtual void TestRandom()
    {
        string[] tokens = GetRandomTokens(10);
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        RandomIndexWriter w = new RandomIndexWriter(Random(), indexDir);
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir);
        FacetsConfig config = new FacetsConfig();
        int numDocs = AtLeast(1000);
        int numDims = TestUtil.NextInt(Random(), 1, 7);
        IList<TestDoc> testDocs = GetRandomDocs(tokens, numDocs, numDims);
        foreach (TestDoc testDoc in testDocs)
        {
            Document doc = new Document();
            doc.Add(NewStringField("content", testDoc.Content, Field.Store.No));
            testDoc.Value = Random().NextFloat();
            doc.Add(new FloatDocValuesField("value", testDoc.Value));
            for (int j = 0; j < numDims; j++)
            {
                if (testDoc.Dims[j] != null)
                {
                    doc.Add(new FacetField("dim" + j, testDoc.Dims[j]));
                }
            }

            w.AddDocument(config.Build(tw, doc));
        }

        // NRT open
        IndexSearcher searcher = NewSearcher(w.GetReader());

        // NRT open
        TaxonomyReader tr = new DirectoryTaxonomyReader(tw);

        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            string searchToken = tokens[Random().NextInt(tokens.Length)];
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter content=" + searchToken);
            }

            FacetsCollector fc = FacetsCollectorManager.Search(searcher, new TermQuery(new Term("content", searchToken)), 10, new FacetsCollectorManager()).FacetsCollector;

            CheckResults(numDims, testDocs, searchToken, tr, config, fc, DoubleValuesSource.FromFloatField("value"), AssociationAggregationFunction.Sum);
            CheckResults(numDims, testDocs, searchToken, tr, config, fc, DoubleValuesSource.FromFloatField("value"), AssociationAggregationFunction.Max);
        }

        w.Dispose();
        IOUtils.Dispose(tw, searcher.IndexReader, tr, indexDir, taxoDir);
    }

    private void CheckResults(int numDims, IList<TestDoc> testDocs, string searchToken, TaxonomyReader taxoReader, FacetsConfig facetsConfig, FacetsCollector facetsCollector, DoubleValuesSource valuesSource, AssociationAggregationFunction aggregationFunction)
    {
        // Slow, yet hopefully bug-free, faceting:
        Dictionary<string, float>[] expectedValues = new Dictionary<string, float>[numDims];
        for (int i = 0; i < numDims; i++)
        {
            expectedValues[i] = new Dictionary<string, float>();
        }

        foreach (TestDoc doc in testDocs)
        {
            if (doc.Content.Equals(searchToken))
            {
                for (int j = 0; j < numDims; j++)
                {
                    if (doc.Dims[j] != null)
                    {
                        if (!expectedValues[j].TryGetValue(doc.Dims[j], out float v))
                        {
                            expectedValues[j].Put(doc.Dims[j], doc.Value);
                        }
                        else
                        {
                            float newValue = aggregationFunction.Aggregate(v, doc.Value);
                            expectedValues[j].Put(doc.Dims[j], newValue);
                        }
                    }
                }
            }
        }

        IList<FacetResult> expected = new List<FacetResult>();
        for (int i = 0; i < numDims; i++)
        {
            IList<LabelAndValue> labelValues = new List<LabelAndValue>();
            float aggregatedValue = 0;
            foreach (KeyValuePair<string, float> ent in expectedValues[i].GetEntrySet())
            {
                labelValues.Add(new LabelAndValue(ent.Key, ent.Value));
                aggregatedValue = aggregationFunction.Aggregate(aggregatedValue, ent.Value);
            }

            SortLabelValues(labelValues);
            if (aggregatedValue > 0)
            {
                expected.Add(new FacetResult("dim" + i, new string[0], aggregatedValue, labelValues.ToArray(), labelValues.Count));
            }
        }

        // Sort by highest value, tie break by value:
        SortFacetResults(expected);

        Facets facets = new TaxonomyFacetFloatAssociations(taxoReader, facetsConfig, facetsCollector, aggregationFunction, valuesSource);

        IList<FacetResult> actual = facets.GetAllDims(10);

        // test default implementation of getTopDims
        if (actual.Count > 0)
        {
            IList<FacetResult> topDimsResults1 = facets.GetTopDims(1, 10);
            AssertEquals(actual[0], topDimsResults1[0]);
        }

        // Messy: fixup ties
        SortTies(actual);

        if (Verbose)
        {
            JavaSystem.Out.Println("expected=\n" + expected);
            JavaSystem.Out.Println("actual=\n" + actual);
        }

        AssertFloatValuesEquals(expected, actual);
    }
}
