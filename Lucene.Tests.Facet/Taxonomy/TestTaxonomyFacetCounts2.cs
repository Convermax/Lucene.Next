using Lucene.Documents;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy;

public class TestTaxonomyFacetCounts2 : FacetTestCase
{
    private static readonly Term A = new Term("f", "a");
    private static readonly string CpA = "A", CpB = "B";
    private static readonly string CpC = "C", CpD = "D"; // indexed w/ NO_PARENTS
    private static readonly int NumChildrenCpA = 5, NumChildrenCpB = 3;
    private static readonly int NumChildrenCpC = 5, NumChildrenCpD = 5;
    private static readonly FacetField[] CATEGORIES_A, CategoriesB;
    private static readonly FacetField[] CATEGORIES_C, CategoriesD;

    static TestTaxonomyFacetCounts2()
    {
        CATEGORIES_A = new FacetField[NumChildrenCpA];
        for (int i = 0; i < NumChildrenCpA; i++)
        {
            CATEGORIES_A[i] = new FacetField(CpA, JavaText.Format(i));
        }

        CategoriesB = new FacetField[NumChildrenCpB];
        for (int i = 0; i < NumChildrenCpB; i++)
        {
            CategoriesB[i] = new FacetField(CpB, JavaText.Format(i));
        }

        // NO_PARENTS categories
        CATEGORIES_C = new FacetField[NumChildrenCpC];
        for (int i = 0; i < NumChildrenCpC; i++)
        {
            CATEGORIES_C[i] = new FacetField(CpC, JavaText.Format(i));
        }

        // Multi-level categories
        CategoriesD = new FacetField[NumChildrenCpD];
        for (int i = 0; i < NumChildrenCpD; i++)
        {
            string val = JavaText.Format(i);
            CategoriesD[i] = new FacetField(CpD, val, val + val); // e.g. D/1/11, D/2/22...
        }
    }

    private static Directory indexDir, taxoDir;
    private static Dictionary<string, int> allExpectedCounts, termExpectedCounts;

    [AfterClass]
    public static void AfterClassCountingFacetsAggregatorTest()
    {
        IOUtils.Dispose(indexDir, taxoDir);
        indexDir = taxoDir = null;
    }

    private static IList<FacetField> RandomCategories(Random random)
    {
        // add random categories from the two dimensions, ensuring that the same
        // category is not added twice.
        int numFacetsA = random.NextInt(3) + 1; // 1-3
        int numFacetsB = random.NextInt(2) + 1; // 1-2
        List<FacetField> categories_a = new List<FacetField>();
        categories_a.AddAll(Arrays.AsList(CATEGORIES_A));
        List<FacetField> categories_b = new List<FacetField>();
        categories_b.AddAll(Arrays.AsList(CategoriesB));
        Collections.Shuffle(categories_a, random);
        Collections.Shuffle(categories_b, random);

        List<FacetField> categories = new List<FacetField>();
        categories.AddAll(categories_a.SubList(0, numFacetsA));
        categories.AddAll(categories_b.SubList(0, numFacetsB));

        // add the NO_PARENT categories
        categories.Add(CATEGORIES_C[Random().NextInt(NumChildrenCpC)]);
        categories.Add(CategoriesD[Random().NextInt(NumChildrenCpD)]);

        return categories;
    }

    private static void AddField(Document doc)
    {
        doc.Add(new StringField(A.Field, A.Text, Field.Store.No));
    }

    private static void AddFacets(Document doc, bool updateTermExpectedCounts)
    {
        IList<FacetField> docCategories = RandomCategories(Random());
        foreach (FacetField ff in docCategories)
        {
            doc.Add(ff);
            string cp = ff.Dim + "/" + ff.Path[0];
            allExpectedCounts.Put(cp, allExpectedCounts[cp] + 1);
            if (updateTermExpectedCounts)
            {
                termExpectedCounts.Put(cp, termExpectedCounts.GetValueOrDefault(cp) + 1);
            }
        }
        // add 1 to each NO_PARENTS dimension
        allExpectedCounts.Put(CpB, allExpectedCounts[CpB] + 1);
        allExpectedCounts.Put(CpC, allExpectedCounts[CpC] + 1);
        allExpectedCounts.Put(CpD, allExpectedCounts[CpD] + 1);
        if (updateTermExpectedCounts)
        {
            termExpectedCounts.Put(CpB, termExpectedCounts.GetValueOrDefault(CpB) + 1);
            termExpectedCounts.Put(CpC, termExpectedCounts.GetValueOrDefault(CpC) + 1);
            termExpectedCounts.Put(CpD, termExpectedCounts.GetValueOrDefault(CpD) + 1);
        }
    }

    private static FacetsConfig Config
    {
        get
        {
            FacetsConfig config = new FacetsConfig();
            config.SetMultiValued("A", true);
            config.SetMultiValued("B", true);
            config.SetRequireDimCount("B", true);
            config.SetHierarchical("D", true);
            return config;
        }
    }

    private static void IndexDocsNoFacets(IndexWriter indexWriter)
    {
        int numDocs = AtLeast(2);
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            AddField(doc);
            indexWriter.AddDocument(doc);
        }

        indexWriter.Commit(); // flush a segment
    }

    private static void IndexDocsWithFacetsNoTerms(IndexWriter indexWriter, ITaxonomyWriter taxoWriter)
    {
        Random random = Random();
        int numDocs = AtLeast(random, 2);
        FacetsConfig config = Config;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            AddFacets(doc, false);
            indexWriter.AddDocument(config.Build(taxoWriter, doc));
        }

        indexWriter.Commit(); // flush a segment
    }

    private static void IndexDocsWithFacetsAndTerms(IndexWriter indexWriter, ITaxonomyWriter taxoWriter)
    {
        Random random = Random();
        int numDocs = AtLeast(random, 2);
        FacetsConfig config = Config;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            AddFacets(doc, true);
            AddField(doc);
            indexWriter.AddDocument(config.Build(taxoWriter, doc));
        }

        indexWriter.Commit(); // flush a segment
    }

    private static void IndexDocsWithFacetsAndSomeTerms(IndexWriter indexWriter, ITaxonomyWriter taxoWriter)
    {
        Random random = Random();
        int numDocs = AtLeast(random, 2);
        FacetsConfig config = Config;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            bool hasContent = random.NextBoolean();
            if (hasContent)
            {
                AddField(doc);
            }

            AddFacets(doc, hasContent);
            indexWriter.AddDocument(config.Build(taxoWriter, doc));
        }

        indexWriter.Commit(); // flush a segment
    }

    // initialize expectedCounts w/ 0 for all categories
    private static Dictionary<string, int> NewCounts()
    {
        Dictionary<string, int> counts = new Dictionary<string, int>();
        counts.Put(CpA, 0);
        counts.Put(CpB, 0);
        counts.Put(CpC, 0);
        counts.Put(CpD, 0);
        foreach (FacetField ff in CATEGORIES_A)
        {
            counts.Put(ff.Dim + "/" + ff.Path[0], 0);
        }

        foreach (FacetField ff in CategoriesB)
        {
            counts.Put(ff.Dim + "/" + ff.Path[0], 0);
        }

        foreach (FacetField ff in CATEGORIES_C)
        {
            counts.Put(ff.Dim + "/" + ff.Path[0], 0);
        }

        foreach (FacetField ff in CategoriesD)
        {
            counts.Put(ff.Dim + "/" + ff.Path[0], 0);
        }

        return counts;
    }

    [BeforeClass]
    public static void BeforeClassCountingFacetsAggregatorTest()
    {
        indexDir = NewDirectory();
        taxoDir = NewDirectory();

        // create an index which has:
        // 1. Segment with no categories, but matching results
        // 2. Segment w/ categories, but no results
        // 3. Segment w/ categories and results
        // 4. Segment w/ categories, but only some results
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.MergePolicy = NoMergePolicy.Instance; // prevent merges, so we can control the index segments
        IndexWriter indexWriter = new IndexWriter(indexDir, conf);
        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);

        allExpectedCounts = NewCounts();
        termExpectedCounts = NewCounts();

        // segment w/ no categories
        IndexDocsNoFacets(indexWriter);

        // segment w/ categories, no content
        IndexDocsWithFacetsNoTerms(indexWriter, taxoWriter);

        // segment w/ categories and content
        IndexDocsWithFacetsAndTerms(indexWriter, taxoWriter);

        // segment w/ categories and some content
        IndexDocsWithFacetsAndSomeTerms(indexWriter, taxoWriter);

        indexWriter.Dispose();
        IOUtils.Dispose(taxoWriter);
    }

    public virtual void TestDifferentNumResults()
    {
        // test the collector w/ FacetRequests and different numResults
        DirectoryReader indexReader = DirectoryReader.Open(indexDir);
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IndexSearcher searcher = NewSearcher(indexReader);

        TermQuery q = new TermQuery(A);
        FacetsCollector sfc = searcher.Search(q, new FacetsCollectorManager());
        Facets facets = GetTaxonomyFacetCounts(taxoReader, Config, sfc);
        FacetResult result = facets.GetTopChildren(NumChildrenCpA, CpA);
        AssertEquals(-1, result.Value.IntValue);
        foreach (LabelAndValue labelValue in result.LabelValues)
        {
            AssertEquals(termExpectedCounts.GetValueOrDefault(CpA + "/" + labelValue.Label), labelValue.Value);
        }

        result = facets.GetTopChildren(NumChildrenCpB, CpB);
        AssertEquals(termExpectedCounts.GetValueOrDefault(CpB), result.Value);
        foreach (LabelAndValue labelValue in result.LabelValues)
        {
            AssertEquals(termExpectedCounts.GetValueOrDefault(CpB + "/" + labelValue.Label), labelValue.Value);
        }

        IOUtils.Dispose(indexReader, taxoReader);
    }

    public virtual void TestAllCounts()
    {
        DirectoryReader indexReader = DirectoryReader.Open(indexDir);
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IndexSearcher searcher = NewSearcher(indexReader);

        FacetsCollector sfc = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = GetTaxonomyFacetCounts(taxoReader, Config, sfc);

        FacetResult result = facets.GetTopChildren(NumChildrenCpA, CpA);
        AssertEquals(-1, result.Value.IntValue);
        int prevValue = int.MaxValue;
        foreach (LabelAndValue labelValue in result.LabelValues)
        {
            AssertEquals(allExpectedCounts[CpA + "/" + labelValue.Label], labelValue.Value);
            AssertTrue("wrong sort order of sub results: labelValue.value=" + labelValue.Value + " prevValue=" + prevValue, labelValue.Value.IntValue <= prevValue);
            prevValue = labelValue.Value.IntValue;
        }

        result = facets.GetTopChildren(NumChildrenCpB, CpB);
        AssertEquals(allExpectedCounts[CpB], result.Value);
        prevValue = int.MaxValue;
        foreach (LabelAndValue labelValue in result.LabelValues)
        {
            AssertEquals(allExpectedCounts[CpB + "/" + labelValue.Label], labelValue.Value);
            AssertTrue("wrong sort order of sub results: labelValue.value=" + labelValue.Value + " prevValue=" + prevValue, labelValue.Value.IntValue <= prevValue);
            prevValue = labelValue.Value.IntValue;
        }

        IOUtils.Dispose(indexReader, taxoReader);
    }

    public virtual void TestBigNumResults()
    {
        DirectoryReader indexReader = DirectoryReader.Open(indexDir);
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IndexSearcher searcher = NewSearcher(indexReader);

        FacetsCollector sfc = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = GetTaxonomyFacetCounts(taxoReader, Config, sfc);

        FacetResult result = facets.GetTopChildren(int.MaxValue, CpA);
        AssertEquals(-1, result.Value.IntValue);
        foreach (LabelAndValue labelValue in result.LabelValues)
        {
            AssertEquals(allExpectedCounts[CpA + "/" + labelValue.Label], labelValue.Value);
        }

        result = facets.GetTopChildren(int.MaxValue, CpB);
        AssertEquals(allExpectedCounts[CpB], result.Value);
        foreach (LabelAndValue labelValue in result.LabelValues)
        {
            AssertEquals(allExpectedCounts[CpB + "/" + labelValue.Label], labelValue.Value);
        }

        IOUtils.Dispose(indexReader, taxoReader);
    }

    public virtual void TestNoParents()
    {
        DirectoryReader indexReader = DirectoryReader.Open(indexDir);
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IndexSearcher searcher = NewSearcher(indexReader);

        FacetsCollector sfc = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = GetTaxonomyFacetCounts(taxoReader, Config, sfc);

        FacetResult result = facets.GetTopChildren(NumChildrenCpC, CpC);
        AssertEquals(allExpectedCounts[CpC], result.Value);
        foreach (LabelAndValue labelValue in result.LabelValues)
        {
            AssertEquals(allExpectedCounts[CpC + "/" + labelValue.Label], labelValue.Value);
        }

        result = facets.GetTopChildren(NumChildrenCpD, CpD);
        AssertEquals(allExpectedCounts[CpC], result.Value);
        foreach (LabelAndValue labelValue in result.LabelValues)
        {
            AssertEquals(allExpectedCounts[CpD + "/" + labelValue.Label], labelValue.Value);
        }

        IOUtils.Dispose(indexReader, taxoReader);
    }
}
