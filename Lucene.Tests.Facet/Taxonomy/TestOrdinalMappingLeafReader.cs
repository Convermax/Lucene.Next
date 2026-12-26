using System.Globalization;
using Lucene.Documents;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Util;
using MemoryOrdinalMap = Lucene.Facet.Taxonomy.Directories.DirectoryTaxonomyWriter.MemoryOrdinalMap;

namespace Lucene.Facet.Taxonomy;

public class TestOrdinalMappingLeafReader : FacetTestCase
{
    private static readonly int NumDocs = 100;
    private readonly FacetsConfig facetConfig = new FacetsConfig();

    [Before]
    public override void SetUp()
    {
        base.SetUp();
        facetConfig.SetMultiValued("tag", true);
        facetConfig.SetIndexFieldName("tag", "$tags"); // add custom index field name
    }

    public virtual void TestTaxonomyMergeUtils()
    {
        Directory srcIndexDir = NewDirectory();
        Directory srcTaxoDir = NewDirectory();
        BuildIndexWithFacets(srcIndexDir, srcTaxoDir, true);

        Directory targetIndexDir = NewDirectory();
        Directory targetTaxoDir = NewDirectory();
        BuildIndexWithFacets(targetIndexDir, targetTaxoDir, false);

        IndexWriter destIndexWriter = new IndexWriter(targetIndexDir, NewIndexWriterConfig());
        DirectoryTaxonomyWriter destTaxoWriter = new DirectoryTaxonomyWriter(targetTaxoDir);
        try
        {
            TaxonomyMergeUtils.Merge(srcIndexDir, srcTaxoDir, new MemoryOrdinalMap(), destIndexWriter, destTaxoWriter, facetConfig);
        }
        finally
        {
            IOUtils.Dispose(destIndexWriter, destTaxoWriter);
        }

        VerifyResults(targetIndexDir, targetTaxoDir);

        IOUtils.Dispose(targetIndexDir, targetTaxoDir, srcIndexDir, srcTaxoDir);
    }

    private void VerifyResults(Directory indexDir, Directory taxoDir)
    {
        DirectoryReader indexReader = DirectoryReader.Open(indexDir);
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IndexSearcher searcher = NewSearcher(indexReader);

        FacetsCollector collector = FacetsCollectorManager.Search(searcher, MatchAllDocsQuery.Instance, 10, new FacetsCollectorManager()).FacetsCollector;

        // tag facets
        Facets tagFacets = new FastTaxonomyFacetCounts("$tags", taxoReader, facetConfig, collector);
        FacetResult result = tagFacets.GetTopChildren(10, "tag");
        foreach (LabelAndValue lv in result.LabelValues)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println(lv);
            }

            AssertEquals(NumDocs, lv.Value.IntValue);
        }

        // id facets
        Facets idFacets = new FastTaxonomyFacetCounts(taxoReader, facetConfig, collector);
        FacetResult idResult = idFacets.GetTopChildren(10, "id");
        AssertEquals(NumDocs, idResult.ChildCount);
        AssertEquals(NumDocs * 2, idResult.Value); // each "id" appears twice

        BinaryDocValues bdv = MultiDocValues.GetBinaryValues(indexReader, "bdv");
        BinaryDocValues cbdv = MultiDocValues.GetBinaryValues(indexReader, "cbdv");
        for (int i = 0; i < indexReader.MaxDoc; i++)
        {
            AssertEquals(i, bdv.NextDoc());
            AssertEquals(i, cbdv.NextDoc());
            AssertEquals(int.Parse(cbdv.BinaryValue.Utf8ToString(), CultureInfo.InvariantCulture), int.Parse(bdv.BinaryValue.Utf8ToString(), CultureInfo.InvariantCulture) * 2);
        }

        IOUtils.Dispose(indexReader, taxoReader);
    }

    private void BuildIndexWithFacets(Directory indexDir, Directory taxoDir, bool asc)
    {
        IndexWriterConfig config = NewIndexWriterConfig();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexDir, config);

        DirectoryTaxonomyWriter taxonomyWriter = new DirectoryTaxonomyWriter(taxoDir);
        for (int i = 1; i <= NumDocs; i++)
        {
            Document doc = new Document();
            for (int j = i; j <= NumDocs; j++)
            {
                int facetValue = asc ? j : NumDocs - j;
                doc.Add(new FacetField("tag", JavaText.Format(facetValue)));
            }
            // add a facet under default dim config
            doc.Add(new FacetField("id", JavaText.Format(i)));

            // make sure OrdinalMappingLeafReader ignores non-facet BinaryDocValues fields
            doc.Add(new BinaryDocValuesField("bdv", new BytesRef(JavaText.Format(i))));
            doc.Add(new BinaryDocValuesField("cbdv", new BytesRef(JavaText.Format(i * 2))));
            writer.AddDocument(facetConfig.Build(taxonomyWriter, doc));
        }

        taxonomyWriter.Commit();
        taxonomyWriter.Dispose();
        writer.Commit();
        writer.Dispose();
    }
}
