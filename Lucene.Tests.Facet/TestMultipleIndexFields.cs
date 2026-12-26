using Lucene.Documents;
using Lucene.Facet.Taxonomy;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Util;

namespace Lucene.Facet;

public class TestMultipleIndexFields : FacetTestCase
{
    private static readonly FacetField[] Categories = new FacetField[] { new FacetField("Author", "Mark Twain"), new FacetField("Author", "Stephen King"), new FacetField("Author", "Kurt Vonnegut"), new FacetField("Band", "Rock & Pop", "The Beatles"), new FacetField("Band", "Punk", "The Ramones"), new FacetField("Band", "Rock & Pop", "U2"), new FacetField("Band", "Rock & Pop", "REM"), new FacetField("Band", "Rock & Pop", "Dave Matthews Band"), new FacetField("Composer", "Bach") };

    private FacetsConfig Config
    {
        get
        {
            FacetsConfig config = new FacetsConfig();
            config.SetHierarchical("Band", true);
            return config;
        }
    }

    public virtual void TestDefault()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // create and open an index writer
        RandomIndexWriter iw = new RandomIndexWriter(Random(), indexDir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        // create and open a taxonomy writer
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);
        FacetsConfig config = Config;

        SeedIndex(tw, iw, config);

        IndexReader ir = iw.GetReader();
        tw.Commit();

        // prepare index reader and taxonomy.
        TaxonomyReader tr = new DirectoryTaxonomyReader(taxoDir);

        // prepare searcher to search against
        IndexSearcher searcher = NewSearcher(ir);

        FacetsCollector sfc = PerformSearch(searcher);

        // Obtain facets results and hand-test them
        AssertCorrectResults(GetTaxonomyFacetCounts(tr, config, sfc));

        AssertOrdinalsExist("$facets", ir);

        iw.Dispose();
        IOUtils.Dispose(tr, ir, tw, indexDir, taxoDir);
    }

    public virtual void TestCustom()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // create and open an index writer
        RandomIndexWriter iw = new RandomIndexWriter(Random(), indexDir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        // create and open a taxonomy writer
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = Config;
        config.SetIndexFieldName("Author", "$author");
        SeedIndex(tw, iw, config);

        IndexReader ir = iw.GetReader();
        tw.Commit();

        // prepare index reader and taxonomy.
        TaxonomyReader tr = new DirectoryTaxonomyReader(taxoDir);

        // prepare searcher to search against
        IndexSearcher searcher = NewSearcher(ir);

        FacetsCollector sfc = PerformSearch(searcher);

        Dictionary<string, Facets> facetsMap = new Dictionary<string, Facets>();
        facetsMap.Put("Author", GetTaxonomyFacetCounts(tr, config, sfc, "$author"));
        Facets facets = new MultiFacets(facetsMap, GetTaxonomyFacetCounts(tr, config, sfc));

        // Obtain facets results and hand-test them
        AssertCorrectResults(facets);

        AssertOrdinalsExist("$facets", ir);
        AssertOrdinalsExist("$author", ir);

        iw.Dispose();
        IOUtils.Dispose(tr, ir, tw, indexDir, taxoDir);
    }

    public virtual void TestTwoCustomsSameField()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // create and open an index writer
        RandomIndexWriter iw = new RandomIndexWriter(Random(), indexDir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        // create and open a taxonomy writer
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = Config;
        config.SetIndexFieldName("Band", "$music");
        config.SetIndexFieldName("Composer", "$music");
        SeedIndex(tw, iw, config);

        IndexReader ir = iw.GetReader();
        tw.Commit();

        // prepare index reader and taxonomy.
        TaxonomyReader tr = new DirectoryTaxonomyReader(taxoDir);

        // prepare searcher to search against
        IndexSearcher searcher = NewSearcher(ir);

        FacetsCollector sfc = PerformSearch(searcher);

        Dictionary<string, Facets> facetsMap = new Dictionary<string, Facets>();
        Facets facets2 = GetTaxonomyFacetCounts(tr, config, sfc, "$music");
        facetsMap.Put("Band", facets2);
        facetsMap.Put("Composer", facets2);
        Facets facets = new MultiFacets(facetsMap, GetTaxonomyFacetCounts(tr, config, sfc));

        // Obtain facets results and hand-test them
        AssertCorrectResults(facets);

        AssertOrdinalsExist("$facets", ir);
        AssertOrdinalsExist("$music", ir);
        AssertOrdinalsExist("$music", ir);

        iw.Dispose();
        IOUtils.Dispose(tr, ir, tw, indexDir, taxoDir);
    }

    private void AssertOrdinalsExist(string field, IndexReader ir)
    {
        foreach (LeafReaderContext context in ir.Leaves)
        {
            LeafReader r = context.Reader;
            if (r.GetSortedNumericDocValues(field) != null)
            {
                return; // not all segments must have this DocValues
            }
        }

        Fail("no ordinals found for " + field);
    }

    public virtual void TestDifferentFieldsAndText()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // create and open an index writer
        RandomIndexWriter iw = new RandomIndexWriter(Random(), indexDir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        // create and open a taxonomy writer
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = Config;
        config.SetIndexFieldName("Band", "$bands");
        config.SetIndexFieldName("Composer", "$composers");
        SeedIndex(tw, iw, config);

        IndexReader ir = iw.GetReader();
        tw.Commit();

        // prepare index reader and taxonomy.
        TaxonomyReader tr = new DirectoryTaxonomyReader(taxoDir);

        // prepare searcher to search against
        IndexSearcher searcher = NewSearcher(ir);

        FacetsCollector sfc = PerformSearch(searcher);

        Dictionary<string, Facets> facetsMap = new Dictionary<string, Facets>();
        facetsMap.Put("Band", GetTaxonomyFacetCounts(tr, config, sfc, "$bands"));
        facetsMap.Put("Composer", GetTaxonomyFacetCounts(tr, config, sfc, "$composers"));
        Facets facets = new MultiFacets(facetsMap, GetTaxonomyFacetCounts(tr, config, sfc));

        // Obtain facets results and hand-test them
        AssertCorrectResults(facets);
        AssertOrdinalsExist("$facets", ir);
        AssertOrdinalsExist("$bands", ir);
        AssertOrdinalsExist("$composers", ir);

        iw.Dispose();
        IOUtils.Dispose(tr, ir, tw, indexDir, taxoDir);
    }

    public virtual void TestSomeSameSomeDifferent()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // create and open an index writer
        RandomIndexWriter iw = new RandomIndexWriter(Random(), indexDir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        // create and open a taxonomy writer
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = Config;
        config.SetIndexFieldName("Band", "$music");
        config.SetIndexFieldName("Composer", "$music");
        config.SetIndexFieldName("Author", "$literature");
        SeedIndex(tw, iw, config);

        IndexReader ir = iw.GetReader();
        tw.Commit();

        // prepare index reader and taxonomy.
        TaxonomyReader tr = new DirectoryTaxonomyReader(taxoDir);

        // prepare searcher to search against
        IndexSearcher searcher = NewSearcher(ir);

        FacetsCollector sfc = PerformSearch(searcher);

        Dictionary<string, Facets> facetsMap = new Dictionary<string, Facets>();
        Facets facets2 = GetTaxonomyFacetCounts(tr, config, sfc, "$music");
        facetsMap.Put("Band", facets2);
        facetsMap.Put("Composer", facets2);
        facetsMap.Put("Author", GetTaxonomyFacetCounts(tr, config, sfc, "$literature"));
        Facets facets = new MultiFacets(facetsMap, GetTaxonomyFacetCounts(tr, config, sfc));

        // Obtain facets results and hand-test them
        AssertCorrectResults(facets);
        AssertOrdinalsExist("$music", ir);
        AssertOrdinalsExist("$literature", ir);

        iw.Dispose();
        IOUtils.Dispose(tr, ir, iw, tw, indexDir, taxoDir);
    }

    private void AssertCorrectResults(Facets facets)
    {
        AssertEquals(5, facets.GetSpecificValue("Band"));
        AssertEquals("dim=Band path=[] value=5 childCount=2\n  Rock & Pop (4)\n  Punk (1)\n", facets.GetTopChildren(10, "Band").ToString());
        AssertFacetResult(facets.GetAllChildren("Band"), "Band", new string[0], 2, 5, new LabelAndValue("Punk", 1), new LabelAndValue("Rock & Pop", 4));
        AssertEquals("dim=Band path=[Rock & Pop] value=4 childCount=4\n  The Beatles (1)\n  U2 (1)\n  REM (1)\n  Dave Matthews Band (1)\n", facets.GetTopChildren(10, "Band", "Rock & Pop").ToString());
        AssertFacetResult(facets.GetAllChildren("Band", "Rock & Pop"), "Band", new string[] { "Rock & Pop" }, 4, 4, new LabelAndValue("Dave Matthews Band", 1), new LabelAndValue("REM", 1), new LabelAndValue("The Beatles", 1), new LabelAndValue("U2", 1));

        AssertEquals("dim=Author path=[] value=3 childCount=3\n  Mark Twain (1)\n  Stephen King (1)\n  Kurt Vonnegut (1)\n", facets.GetTopChildren(10, "Author").ToString());
        AssertFacetResult(facets.GetAllChildren("Author"), "Author", new string[0], 3, 3, new LabelAndValue("Kurt Vonnegut", 1), new LabelAndValue("Mark Twain", 1), new LabelAndValue("Stephen King", 1));
    }

    private FacetsCollector PerformSearch(IndexSearcher searcher)
    {
        return FacetsCollectorManager.Search(searcher, MatchAllDocsQuery.Instance, 10, new FacetsCollectorManager()).FacetsCollector;
    }

    private void SeedIndex(ITaxonomyWriter tw, RandomIndexWriter iw, FacetsConfig config)
    {
        foreach (FacetField ff in Categories)
        {
            Document doc = new Document();
            doc.Add(ff);
            doc.Add(new TextField("content", "alpha", Field.Store.Yes));
            iw.AddDocument(config.Build(tw, doc));
        }
    }
}
