using Lucene.Documents;
using Lucene.Facet.Taxonomy;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Util;

namespace Lucene.Facet;

public class TestDrillDownQuery : FacetTestCase
{
    private static IndexReader reader;
    private static DirectoryTaxonomyReader taxo;
    private static Directory dir;
    private static Directory taxoDir;
    private static FacetsConfig config;

    [AfterClass]
    public static void AfterClassDrillDownQueryTest()
    {
        IOUtils.Dispose(reader, taxo, dir, taxoDir);
        reader = null;
        taxo = null;
        dir = null;
        taxoDir = null;
        config = null;
    }

    [BeforeClass]
    public static void BeforeClassDrillDownQueryTest()
    {
        dir = NewDirectory();
        Random r = Random();
        RandomIndexWriter writer = new RandomIndexWriter(r, dir, NewIndexWriterConfig(new MockAnalyzer(r, MockTokenizer.Keyword, false)));

        taxoDir = NewDirectory();
        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        config = new FacetsConfig();

        // Randomize the per-dim config:
        config.SetHierarchical("a", Random().NextBoolean());
        config.SetMultiValued("a", Random().NextBoolean());
        if (Random().NextBoolean())
        {
            config.SetIndexFieldName("a", "$a");
        }

        config.SetRequireDimCount("a", true);

        config.SetHierarchical("b", Random().NextBoolean());
        config.SetMultiValued("b", Random().NextBoolean());
        if (Random().NextBoolean())
        {
            config.SetIndexFieldName("b", "$b");
        }

        config.SetRequireDimCount("b", true);

        for (int i = 0; i < 100; i++)
        {
            Document doc = new Document();
            if (i % 2 == 0)
            { // 50
                doc.Add(new TextField("content", "foo", Field.Store.No));
            }

            if (i % 3 == 0)
            { // 33
                doc.Add(new TextField("content", "bar", Field.Store.No));
            }

            if (i % 4 == 0)
            { // 25
                if (r.NextBoolean())
                {
                    doc.Add(new FacetField("a", "1"));
                }
                else
                {
                    doc.Add(new FacetField("a", "2"));
                }
            }

            if (i % 5 == 0)
            { // 20
                doc.Add(new FacetField("b", "1"));
            }

            writer.AddDocument(config.Build(taxoWriter, doc));
        }

        taxoWriter.Dispose();
        reader = writer.GetReader();
        writer.Dispose();

        taxo = new DirectoryTaxonomyReader(taxoDir);
    }

    public virtual void TestAndOrs()
    {
        IndexSearcher searcher = NewSearcher(reader);

        // test (a/1 OR a/2) AND b/1
        DrillDownQuery q = new DrillDownQuery(config);
        q.Add("a", "1");
        q.Add("a", "2");
        q.Add("b", "1");
        TopDocs docs = searcher.Search(q, 100);
        AssertEquals(5, docs.TotalHits.Value);
    }

    public virtual void TestQuery()
    {
        IndexSearcher searcher = NewSearcher(reader);

        // Making sure the query yields 25 documents with the facet "a"
        DrillDownQuery q = new DrillDownQuery(config);
        q.Add("a");
        QueryUtils.Check(q);
        TopDocs docs = searcher.Search(q, 100);
        AssertEquals(25, docs.TotalHits.Value);

        // Making sure the query yields 5 documents with the facet "b" and the
        // previous (facet "a") query as a base query
        DrillDownQuery q2 = new DrillDownQuery(config, q);
        q2.Add("b");
        docs = searcher.Search(q2, 100);
        AssertEquals(5, docs.TotalHits.Value);

        // Making sure that a query of both facet "a" and facet "b" yields 5 results
        DrillDownQuery q3 = new DrillDownQuery(config);
        q3.Add("a");
        q3.Add("b");
        docs = searcher.Search(q3, 100);

        AssertEquals(5, docs.TotalHits.Value);
        // Check that content:foo (which yields 50% results) and facet/b (which yields 20%)
        // would gather together 10 results (10%..)
        Query fooQuery = new TermQuery(new Term("content", "foo"));
        DrillDownQuery q4 = new DrillDownQuery(config, fooQuery);
        q4.Add("b");
        docs = searcher.Search(q4, 100);
        AssertEquals(10, docs.TotalHits.Value);
    }

    public virtual void TestQueryImplicitDefaultParams()
    {
        IndexSearcher searcher = NewSearcher(reader);

        // Create the base query to start with
        DrillDownQuery q = new DrillDownQuery(config);
        q.Add("a");

        // Making sure the query yields 5 documents with the facet "b" and the
        // previous (facet "a") query as a base query
        DrillDownQuery q2 = new DrillDownQuery(config, q);
        q2.Add("b");
        TopDocs docs = searcher.Search(q2, 100);
        AssertEquals(5, docs.TotalHits.Value);

        // Check that content:foo (which yields 50% results) and facet/b (which yields 20%)
        // would gather together 10 results (10%..)
        Query fooQuery = new TermQuery(new Term("content", "foo"));
        DrillDownQuery q4 = new DrillDownQuery(config, fooQuery);
        q4.Add("b");
        docs = searcher.Search(q4, 100);
        AssertEquals(10, docs.TotalHits.Value);
    }

    public virtual void TestZeroLimit()
    {
        IndexSearcher searcher = NewSearcher(reader);
        DrillDownQuery q = new DrillDownQuery(config);
        q.Add("b", "1");
        int limit = 0;

        FacetsCollector facetCollector = FacetsCollectorManager.Search(searcher, q, limit, new FacetsCollectorManager()).FacetsCollector;
        Facets facets = GetTaxonomyFacetCounts(taxo, config, facetCollector, config.GetDimConfig("b").IndexFieldName);
        AssertNotNull(facets.GetTopChildren(10, "b"));
    }

    public virtual void TestScoring()
    {
        // verify that drill-down queries do not modify scores
        IndexSearcher searcher = NewSearcher(reader);

        float[] scores = new float[reader.MaxDoc];

        Query q = new TermQuery(new Term("content", "foo"));
        TopDocs docs = searcher.Search(q, reader.MaxDoc); // fetch all available docs to this query
        foreach (ScoreDoc sd in docs.ScoreDocs)
        {
            scores[sd.Doc] = sd.Score;
        }

        // create a drill-down query with category "a", scores should not change
        DrillDownQuery q2 = new DrillDownQuery(config, q);
        q2.Add("a");
        docs = searcher.Search(q2, reader.MaxDoc); // fetch all available docs to this query
        foreach (ScoreDoc sd in docs.ScoreDocs)
        {
            AssertEquals("score of doc=" + sd.Doc + " modified", scores[sd.Doc], sd.Score, 0F);
        }
    }

    public virtual void TestScoringNoBaseQuery()
    {
        // verify that drill-down queries (with no base query) returns 0.0 score
        IndexSearcher searcher = NewSearcher(reader);

        DrillDownQuery q = new DrillDownQuery(config);
        q.Add("a");
        TopDocs docs = searcher.Search(q, reader.MaxDoc); // fetch all available docs to this query
        foreach (ScoreDoc sd in docs.ScoreDocs)
        {
            AssertEquals(0F, sd.Score, 0F);
        }
    }

    public virtual void TestTermNonDefault()
    {
        string aField = config.GetDimConfig("a").IndexFieldName;
        Term termA = DrillDownQuery.Term(aField, "a");
        AssertEquals(new Term(aField, "a"), termA);

        string bField = config.GetDimConfig("b").IndexFieldName;
        Term termB = DrillDownQuery.Term(bField, "b");
        AssertEquals(new Term(bField, "b"), termB);
    }

    public virtual void TestClone()
    {
        DrillDownQuery q = new DrillDownQuery(config, MatchAllDocsQuery.Instance);
        q.Add("a");

        DrillDownQuery clone = q.Clone();
        clone.Add("b");

        AssertFalse("query wasn't cloned: source=" + q + " clone=" + clone, q.ToString().Equals(clone.ToString()));
    }

    public virtual void TestNoDrillDown()
    {
        Query @base = MatchAllDocsQuery.Instance;
        DrillDownQuery q = new DrillDownQuery(config, @base);
        IndexSearcher searcher = NewSearcher(reader);
        Query rewrite = q.Rewrite(searcher).Rewrite(searcher);
        AssertEquals(@base, rewrite);
    }

    public virtual void TestSkipDrillDownTermsIndexing()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Keyword, false)));
        Directory taxoDir = NewDirectory();
        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        FacetsConfig config = new FacetsConfig();
        config.SetDrillDownTermsIndexing("a", FacetsConfig.DrillDownTermsIndexing.FullPathOnly);
        config.SetDrillDownTermsIndexing("b", FacetsConfig.DrillDownTermsIndexing.FullPathOnly);

        Document doc = new Document();
        doc.Add(new FacetField("a", "1"));
        doc.Add(new FacetField("b", "2"));
        writer.AddDocument(config.Build(taxoWriter, doc));
        taxoWriter.Dispose();

        IndexReader reader = writer.GetReader();
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IndexSearcher searcher = NewSearcher(reader);

        DrillDownQuery q = new DrillDownQuery(config);
        q.Add("a");
        // no hits because we disabled dimension drill down completely
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("a", "1");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("b");
        // no hits because we disabled dimension drill down completely
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("b", "2");
        AssertEquals(1, searcher.Count(q));

        IOUtils.Dispose(taxoReader, reader, writer, dir, taxoDir);
    }

    public virtual void TestDrillDownTermsDifferentOptions()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Keyword, false)));
        Directory taxoDir = NewDirectory();
        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("a", true);
        config.SetHierarchical("b", true);
        config.SetHierarchical("c", true);
        config.SetHierarchical("d", true);
        config.SetHierarchical("e", true);
        config.SetDrillDownTermsIndexing("a", FacetsConfig.DrillDownTermsIndexing.None);
        config.SetDrillDownTermsIndexing("b", FacetsConfig.DrillDownTermsIndexing.FullPathOnly);
        config.SetDrillDownTermsIndexing("c", FacetsConfig.DrillDownTermsIndexing.AllPathsNoDim);
        config.SetDrillDownTermsIndexing("d", FacetsConfig.DrillDownTermsIndexing.DimensionAndFullPath);
        config.SetDrillDownTermsIndexing("e", FacetsConfig.DrillDownTermsIndexing.All);
        config.SetDrillDownTermsIndexing("f", FacetsConfig.DrillDownTermsIndexing.None);
        config.SetIndexFieldName("f", "facet-for-f");

        Document doc = new Document();
        doc.Add(new FacetField("a", "a1", "a2", "a3"));
        doc.Add(new FacetField("b", "b1", "b2", "b3"));
        doc.Add(new FacetField("c", "c1", "c2", "c3"));
        doc.Add(new FacetField("d", "d1", "d2", "d3"));
        doc.Add(new FacetField("e", "e1", "e2", "e3"));
        doc.Add(new IntAssociationFacetField(5, "f", "f1"));
        writer.AddDocument(config.Build(taxoWriter, doc));
        taxoWriter.Dispose();

        IndexReader reader = writer.GetReader();
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IndexSearcher searcher = NewSearcher(reader);

        // Verifies for FacetsConfig.DrillDownTermsIndexing.NONE option
        DrillDownQuery q = new DrillDownQuery(config);
        q.Add("a");
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("a", "a1");
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("a", "a1", "a2");
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("a", "a1", "a2", "a3");
        AssertEquals(0, searcher.Count(q));

        // Verifies for FacetsConfig.DrillDownTermsIndexing.FULL_PATH_ONLY option
        q = new DrillDownQuery(config);
        q.Add("b");
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("b", "b1");
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("b", "b1", "b2");
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("b", "b1", "b2", "b3");
        AssertEquals(1, searcher.Count(q));

        // Verifies for FacetsConfig.DrillDownTermsIndexing.ALL_PATHS_NO_DIM option
        q = new DrillDownQuery(config);
        q.Add("c");
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("c", "c1");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("c", "c1", "c2");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("c", "c1", "c2", "c3");
        AssertEquals(1, searcher.Count(q));

        // Verifies for FacetsConfig.DrillDownTermsIndexing.DIMENSION_AND_FULL_PATH option
        q = new DrillDownQuery(config);
        q.Add("d");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("d", "d1");
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("d", "d1", "d2");
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("d", "d1", "d2", "d3");
        AssertEquals(1, searcher.Count(q));

        // Verifies for FacetsConfig.DrillDownTermsIndexing.ALL option
        q = new DrillDownQuery(config);
        q.Add("e");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("e", "e1");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("e", "e1", "e2");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("e", "e1", "e2", "e3");
        AssertEquals(1, searcher.Count(q));

        // Verifies for FacetsConfig.DrillDownTermsIndexing.DIMENSION_AND_FULL_PATH option with
        // IntAssociationFacetField
        q = new DrillDownQuery(config);
        q.Add("f");
        AssertEquals(0, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("f", "f1");
        AssertEquals(0, searcher.Count(q));

        IOUtils.Dispose(taxoReader, reader, writer, dir, taxoDir);
    }

    public virtual void TestDrillDownTermsDefaultWithHierarchicalSetting()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Keyword, false)));
        Directory taxoDir = NewDirectory();
        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("a", true);

        Document doc = new Document();
        doc.Add(new FacetField("a", "1", "2", "3"));
        doc.Add(new FacetField("b", "4"));
        writer.AddDocument(config.Build(taxoWriter, doc));
        taxoWriter.Dispose();

        IndexReader reader = writer.GetReader();
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IndexSearcher searcher = NewSearcher(reader);

        DrillDownQuery q = new DrillDownQuery(config);
        q.Add("a");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("a", "1");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("a", "1", "2");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("a", "1", "2", "3");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("b");
        AssertEquals(1, searcher.Count(q));

        q = new DrillDownQuery(config);
        q.Add("b", "4");
        AssertEquals(1, searcher.Count(q));

        IOUtils.Dispose(taxoReader, reader, writer, dir, taxoDir);
    }

    public virtual void TestGetDrillDownQueries()
    {
        DrillDownQuery q = new DrillDownQuery(config);
        q.Add("a", "1");
        q.Add("b", "1");

        Query[] drillDownQueries = q.DrillDownQueries;
        Query[] drillDownQueriesCopy = q.DrillDownQueries;

        if (Asserts.Enabled && !drillDownQueries.SequenceEqual(drillDownQueriesCopy))
            throw new InvalidOperationException("Arrays.Equals(drillDownQueries,drillDownQueriesCopy)");

        q.Add("c", "1");
        q.Add("a", "2");
        q.Add("a", "3");
        Query[] drillDownQueriesModified = q.DrillDownQueries;
        Query[] drillDownQueriesModifiedCopy = q.DrillDownQueries;

        // the cached builtDimQueries object is now stale
        if (Asserts.Enabled && !(drillDownQueriesModified.SequenceEqual(drillDownQueriesCopy) == false))
            throw new InvalidOperationException("Arrays.Equals(drillDownQueriesModified,drillDownQueriesCopy)==false");
        if (Asserts.Enabled && !drillDownQueriesModified.SequenceEqual(drillDownQueriesModifiedCopy))
            throw new InvalidOperationException("Arrays.Equals(drillDownQueriesModified,drillDownQueriesModifiedCopy)");
    }
}
