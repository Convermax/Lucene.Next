using Lucene.Documents;
using Lucene.Facet.Taxonomy;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Util;
using MatchingDocs = Lucene.Facet.FacetsCollector.MatchingDocs;

namespace Lucene.Facet;

public class TestRandomSamplingFacetsCollector : FacetTestCase
{
    // The first 50 chi-square value for p-value=0.05, taken from:
    // http://en.wikibooks.org/wiki/Engineering_Tables/Chi-Squared_Distibution
    private static readonly float[] ChiSquareValues = new float[] { 0.0F, 3.841F, 5.991F, 7.815F, 9.488F, 11.07F, 12.592F, 14.067F, 15.507F, 16.919F, 18.307F, 19.675F, 21.026F, 22.362F, 23.685F, 24.996F, 26.296F, 27.587F, 28.869F, 30.144F, 31.41F, 32.671F, 33.924F, 35.172F, 36.415F, 37.652F, 38.885F, 40.113F, 41.337F, 42.557F, 43.773F, 44.985F, 46.194F, 47.4F, 48.602F, 49.802F, 50.998F, 52.192F, 53.384F, 54.572F, 55.758F, 56.942F, 58.124F, 59.304F, 60.481F, 61.656F, 62.83F, 64.001F, 65.171F, 66.339F, 67.505F };

    public virtual void TestRandomSampling()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        Random random = Random();
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir);
        RandomIndexWriter writer = new RandomIndexWriter(random, dir);

        FacetsConfig config = new FacetsConfig();
        int numCategories = 10;
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(new StringField("EvenOdd", (i % 2 == 0) ? "even" : "odd", Field.Store.No));
            doc.Add(new FacetField("iMod10", JavaText.Format(i % numCategories)));
            writer.AddDocument(config.Build(taxoWriter, doc));
        }

        writer.ForceMerge(ChiSquareValues.Length - 1);

        // NRT open
        IndexSearcher searcher = NewSearcher(writer.GetReader());
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);
        IOUtils.Dispose(writer, taxoWriter);

        // Test empty results
        ICollectorManager<RandomSamplingFacetsCollector, RandomSamplingFacetsCollector> fcm = RandomSamplingFacetsCollector.CreateManager(numDocs / 10, random.NextLong());
        // There should be no divisions by zero
        RandomSamplingFacetsCollector collectRandomZeroResults = searcher.Search(new TermQuery(new Term("EvenOdd", "NeverMatches")), fcm);

        // There should be no divisions by zero and no null result
        AssertNotNull(collectRandomZeroResults.GetMatchingDocs());

        // There should be no results at all
        foreach (MatchingDocs doc in collectRandomZeroResults.GetMatchingDocs())
        {
            AssertEquals(0, doc.TotalHits);
        }

        // Now start searching and retrieve results.

        // Use a query to select half of the documents.
        TermQuery query = new TermQuery(new Term("EvenOdd", "even"));

        // 10% of total docs, 20% of the hits
        fcm = RandomSamplingFacetsCollector.CreateManager(numDocs / 10, random.NextLong());
        RandomSamplingFacetsCollector random10Percent = searcher.Search(query, fcm);
        IList<MatchingDocs> matchingDocs = random10Percent.GetMatchingDocs();

        // count the total hits and sampled docs, also store the number of sampled
        // docs per segment
        int totalSampledDocs = 0, totalHits = 0;
        int[] numSampledDocs = new int[matchingDocs.Count];
        //    System.out.println("numSegments=" + numSampledDocs.length);
        for (int i = 0; i < numSampledDocs.Length; i++)
        {
            MatchingDocs md = matchingDocs[i];
            DocIdSetIterator iter = md.Bits.GetIterator();
            while (iter.NextDoc() != DocIdSetIterator.NoMoreDocs) ++numSampledDocs[i];
            totalSampledDocs += numSampledDocs[i];
            totalHits += md.TotalHits;
        }

        // compute the chi-square value for the sampled documents' distribution
        float chi_square = 0;
        for (int i = 0; i < numSampledDocs.Length; i++)
        {
            MatchingDocs md = matchingDocs[i];
            float ei = (float)md.TotalHits / totalHits;
            if (ei > 0.0F)
            {
                float oi = (float)numSampledDocs[i] / totalSampledDocs;
                chi_square += (float)(Math.Pow(ei - oi, 2) / ei);
            }
        }

        // Verify that the chi-square value isn't too big. According to
        // http://en.wikipedia.org/wiki/Chi-squared_distribution#Table_of_.CF.872_value_vs_p-value,
        // we basically verify that there is a really small chance of hitting a very
        // bad sample (p-value < 0.05), for n-degrees of freedom. The number 'n' depends
        // on the number of segments.
        AssertTrue("chisquare not statistically significant enough: " + JavaText.Format(chi_square), chi_square < ChiSquareValues[numSampledDocs.Length]);

        // Test amortized counts - should be 5X the sampled count, but maximum numDocs/10
        FastTaxonomyFacetCounts random10FacetCounts = new FastTaxonomyFacetCounts(taxoReader, config, random10Percent);
        FacetResult random10Result = random10FacetCounts.GetTopChildren(10, "iMod10");
        FacetResult amortized10Result = random10Percent.AmortizeFacetCounts(random10Result, config, searcher);
        for (int i = 0; i < amortized10Result.LabelValues.Length; i++)
        {
            LabelAndValue amortized = amortized10Result.LabelValues[i];
            LabelAndValue sampled = random10Result.LabelValues[i];
            // since numDocs may not divide by 10 exactly, allow for some slack in the amortized count
            AssertEquals(amortized.Value.FloatValue, Math.Min(5 * sampled.Value.FloatValue, numDocs / 10.0F), 1.0);
        }

        IOUtils.Dispose(searcher.IndexReader, taxoReader, dir, taxoDir);
    }
}
