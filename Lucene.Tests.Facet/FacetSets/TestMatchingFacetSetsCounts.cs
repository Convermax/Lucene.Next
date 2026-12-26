using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Util;

namespace Lucene.Facet.FacetSets;

public class TestMatchingFacetSetsCounts : FacetTestCase
{
    private static readonly int FordOrd = 100;
    private static readonly int ToyotaOrd = 101;
    private static readonly int ChevyOrd = 102;
    private static readonly int NissanOrd = 103;
    private static readonly int[] ManufacturerOrds = new int[] { FordOrd, ToyotaOrd, ChevyOrd, NissanOrd };

    public virtual void TestInvalidTopN()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);

        Document doc = new Document();
        doc.Add(FacetSetsField.Create("field", new LongFacetSet(123, 456)));
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeLongs, new ExactFacetSetMatcher("Test", new LongFacetSet(123, 456)));

        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(0, "field"));

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestInconsistentNumOfIndexedDimensions()
    {
        AssumeTrue("Test designed to work only with assertions enabled.", TestAssertsEnabled);

        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);

        Document doc = new Document();
        doc.Add(FacetSetsField.Create("field", new LongFacetSet(123, 456)));
        w.AddDocument(doc);

        doc = new Document();
        doc.Add(FacetSetsField.Create("field", new LongFacetSet(123)));
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => new MatchingFacetSetsCounts("field", fc, DecodeLongs, new ExactFacetSetMatcher("Test", new LongFacetSet(1))));

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestTopChildren()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);

        // As a test scenario, we're faceting on the number of vehicles produced per day/make
        // combination over the past 30 days:
        int numBins = 30;
        int[] expectedCounts = new int[numBins * ManufacturerOrds.Length];
        FacetSetMatcher[] facetSetMatchers = new FacetSetMatcher[numBins * ManufacturerOrds.Length];

        int totalDocs = 0;
        int totalNonZeroBins = 0;
        int index = 0;
        for (int i = 0; i < numBins; i++)
        {
            foreach (int ord in ManufacturerOrds)
            {
                facetSetMatchers[index] = new ExactFacetSetMatcher(string.Format(Locale.Root, "{0}:{1}", i, ord), new LongFacetSet(i, ord));

                int carsManufactured = RandomNumbers.RandomIntBetween(Random(), 0, 100);
                for (int k = 0; k < carsManufactured; k++)
                {
                    // Create a document for every vehicle produced:
                    Document doc = new Document();
                    doc.Add(FacetSetsField.Create("field", new LongFacetSet(i, ord)));
                    w.AddDocument(doc);
                }

                if (carsManufactured > 0)
                {
                    totalNonZeroBins++;
                }

                totalDocs += carsManufactured;
                expectedCounts[index] = carsManufactured;
                index++;
            }
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeLongs, facetSetMatchers);

        // Sort by count (high-to-low) and tie-break on label, same as in
        // MatchingFacetCounts#getTopChildren:
        int[] originalIndexes = new int[expectedCounts.Length];
        for (int i = 0; i < originalIndexes.Length; i++)
        {
            originalIndexes[i] = i;
        }

        new AnonymousInPlaceMergeSorter(expectedCounts, originalIndexes).Sort(0, expectedCounts.Length);
        int topN = 10;
        LabelAndValue[] expected = new LabelAndValue[topN];
        for (int i = 0; i < topN; i++)
        {
            int count = expectedCounts[i];
            int dayBin = originalIndexes[i] / ManufacturerOrds.Length;
            int ordIndex = originalIndexes[i] % ManufacturerOrds.Length;
            expected[i] = new LabelAndValue(string.Format(Locale.Root, "{0}:{1}", dayBin, ManufacturerOrds[ordIndex]), count);
        }

        FacetResult result = facets.GetTopChildren(topN, "field");
        AssertFacetResult(result, "field", new string[0], totalNonZeroBins, totalDocs, expected);

        r.Dispose();
        d.Dispose();
    }

    private sealed class AnonymousInPlaceMergeSorter(int[] expectedCounts, int[] originalIndexes) : InPlaceMergeSorter
    {
        protected override int Compare(int i, int j)
        {
            int cmp = expectedCounts[j].CompareTo(expectedCounts[i]);
            if (cmp == 0)
            {
                int dayBinI = originalIndexes[i] / ManufacturerOrds.Length;
                int dayBinJ = originalIndexes[j] / ManufacturerOrds.Length;
                int ordIndexI = originalIndexes[i] % ManufacturerOrds.Length;
                int ordIndexJ = originalIndexes[j] % ManufacturerOrds.Length;
                string labelI = string.Format(Locale.Root, "{0}:{1}", dayBinI, ManufacturerOrds[ordIndexI]);
                string labelJ = string.Format(Locale.Root, "{0}:{1}", dayBinJ, ManufacturerOrds[ordIndexJ]);
                cmp = new BytesRef(labelI).CompareTo(new BytesRef(labelJ));
            }

            return cmp;
        }

        protected override void Swap(int i, int j)
        {
            int tmp = expectedCounts[i];
            expectedCounts[i] = expectedCounts[j];
            expectedCounts[j] = tmp;
            tmp = originalIndexes[i];
            originalIndexes[i] = originalIndexes[j];
            originalIndexes[j] = tmp;
        }
    }
}
