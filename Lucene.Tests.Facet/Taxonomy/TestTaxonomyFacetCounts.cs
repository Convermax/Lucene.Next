using System.Text;
using Lucene.Documents;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy;

public class TestTaxonomyFacetCounts : FacetTestCase
{
    public virtual void TestBasic()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // Writes facet ords to a separate directory from the
        // main index:
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("Publish Date", true);

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new FacetField("Author", "Bob"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "15"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "20"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2012", "1", "1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Susan"));
        doc.Add(new FacetField("Publish Date", "2012", "1", "7"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Frank"));
        doc.Add(new FacetField("Publish Date", "1999", "5", "5"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        Facets facets = GetAllFacets(FacetsConfig.DefaultIndexFieldName, searcher, taxoReader, config);

        // Publish Date is hierarchical, so we should have loaded all 3 int[]:
        AssertTrue(((TaxonomyFacets)facets).SiblingsLoaded());
        AssertTrue(((TaxonomyFacets)facets).ChildrenLoaded());

        Facets finalFacets = facets;
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => finalFacets.GetTopChildren(0, "Author"));

        // Retrieve & verify results:
        AssertEquals("dim=Publish Date path=[] value=5 childCount=3\n  2010 (2)\n  2012 (2)\n  1999 (1)\n", facets.GetTopChildren(10, "Publish Date").ToString());
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", facets.GetTopChildren(10, "Author").ToString());

        AssertFacetResult(facets.GetAllChildren("Publish Date"), "Publish Date", new string[0], 3, 5, new LabelAndValue("1999", 1), new LabelAndValue("2010", 2), new LabelAndValue("2012", 2));

        AssertFacetResult(facets.GetAllChildren("Author"), "Author", new string[0], 4, 5, new LabelAndValue("Bob", 1), new LabelAndValue("Frank", 1), new LabelAndValue("Lisa", 2), new LabelAndValue("Susan", 1));

        // test getAllDims
        IList<FacetResult> results = facets.GetAllDims(10);
        // test getTopDims(10, 10) and expect same results from getAllDims(10)
        IList<FacetResult> allTopDimsResults = facets.GetTopDims(10, 10);
        AssertEquals(results, allTopDimsResults);

        // Now user drills down on Publish Date/2010:
        DrillDownQuery q2 = new DrillDownQuery(config);
        q2.Add("Publish Date", "2010");
        FacetsCollector c = searcher.Search(q2, new FacetsCollectorManager());
        facets = new FastTaxonomyFacetCounts(taxoReader, config, c);
        AssertEquals("dim=Author path=[] value=2 childCount=2\n  Bob (1)\n  Lisa (1)\n", facets.GetTopChildren(10, "Author").ToString());

        AssertEquals(1, facets.GetSpecificValue("Author", "Lisa"));

        AssertNull(facets.GetTopChildren(10, "Non exitent dim"));

        // Smoke test PrintTaxonomyStats:
        MemoryStream bos = new MemoryStream();
        PrintTaxonomyStats.PrintStats(taxoReader, new StreamWriter(bos, Encoding.UTF8).WithFlush(), true);
        string result = bos.ToString(Encoding.UTF8);
        AssertTrue(result.Contains("/Author: 4 immediate children; 5 total categories"));
        AssertTrue(result.Contains("/Publish Date: 3 immediate children; 12 total categories"));
        // Make sure at least a few nodes of the tree came out:
        AssertTrue(result.Contains("  /1999"));
        AssertTrue(result.Contains("  /2012"));
        AssertTrue(result.Contains("      /20"));

        writer.Dispose();
        IOUtils.Dispose(taxoWriter, searcher.IndexReader, taxoReader, taxoDir, dir);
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
        doc.Add(new FacetField("a", "foo1"));
        doc.Add(new FacetField("b", "aar1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        doc = new Document();
        doc.Add(new FacetField("a", "foo2"));
        doc.Add(new FacetField("b", "bar1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        doc = new Document();
        doc.Add(new FacetField("a", "foo3"));
        doc.Add(new FacetField("b", "bar2"));
        doc.Add(new FacetField("c", "baz1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        Facets facets = GetAllFacets(FacetsConfig.DefaultIndexFieldName, searcher, taxoReader, config);

        // test getAllDims(0)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetAllDims(0));

        // Ask for top 10 labels for any dims that have counts:
        IList<FacetResult> results = facets.GetAllDims(10);

        AssertEquals(3, results.Count);
        AssertEquals("dim=a path=[] value=3 childCount=3\n  foo1 (1)\n  foo2 (1)\n  foo3 (1)\n", results[0].ToString());
        AssertEquals("dim=b path=[] value=3 childCount=3\n  aar1 (1)\n  bar1 (1)\n  bar2 (1)\n", results[1].ToString());
        AssertEquals("dim=c path=[] value=1 childCount=1\n  baz1 (1)\n", results[2].ToString());

        // test getAllDims with topN = 1, sort by dim names when values are equal
        IList<FacetResult> top1results = facets.GetAllDims(1);

        AssertEquals(3, results.Count);
        AssertEquals("dim=a path=[] value=3 childCount=3\n  foo1 (1)\n", top1results[0].ToString());
        AssertEquals("dim=b path=[] value=3 childCount=3\n  aar1 (1)\n", top1results[1].ToString());
        AssertEquals("dim=c path=[] value=1 childCount=1\n  baz1 (1)\n", top1results[2].ToString());

        // test default implementation of getTopDims
        IList<FacetResult> topNDimsResult = facets.GetTopDims(2, 1);
        AssertEquals(2, topNDimsResult.Count);
        AssertEquals("dim=a path=[] value=3 childCount=3\n  foo1 (1)\n", topNDimsResult[0].ToString());
        AssertEquals("dim=b path=[] value=3 childCount=3\n  aar1 (1)\n", topNDimsResult[1].ToString());

        // test getTopDims(10, 10) and expect same results from getAllDims(10)
        IList<FacetResult> allDimsResults = facets.GetTopDims(10, 10);
        AssertEquals(results, allDimsResults);

        // test getTopDims(0, 1)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopDims(0, 1));

        // test getTopDims(1, 0) with topNChildren = 0
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopDims(1, 0));

        writer.Dispose();
        IOUtils.Dispose(taxoWriter, searcher.IndexReader, taxoReader, taxoDir, dir);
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
        doc.Add(new FacetField("a", "foo1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        FacetsCollector c = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        // Uses default $facets field:
        Facets facets = new FastTaxonomyFacetCounts(taxoReader, config, c);

        // Ask for top 10 labels for any dims that have counts:
        IList<FacetResult> results = facets.GetAllDims(10);
        AssertTrue(results.IsEmpty());

        // test getTopDims(10, 10) and expect same results from getAllDims(10)
        IList<FacetResult> allTopDimsResults = facets.GetTopDims(10, 10);
        AssertEquals(results, allTopDimsResults);

        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetSpecificValue("a"));

        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(10, "a"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetAllChildren("a"));

        writer.Dispose();
        IOUtils.Dispose(taxoWriter, searcher.IndexReader, taxoReader, taxoDir, dir);
    }

    public virtual void TestNonExistentDimension()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetIndexFieldName("foo", "$custom");

        Document doc = new Document();
        doc.Add(new FacetField("foo", "bar"));

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(config.Build(taxoWriter, doc));

        IndexSearcher searcher = NewSearcher(writer.GetReader());
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        Facets facets = GetAllFacets("$custom", searcher, taxoReader, config);

        // get facets for the dimension, which was never configured or indexed before
        FacetResult result = facets.GetTopChildren(5, "non-existent dimension");

        // make sure the result is null (and no exception was thrown)
        AssertNull(result);

        // get facets for the dimension, which was never configured or indexed before
        FacetResult allChildrenResult = facets.GetAllChildren("non-existent dimension");

        // make sure the result is null (and no exception was thrown)
        AssertNull(allChildrenResult);

        writer.Dispose();
        IOUtils.Dispose(taxoWriter, searcher.IndexReader, taxoReader, taxoDir, dir);
    }

    public virtual void TestReallyNoNormsForDrillDown()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.Similarity = new AnonymousPerFieldSimilarityWrapper();
        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        FacetsConfig config = new FacetsConfig();

        Document doc = new Document();
        doc.Add(NewTextField("field", "text", Field.Store.No));
        doc.Add(new FacetField("a", "path"));
        writer.AddDocument(config.Build(taxoWriter, doc));
        writer.Dispose();
        IOUtils.Dispose(taxoWriter, dir, taxoDir);
    }

    private sealed class AnonymousPerFieldSimilarityWrapper() : PerFieldSimilarityWrapper
    {
        internal readonly Similarity sim = new ClassicSimilarity();

        public override Similarity Get(string name)
        {
            AssertEquals("field", name);
            return sim;
        }
    }

    public virtual void TestMultiValuedHierarchy()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);
        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("a", true);
        config.SetMultiValued("a", true);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(NewTextField("field", "text", Field.Store.No));
        doc.Add(new FacetField("a", "path", "x"));
        doc.Add(new FacetField("a", "path", "y"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        Facets facets = GetAllFacets(FacetsConfig.DefaultIndexFieldName, searcher, taxoReader, config);

        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetSpecificValue("a"));

        FacetResult result = facets.GetTopChildren(10, "a");
        AssertEquals(1, result.LabelValues.Length);
        AssertEquals(1, result.LabelValues[0].Value.IntValue);

        FacetResult allChildren = facets.GetAllChildren("a");
        AssertEquals(1, allChildren.LabelValues.Length);
        AssertEquals(1, allChildren.LabelValues[0].Value.IntValue);

        writer.Dispose();
        IOUtils.Dispose(taxoWriter, searcher.IndexReader, taxoReader, dir, taxoDir);
    }

    public virtual void TestLabelWithDelimiter()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetMultiValued("dim", true);

        Document doc = new Document();
        doc.Add(NewTextField("field", "text", Field.Store.No));
        doc.Add(new FacetField("dim", "test\u001Fone"));
        doc.Add(new FacetField("dim", "test\u001Etwo"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        Facets facets = GetAllFacets(FacetsConfig.DefaultIndexFieldName, searcher, taxoReader, config);

        AssertEquals(1, facets.GetSpecificValue("dim", "test\u001Fone"));
        AssertEquals(1, facets.GetSpecificValue("dim", "test\u001Etwo"));

        // no hierarchy
        AssertFalse(((TaxonomyFacets)facets).SiblingsLoaded());
        AssertFalse(((TaxonomyFacets)facets).ChildrenLoaded());

        FacetResult result = facets.GetTopChildren(10, "dim");
        AssertEquals("dim=dim path=[] value=-1 childCount=2\n  test\u001Fone (1)\n  test\u001Etwo (1)\n", result.ToString());

        AssertFacetResult(facets.GetAllChildren("dim"), "dim", new string[0], 2, -1, new LabelAndValue("test\u001Etwo", 1), new LabelAndValue("test\u001Fone", 1));
        writer.Dispose();
        IOUtils.Dispose(taxoWriter, searcher.IndexReader, taxoReader, dir, taxoDir);
    }

    public virtual void TestRequireDimCount()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetRequireDimCount("dim", true);

        config.SetMultiValued("dim2", true);
        config.SetRequireDimCount("dim2", true);

        config.SetMultiValued("dim3", true);
        config.SetHierarchical("dim3", true);
        config.SetRequireDimCount("dim3", true);

        Document doc = new Document();
        doc.Add(NewTextField("field", "text", Field.Store.No));
        doc.Add(new FacetField("dim", "a"));
        doc.Add(new FacetField("dim2", "a"));
        doc.Add(new FacetField("dim2", "b"));
        doc.Add(new FacetField("dim3", "a", "b"));
        doc.Add(new FacetField("dim3", "a", "c"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);
        Facets facets = GetAllFacets(FacetsConfig.DefaultIndexFieldName, searcher, taxoReader, config);

        AssertEquals(1, facets.GetTopChildren(10, "dim").Value);
        AssertEquals(1, facets.GetAllChildren("dim").Value);
        AssertEquals(1, facets.GetTopChildren(10, "dim2").Value);
        AssertEquals(1, facets.GetAllChildren("dim2").Value);
        AssertEquals(1, facets.GetTopChildren(10, "dim3").Value);
        AssertEquals(1, facets.GetAllChildren("dim3").Value);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetSpecificValue("dim"));

        AssertEquals(1, facets.GetSpecificValue("dim2"));
        AssertEquals(1, facets.GetSpecificValue("dim3"));
        writer.Dispose();
        IOUtils.Dispose(taxoWriter, searcher.IndexReader, taxoReader, dir, taxoDir);
    }

    // LUCENE-4583: make sure if we require > 32 KB for one
    // document, we don't hit exc when using Facet42DocValuesFormat
    public virtual void TestManyFacetsInOneDocument()
    {
        AssumeTrue("default Codec doesn't support huge BinaryDocValues", TestUtil.FieldSupportsHugeBinaryDocValues(FacetsConfig.DefaultIndexFieldName));
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetMultiValued("dim", true);

        int numLabels = TestNightly ? TestUtil.NextInt(Random(), 40000, 100000) : TestUtil.NextInt(Random(), 4000, 10000);

        Document doc = new Document();
        doc.Add(NewTextField("field", "text", Field.Store.No));
        for (int i = 0; i < numLabels; i++)
        {
            doc.Add(new FacetField("dim", "" + i));
        }

        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        Facets facets = GetAllFacets(FacetsConfig.DefaultIndexFieldName, searcher, taxoReader, config);

        FacetResult result = facets.GetTopChildren(int.MaxValue, "dim");
        AssertEquals(numLabels, result.LabelValues.Length);
        HashSet<string> allLabels = new HashSet<string>();
        foreach (LabelAndValue labelValue in result.LabelValues)
        {
            allLabels.Add(labelValue.Label);
            AssertEquals(1, labelValue.Value.IntValue);
        }

        AssertEquals(numLabels, allLabels.Count);

        FacetResult allChildrenResult = facets.GetAllChildren("dim");
        AssertEquals(numLabels, result.LabelValues.Length);
        HashSet<string> allChildrenLabels = new HashSet<string>();
        foreach (LabelAndValue labelValue in allChildrenResult.LabelValues)
        {
            allChildrenLabels.Add(labelValue.Label);
            AssertEquals(1, labelValue.Value.IntValue);
        }

        AssertEquals(numLabels, allChildrenLabels.Count);

        writer.Dispose();
        IOUtils.Dispose(searcher.IndexReader, taxoWriter, taxoReader, dir, taxoDir);
    }

    // Make sure we catch when app didn't declare field as
    // hierarchical but it was:
    public virtual void TestDetectHierarchicalField()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        FacetsConfig config = new FacetsConfig();

        Document doc = new Document();
        doc.Add(NewTextField("field", "text", Field.Store.No));
        doc.Add(new FacetField("a", "path", "other"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => config.Build(taxoWriter, doc));

        writer.Dispose();
        IOUtils.Dispose(taxoWriter, dir, taxoDir);
    }

    // Make sure we catch when app didn't declare field as
    // multi-valued but it was:
    public virtual void TestDetectMultiValuedField()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        FacetsConfig config = new FacetsConfig();

        Document doc = new Document();
        doc.Add(NewTextField("field", "text", Field.Store.No));
        doc.Add(new FacetField("a", "path"));
        doc.Add(new FacetField("a", "path2"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => config.Build(taxoWriter, doc));

        writer.Dispose();
        IOUtils.Dispose(taxoWriter, dir, taxoDir);
    }

    public virtual void TestSeparateIndexedFields()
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

        FacetsCollector sfc = NewSearcher(r).Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
        Facets facets1 = GetTaxonomyFacetCounts(taxoReader, config, sfc);
        Facets facets2 = GetTaxonomyFacetCounts(taxoReader, config, sfc, "$b");
        AssertEquals(r.MaxDoc, facets1.GetTopChildren(10, "a").Value.IntValue);
        AssertEquals(r.MaxDoc, facets1.GetAllChildren("a").Value.IntValue);
        AssertEquals(r.MaxDoc, facets2.GetTopChildren(10, "b").Value.IntValue);
        AssertEquals(r.MaxDoc, facets2.GetAllChildren("b").Value.IntValue);
        iw.Dispose();
        IOUtils.Dispose(taxoWriter, taxoReader, taxoDir, r, indexDir);
    }

    public virtual void TestCountRoot()
    {
        // LUCENE-4882: FacetsAccumulator threw NPE if a FacetRequest was defined on CP.EMPTY
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        IndexWriter iw = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FacetsConfig config = new FacetsConfig();
        for (int i = AtLeast(30); i > 0; --i)
        {
            Document doc = new Document();
            doc.Add(new FacetField("a", "1"));
            doc.Add(new FacetField("b", "1"));
            iw.AddDocument(config.Build(taxoWriter, doc));
        }

        DirectoryReader r = DirectoryReader.Open(iw);
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        Facets facets = GetAllFacets(FacetsConfig.DefaultIndexFieldName, NewSearcher(r), taxoReader, config);

        IList<FacetResult> allDimsResult = facets.GetAllDims(10);
        foreach (FacetResult result in allDimsResult)
        {
            AssertEquals(r.NumDocs, result.Value.IntValue);
        }

        // test override implementation of getTopDims
        if (allDimsResult.Count > 0)
        {
            IList<FacetResult> topNDimsResult = facets.GetTopDims(1, 10);
            AssertEquals(allDimsResult[0], topNDimsResult[0]);
        }

        // test getTopDims(0, 1)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopDims(0, 1));

        // test getTopDims(1, 0) with topNChildren = 0
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopDims(1, 0));

        // test getAllDims(0)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetAllDims(0));

        iw.Dispose();
        IOUtils.Dispose(taxoWriter, taxoReader, taxoDir, r, indexDir);
    }

    public virtual void TestGetFacetResultsTwice()
    {
        // LUCENE-4893: counts were multiplied as many times as getFacetResults was called.
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        IndexWriter iw = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FacetsConfig config = new FacetsConfig();

        Document doc = new Document();
        doc.Add(new FacetField("a", "1"));
        doc.Add(new FacetField("b", "1"));
        iw.AddDocument(config.Build(taxoWriter, doc));

        DirectoryReader r = DirectoryReader.Open(iw);
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        Facets facets = GetAllFacets(FacetsConfig.DefaultIndexFieldName, NewSearcher(r), taxoReader, config);

        IList<FacetResult> res1 = facets.GetAllDims(10);
        IList<FacetResult> res2 = facets.GetAllDims(10);
        AssertEquals("calling getFacetResults twice should return the .equals()=true result", res1, res2);

        // test getTopDims(n, 10)
        if (res1.Count > 0)
        {
            for (int i = 1; i < res1.Count; i++)
            {
                AssertEquals(res1.SubList(0, i), facets.GetTopDims(i, 10));
            }
        }

        iw.Dispose();
        IOUtils.Dispose(taxoWriter, taxoReader, taxoDir, r, indexDir);
    }

    public virtual void TestChildCount()
    {
        // LUCENE-4885: FacetResult.numValidDescendants was not set properly by FacetsAccumulator
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        IndexWriter iw = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FacetsConfig config = new FacetsConfig();
        for (int i = 0; i < 10; i++)
        {
            Document doc = new Document();
            doc.Add(new FacetField("a", JavaText.Format(i)));
            iw.AddDocument(config.Build(taxoWriter, doc));
        }

        DirectoryReader r = DirectoryReader.Open(iw);
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        Facets facets = GetAllFacets(FacetsConfig.DefaultIndexFieldName, NewSearcher(r), taxoReader, config);

        AssertEquals(10, facets.GetTopChildren(2, "a").ChildCount);
        AssertEquals(10, facets.GetAllChildren("a").ChildCount);

        iw.Dispose();
        IOUtils.Dispose(taxoWriter, taxoReader, taxoDir, r, indexDir);
    }

    public virtual void TestMultiValuedFieldCountAll()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("Publish Date", true);

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new StringField("id", "0", Field.Store.No));
        doc.Add(new FacetField("Author", "Bob"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "15"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.No));
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "20"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        IndexSearcher searcher1 = NewSearcher(writer.GetReader());
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);
        Facets facets = new FastTaxonomyFacetCounts(FacetsConfig.DefaultIndexFieldName, searcher1.IndexReader, taxoReader, config);

        AssertEquals("dim=Author path=[] value=2 childCount=2\n  Bob (1)\n  Lisa (1)", facets.GetTopChildren(10, "Author").ToString().Trim());

        AssertFacetResult(facets.GetAllChildren("Author"), "Author", new string[0], 2, 2, new LabelAndValue("Bob", 1), new LabelAndValue("Lisa", 1));

        // -- delete to trigger liveDocs != null
        writer.DeleteDocuments(new Term("id", "0"));
        IndexSearcher searcher2 = NewSearcher(writer.GetReader());
        facets = new FastTaxonomyFacetCounts(FacetsConfig.DefaultIndexFieldName, searcher2.IndexReader, taxoReader, config);

        AssertEquals("dim=Author path=[] value=1 childCount=1\n  Lisa (1)", facets.GetTopChildren(10, "Author").ToString().Trim());

        AssertFacetResult(facets.GetAllChildren("Author"), "Author", new string[0], 1, 1, new LabelAndValue("Lisa", 1));

        IOUtils.Dispose(writer, taxoWriter, searcher1.IndexReader, searcher2.IndexReader, taxoReader, taxoDir, dir);
    }

    public virtual void TestCountAllSingleValuedField()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("Author", true);

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new StringField("id", "0", Field.Store.No));
        doc.Add(new FacetField("Author", "Bob"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.No));
        doc.Add(new FacetField("Author", "Lisa"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        IndexSearcher searcher1 = NewSearcher(writer.GetReader());
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);
        Facets facets = new FastTaxonomyFacetCounts(FacetsConfig.DefaultIndexFieldName, searcher1.IndexReader, taxoReader, config);

        AssertEquals("dim=Author path=[] value=2 childCount=2\n  Bob (1)\n  Lisa (1)", facets.GetTopChildren(10, "Author").ToString().Trim());

        AssertFacetResult(facets.GetAllChildren("Author"), "Author", new string[0], 2, 2, new LabelAndValue("Bob", 1), new LabelAndValue("Lisa", 1));

        // -- delete to trigger liveDocs != null
        writer.DeleteDocuments(new Term("id", "0"));
        IndexSearcher searcher2 = NewSearcher(writer.GetReader());
        facets = new FastTaxonomyFacetCounts(FacetsConfig.DefaultIndexFieldName, searcher2.IndexReader, taxoReader, config);

        AssertEquals("dim=Author path=[] value=1 childCount=1\n  Lisa (1)", facets.GetTopChildren(10, "Author").ToString().Trim());

        AssertFacetResult(facets.GetAllChildren("Author"), "Author", new string[0], 1, 1, new LabelAndValue("Lisa", 1));

        IOUtils.Dispose(writer, taxoWriter, searcher1.IndexReader, searcher2.IndexReader, taxoReader, taxoDir, dir);
    }

    private void IndexTwoDocs(ITaxonomyWriter taxoWriter, IndexWriter indexWriter, FacetsConfig config, bool withContent)
    {
        for (int i = 0; i < 2; i++)
        {
            Document doc = new Document();
            if (withContent)
            {
                doc.Add(new StringField("f", "a", Field.Store.No));
            }

            if (config != null)
            {
                doc.Add(new FacetField("A", JavaText.Format(i)));
                indexWriter.AddDocument(config.Build(taxoWriter, doc));
            }
            else
            {
                indexWriter.AddDocument(doc);
            }
        }

        indexWriter.Commit();
    }

    public virtual void TestSegmentsWithoutCategoriesOrResults()
    {
        // tests the accumulator when there are segments with no results
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance); // prevent merges
        IndexWriter indexWriter = new IndexWriter(indexDir, iwc);

        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        FacetsConfig config = new FacetsConfig();
        IndexTwoDocs(taxoWriter, indexWriter, config, false); // 1st segment, no content, with categories
        IndexTwoDocs(taxoWriter, indexWriter, null, true); // 2nd segment, with content, no categories
        IndexTwoDocs(taxoWriter, indexWriter, config, true); // 3rd segment ok
        IndexTwoDocs(taxoWriter, indexWriter, null, false); // 4th segment, no content, or categories
        IndexTwoDocs(taxoWriter, indexWriter, null, true); // 5th segment, with content, no categories
        IndexTwoDocs(taxoWriter, indexWriter, config, true); // 6th segment, with content, with categories
        IndexTwoDocs(taxoWriter, indexWriter, null, true); // 7th segment, with content, no categories
        indexWriter.Dispose();
        IOUtils.Dispose(taxoWriter);

        DirectoryReader indexReader = DirectoryReader.Open(indexDir);
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IndexSearcher indexSearcher = NewSearcher(indexReader);

        // search for "f:a", only segments 1 and 3 should match results
        Query q = new TermQuery(new Term("f", "a"));
        FacetsCollector sfc = indexSearcher.Search(q, new FacetsCollectorManager());
        Facets facets = GetTaxonomyFacetCounts(taxoReader, config, sfc);
        FacetResult result = facets.GetTopChildren(10, "A");
        AssertEquals("wrong number of children", 2, result.LabelValues.Length);
        foreach (LabelAndValue labelValue in result.LabelValues)
        {
            AssertEquals("wrong weight for child " + labelValue.Label, 2, labelValue.Value.IntValue);
        }

        FacetResult allChildrenResult = facets.GetAllChildren("A");
        AssertEquals("wrong number of children", 2, allChildrenResult.LabelValues.Length);
        foreach (LabelAndValue labelValue in allChildrenResult.LabelValues)
        {
            AssertEquals("wrong weight for child " + labelValue.Label, 2, labelValue.Value.IntValue);
        }

        IOUtils.Dispose(indexReader, taxoReader, indexDir, taxoDir);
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
            Facets facets = GetTaxonomyFacetCounts(tr, config, fc);

            // Slow, yet hopefully bug-free, faceting:
            Dictionary<string, int>[] expectedCounts = new Dictionary<string, int>[numDims];
            IList<IList<FacetLabel>> expectedLabels = new List<IList<FacetLabel>>();

            for (int i = 0; i < numDims; i++)
            {
                expectedCounts[i] = new Dictionary<string, int>();
            }

            foreach (TestDoc doc in testDocs)
            {
                if (doc.Content.Equals(searchToken))
                {
                    IList<FacetLabel> facetLabels = new List<FacetLabel>();
                    for (int j = 0; j < numDims; j++)
                    {
                        if (doc.Dims[j] != null)
                        {
                            expectedCounts[j].Merge(doc.Dims[j], 1, (a, b) => a + b);
                            // Add document facet labels
                            facetLabels.Add(new FacetLabel("dim" + j, doc.Dims[j]));
                        }
                    }

                    expectedLabels.Add(facetLabels);
                }
            }

            IList<FacetResult> expected = new List<FacetResult>();
            for (int i = 0; i < numDims; i++)
            {
                IList<LabelAndValue> labelValues = new List<LabelAndValue>();
                int totCount = 0;
                foreach (KeyValuePair<string, int> ent in expectedCounts[i].GetEntrySet())
                {
                    labelValues.Add(new LabelAndValue(ent.Key, ent.Value));
                    totCount += ent.Value;
                }

                SortLabelValues(labelValues);
                if (totCount > 0)
                {
                    expected.Add(new FacetResult("dim" + i, new string[0], totCount, labelValues.ToArray(), labelValues.Count));
                }
            }

            // Sort by highest value, tie-break by value:
            SortFacetResults(expected);

            IList<FacetResult> actual = facets.GetAllDims(10);
            // Messy: fixup ties
            SortTies(actual);

            AssertEquals(expected, actual);

            // test getTopDims
            if (actual.Count > 0)
            {
                IList<FacetResult> topNDimsResult = facets.GetTopDims(actual.Count, 10);
                SortTies(topNDimsResult);
                AssertEquals(actual, topNDimsResult);
            }

            // Test facet labels for each matching test doc
            IList<IList<FacetLabel>> actualLabels = GetAllTaxonomyFacetLabels(null, tr, fc);
            AssertEquals(expectedLabels.Count, actualLabels.Count);
            AssertEquals(SortedFacetLabels(expectedLabels), SortedFacetLabels(actualLabels));

            // Test facet labels for each matching test doc, given a specific dimension chosen randomly
            string dimension = "dim" + Random().NextInt(numDims);
            expectedLabels.ForEach(list => list.RemoveIf(f => f.Components[0].Equals(dimension) == false));

            actualLabels = GetAllTaxonomyFacetLabels(dimension, tr, fc);
            AssertEquals(SortedFacetLabels(expectedLabels), SortedFacetLabels(actualLabels));
        }

        w.Dispose();
        IOUtils.Dispose(tw, searcher.IndexReader, tr, indexDir, taxoDir);
    }

    private static IList<IList<FacetLabel>> SortedFacetLabels(IList<IList<FacetLabel>> allFacetLabels)
    {
        // Sort each inner list since there is no guaranteed order in which
        // FacetLabels are expected to be retrieved for each document.
        foreach (IList<FacetLabel> facetLabels in allFacetLabels)
        {
            Collections.Sort(facetLabels);
        }

        allFacetLabels.Sort(Comparer<IList<FacetLabel>>.Create((o1, o2) =>
        {
            int diff = o1.Count - o2.Count;
            if (diff != 0)
            {
                return diff;
            }

            // the lists are equal in size and sorted
            for (int i = 0; i < o1.Count; i++)
            {
                int comp = o1[i].CompareTo(o2[i]);
                if (comp != 0)
                {
                    return comp;
                }
            }
            // all elements are equal
            return 0;
        }));

        return allFacetLabels;
    }

    private static Facets GetAllFacets(string indexFieldName, IndexSearcher searcher, TaxonomyReader taxoReader, FacetsConfig config)
    {
        if (Random().NextBoolean())
        {
            // MatchAllDocsQuery is for "browsing" (counts facets
            // for all non-deleted docs in the index); normally
            // you'd use a "normal" query, and use MultiCollector to
            // wrap collecting the "normal" hits and also facets:
            FacetsCollector c = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

            return new FastTaxonomyFacetCounts(taxoReader, config, c);
        }
        else
        {
            return new FastTaxonomyFacetCounts(indexFieldName, searcher.IndexReader, taxoReader, config);
        }
    }
}
