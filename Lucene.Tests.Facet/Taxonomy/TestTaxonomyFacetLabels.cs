using Lucene.Documents;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Util;
using MatchingDocs = Lucene.Facet.FacetsCollector.MatchingDocs;

namespace Lucene.Facet.Taxonomy;

public class TestTaxonomyFacetLabels : FacetTestCase
{
    private IList<Document> PrepareDocuments()
    {
        IList<Document> docs = new List<Document>();

        Document doc = new Document();
        doc.Add(new FacetField("Author", "Bob"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "15"));
        docs.Add(doc);

        doc = new Document();
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "20"));
        docs.Add(doc);

        doc = new Document();
        doc.Add(new FacetField("Author", "Tom"));
        doc.Add(new FacetField("Publish Date", "2012", "1", "1"));
        docs.Add(doc);

        doc = new Document();
        doc.Add(new FacetField("Author", "Susan"));
        doc.Add(new FacetField("Publish Date", "2012", "1", "7"));
        docs.Add(doc);

        doc = new Document();
        doc.Add(new FacetField("Author", "Frank"));
        doc.Add(new FacetField("Publish Date", "1999", "5", "5"));
        docs.Add(doc);

        return docs;
    }

    private IList<int> AllDocIds(MatchingDocs m, bool decreasingDocIds)
    {
        DocIdSetIterator disi = m.Bits.GetIterator();
        IList<int> docIds = new List<int>();
        while (disi.NextDoc() != DocIdSetIterator.NoMoreDocs)
        {
            docIds.Add(disi.DocID);
        }

        if (decreasingDocIds == true)
        {
            Collections.Reverse(docIds);
        }

        return docIds;
    }

    private IList<FacetLabel> LookupFacetLabels(TaxonomyFacetLabels taxoLabels, IList<MatchingDocs> matchingDocs)
    {
        return LookupFacetLabels(taxoLabels, matchingDocs, null, false);
    }

    private IList<FacetLabel> LookupFacetLabels(TaxonomyFacetLabels taxoLabels, IList<MatchingDocs> matchingDocs, string dimension)
    {
        return LookupFacetLabels(taxoLabels, matchingDocs, dimension, false);
    }

    private IList<FacetLabel> LookupFacetLabels(TaxonomyFacetLabels taxoLabels, IList<MatchingDocs> matchingDocs, string dimension, bool decreasingDocIds)
    {
        IList<FacetLabel> facetLabels = new List<FacetLabel>();

        foreach (MatchingDocs m in matchingDocs)
        {
            TaxonomyFacetLabels.FacetLabelReader facetLabelReader = taxoLabels.GetFacetLabelReader(m.Context);
            IList<int> docIds = AllDocIds(m, decreasingDocIds);
            FacetLabel facetLabel;
            foreach (int docId in docIds)
            {
                while (true)
                {
                    if (dimension != null)
                    {
                        facetLabel = facetLabelReader.NextFacetLabel(docId, dimension);
                    }
                    else
                    {
                        facetLabel = facetLabelReader.NextFacetLabel(docId);
                    }

                    if (facetLabel == null)
                    {
                        break;
                    }

                    facetLabels.Add(facetLabel);
                }
            }
        }

        return facetLabels;
    }

    public virtual void TestBasic()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // Writes facet ords to a separate directory from the main index:
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("Publish Date", true);

        foreach (Document doc in PrepareDocuments())
        {
            writer.AddDocument(config.Build(taxoWriter, doc));
        }

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());
        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        FacetsCollector fc = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        TaxonomyFacetLabels taxoLabels = new TaxonomyFacetLabels(taxoReader, FacetsConfig.DefaultIndexFieldName);

        // Check labels for all dimensions
        IList<FacetLabel> facetLabels = LookupFacetLabels(taxoLabels, fc.GetMatchingDocs());
        AssertEquals("Incorrect number of facet labels received", 10, facetLabels.Count);

        // Check labels for all dimensions
        AssertTrue(facetLabels.Where(l => "Author".Equals(l.Components[0])).Select(l => l.Components[1]).ToHashSet().SetEquals(new[] { "Bob", "Lisa", "Susan", "Frank", "Tom" }));

        AssertTrue(facetLabels.Where(l => "Publish Date".Equals(l.Components[0])).Select(l => string.Join("/", l.Components[1], l.Components[2], l.Components[3])).ToHashSet().SetEquals(new[] { "2010/10/15", "2010/10/20", "2012/1/1", "2012/1/7", "1999/5/5" }));

        // Check labels for a specific dimension
        facetLabels = LookupFacetLabels(taxoLabels, fc.GetMatchingDocs(), "Publish Date");
        AssertEquals("Incorrect number of facet labels received for 'Publish Date'", 5, facetLabels.Count);

        AssertTrue(facetLabels.Select(l => string.Join("/", l.Components[1], l.Components[2], l.Components[3])).ToHashSet().SetEquals(new[] { "2010/10/15", "2010/10/20", "2012/1/1", "2012/1/7", "1999/5/5" }));

        try
        {
            facetLabels = LookupFacetLabels(taxoLabels, fc.GetMatchingDocs(), null, true);
            Fail("IllegalArgumentException was not thrown for using docIds supplied in decreasing order");
        }
        catch (ArgumentException ae)
        {
            AssertTrue(ae.GetMessage().Contains("docs out of order"));
        }

        try
        {
            facetLabels = LookupFacetLabels(taxoLabels, fc.GetMatchingDocs(), "Publish Date", true);
            Fail("Assertion error was not thrown for using docIds supplied in decreasing order");
        }
        catch (ArgumentException ae)
        {
            AssertTrue(ae.GetMessage().Contains("docs out of order"));
        }

        writer.Dispose();
        IOUtils.Dispose(taxoWriter, searcher.IndexReader, taxoReader, taxoDir, dir);
    }
}
