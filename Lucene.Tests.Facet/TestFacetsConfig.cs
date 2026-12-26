using Lucene.Documents;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Facet;

public class TestFacetsConfig : FacetTestCase
{
    public virtual void TestPathToStringAndBack()
    {
        int iters = AtLeast(1000);
        for (int i = 0; i < iters; i++)
        {
            int numParts = TestUtil.NextInt(Random(), 1, 6);
            string[] parts = new string[numParts];
            for (int j = 0; j < numParts; j++)
            {
                string part;
                while (true)
                {
                    part = TestUtil.RandomUnicodeString(Random());
                    if (part.Length > 0)
                    {
                        break;
                    }
                }

                parts[j] = part;
            }

            string s = FacetsConfig.PathToString(parts);
            string[] parts2 = FacetsConfig.StringToPath(s);
            AssertTrue(Arrays.Equals(parts, parts2));
        }
    }

    public virtual void TestAddSameDocTwice()
    {
        // LUCENE-5367: this was a problem with the previous code, making sure it
        // works with the new code.
        Directory indexDir = NewDirectory(), taxoDir = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        FacetsConfig facetsConfig = new FacetsConfig();
        Document doc = new Document();
        doc.Add(new FacetField("a", "b"));
        doc = facetsConfig.Build(taxoWriter, doc);
        // these two addDocument() used to fail
        indexWriter.AddDocument(doc);
        indexWriter.AddDocument(doc);
        indexWriter.Dispose();
        IOUtils.Dispose(taxoWriter);

        DirectoryReader indexReader = DirectoryReader.Open(indexDir);
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IndexSearcher searcher = NewSearcher(indexReader);
        FacetsCollector fc = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = GetTaxonomyFacetCounts(taxoReader, facetsConfig, fc);
        FacetResult res = facets.GetTopChildren(10, "a");
        AssertEquals(1, res.LabelValues.Length);
        AssertEquals(2, res.LabelValues[0].Value);
        IOUtils.Dispose(indexReader, taxoReader);

        IOUtils.Dispose(indexDir, taxoDir);
    }

    public virtual void TestIsDimConfigured()
    {
        FacetsConfig config = new FacetsConfig();
        config.SetIndexFieldName("configured1", "name");
        config.SetMultiValued("configured2", true);
        config.SetRequireDimCount("configured3", true);
        config.SetHierarchical("configured4", true);
        config.SetDrillDownTermsIndexing("configured5", FacetsConfig.DrillDownTermsIndexing.All);

        AssertTrue(config.IsDimConfigured("configured1"));
        AssertTrue(config.IsDimConfigured("configured2"));
        AssertTrue(config.IsDimConfigured("configured3"));
        AssertTrue(config.IsDimConfigured("configured4"));
        AssertTrue(config.IsDimConfigured("configured5"));

        AssertFalse(config.IsDimConfigured("unconfigured"));
    }

    /// <summary>
    /// LUCENE-5479
    /// </summary>
    public virtual void TestCustomDefault()
    {
        FacetsConfig config = new AnonymousFacetsConfig();

        AssertTrue(config.GetDimConfig("foobar").Hierarchical);
    }

    private sealed class AnonymousFacetsConfig() : FacetsConfig
    {
        protected override DimConfig GetDefaultDimConfig()
        {
            DimConfig config = new DimConfig();
            config.Hierarchical = true;
            return config;
        }
    }
}
