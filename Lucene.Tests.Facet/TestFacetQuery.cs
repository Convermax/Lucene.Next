using Lucene.Documents;
using Lucene.Facet.SortedSet;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Util;

namespace Lucene.Facet;

public class TestFacetQuery : FacetTestCase
{
    private static Directory indexDirectory;
    private static RandomIndexWriter indexWriter;
    private static IndexReader indexReader;
    private static IndexSearcher searcher;
    private static FacetsConfig config;

    private static readonly IIndexableField[] DocSinglevalued = new IIndexableField[] { new SortedSetDocValuesFacetField("Author", "Mark Twain") };

    private static readonly IIndexableField[] DocMultivalued = new SortedSetDocValuesFacetField[] { new SortedSetDocValuesFacetField("Author", "Kurt Vonnegut") };

    private static readonly IIndexableField[] DocNofacet = new IIndexableField[] { new TextField("Hello", "World", Field.Store.Yes) };

    [BeforeClass]
    public static void CreateTestIndex()
    {
        indexDirectory = NewDirectory();
        // create and open an index writer
        indexWriter = new RandomIndexWriter(Random(), indexDirectory, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));

        config = new FacetsConfig();

        IndexDocuments(DocSinglevalued, DocMultivalued, DocNofacet);

        indexReader = indexWriter.GetReader();
        // prepare searcher to search against
        searcher = NewSearcher(indexReader);
    }

    private static void IndexDocuments(params IIndexableField[][] docs)
    {
        foreach (IIndexableField[] fields in docs)
        {
            foreach (IIndexableField field in fields)
            {
                Document doc = new Document();
                doc.Add(field);
                indexWriter.AddDocument(config.Build(doc));
            }
        }
    }

    [AfterClass]
    public static void CloseTestIndex()
    {
        IOUtils.Dispose(indexReader, indexWriter, indexDirectory);
        indexReader = null;
        indexWriter = null;
        indexDirectory = null;
        searcher = null;
        config = null;
    }

    public virtual void TestSingleValued()
    {
        TopDocs topDocs = searcher.Search(new FacetQuery("Author", "Mark Twain"), 10);
        AssertEquals(1, topDocs.TotalHits.Value);
    }

    public virtual void TestMultiValued()
    {
        TopDocs topDocs = searcher.Search(new MultiFacetQuery("Author", new string[] { "Mark Twain" }, new string[] { "Kurt Vonnegut" }), 10);
        AssertEquals(2, topDocs.TotalHits.Value);
    }
}
