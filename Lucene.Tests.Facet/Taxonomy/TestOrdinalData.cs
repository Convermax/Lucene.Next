using Lucene.Documents;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy;

public class TestOrdinalData : FacetTestCase
{
    internal Directory taxoDir;
    internal DirectoryTaxonomyReader taxoReader;
    internal IndexReader taxoIndexReader;
    internal ReindexingEnrichedDirectoryTaxonomyWriter taxoWriter;

    private static readonly Dictionary<string, long> labelToScore = new Dictionary<string, long> { { "Bob", 42L }, { "Lisa", 35L } };

    private sealed class OrdinalDataAppender(Dictionary<string, long> scores)
    {
        public void Accept(FacetLabel facetLabel, Document doc)
        {
            if (facetLabel.Length == 0)
            {
                return;
            }

            if (scores.TryGetValue(facetLabel.Components[facetLabel.Length - 1], out long score))
            {
                doc.Add(new NumericDocValuesField("score", score));
                doc.Add(new StringField("hasScore?", "yes", Field.Store.No));
            }
            else
            {
                doc.Add(new StringField("hasScore?", "no", Field.Store.No));
            }
        }
    }

    [Before]
    public override void SetUp()
    {
        base.SetUp();

        Directory indexDir = NewDirectory();
        taxoDir = NewDirectory();

        IndexWriter indexWriter = new IndexWriter(indexDir, new IndexWriterConfig());
        taxoWriter = new ReindexingEnrichedDirectoryTaxonomyWriter(taxoDir, new OrdinalDataAppender(labelToScore).Accept);

        FacetsConfig facetsConfig = new FacetsConfig();
        facetsConfig.SetHierarchical("Author", true);
        facetsConfig.SetMultiValued("Author", true);
        facetsConfig.SetHierarchical("Publish Date", true);
        facetsConfig.SetMultiValued("Publish Date", true);

        Document doc;

        doc = new Document();
        doc.Add(new FacetField("Author", "Bob"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "15"));
        indexWriter.AddDocument(facetsConfig.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "20"));
        indexWriter.AddDocument(facetsConfig.Build(taxoWriter, doc));

        IOUtils.Dispose(indexWriter, indexDir);
        taxoWriter.Commit();

        taxoReader = new DirectoryTaxonomyReader(taxoDir);
        taxoIndexReader = taxoReader.InternalIndexReader;
    }

    [After]
    public override void TearDown()
    {
        base.TearDown();

        IOUtils.Dispose(taxoWriter);
        IOUtils.Dispose(taxoReader);
        IOUtils.Dispose(taxoDir);
    }

    public virtual void TestDocValue()
    {
        // Each unique label will have been assigned a doc.
        // Additionally, we have the root node of the taxonomy.
        AssertEquals(9, taxoIndexReader.MaxDoc);
        foreach (LeafReaderContext ctx in taxoIndexReader.Leaves)
        {
            LeafReader leafReader = ctx.Reader;
            NumericDocValues scores = leafReader.GetNumericDocValues("score");
            if (scores == null)
            {
                continue;
            }

            for (int ord = 0; ord < leafReader.MaxDoc; ord++)
            {
                if (scores.AdvanceExact(ord) == false)
                {
                    continue;
                }

                FacetLabel label = taxoReader.GetPath(ctx.DocBase + ord);
                if (!labelToScore.TryGetValue(label.Components[label.Length - 1], out long score))
                {
                    throw new IOException("Unexpected score for " + Arrays.ToString(label.Components));
                }

                AssertEquals(score, scores.LongValue);
            }
        }
    }

    private void ValidateSearchResults(IndexSearcher searcher, Dictionary<Query, int> queriesAndCounts)
    {
        foreach (KeyValuePair<Query, int> queryAndCount in queriesAndCounts.GetEntrySet())
        {
            Query q = queryAndCount.Key;
            int count = queryAndCount.Value;
            TopDocs td = searcher.Search(q, int.MaxValue);
            AssertEquals(count, td.TotalHits.Value);
        }
    }

    public virtual void TestSearchableField()
    {
        IndexSearcher taxoSearcher = NewSearcher(taxoIndexReader);
        ValidateSearchResults(taxoSearcher, new Dictionary<Query, int> { { new TermQuery(new Term("hasScore?", "yes")), 2 }, { new TermQuery(new Term("hasScore?", "no")), 6 } });
    }

    public virtual void TestReindex()
    {
        taxoWriter.ReindexWithNewOrdinalData(new OrdinalDataAppender(new Dictionary<string, long>()).Accept);
        taxoReader.Dispose();
        taxoReader = new DirectoryTaxonomyReader(taxoDir);
        taxoIndexReader = taxoReader.InternalIndexReader;

        IndexSearcher taxoSearcher = NewSearcher(taxoIndexReader);
        ValidateSearchResults(taxoSearcher, new Dictionary<Query, int> { { new TermQuery(new Term("hasScore?", "yes")), 0 }, { new TermQuery(new Term("hasScore?", "no")), 8 } });
    }
}
