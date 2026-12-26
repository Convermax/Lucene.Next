using Lucene.Documents;
using Lucene.Facet.Ranges;
using Lucene.Facet.SortedSet;
using Lucene.Facet.Taxonomy;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using DoubleRange = Lucene.Facet.Ranges.DoubleRange;
using LongRange = Lucene.Facet.Ranges.LongRange;

namespace Lucene.Facet;

/// <summary>
/// Our own: hits are kept and counted many at a time, in ways that Java does not have. The counts have to be those that a look at every document gives, however
/// many documents match, whether each has values or not, and in how many segments they are.
/// </summary>
public class TestFacetsByBlock : FacetTestCase
{
    // of how many documents one has the word
    private static readonly double[] Gaps = [1, 1.5, 4, 20, 300, 4000];

    private sealed record Item(int[] Words, string[] Colors, string Size, long[] Prices, double? Weight);

    public virtual void TestAllHaveValues() => Check(everyHasValues: true);

    public virtual void TestSomeHaveValues() => Check(everyHasValues: false);

    private void Check(bool everyHasValues)
    {
        int count = AtLeast(5_000), distinct = 1 << TestUtil.NextInt(Random(), 1, 12), most = Random().NextInt(3) == 0 ? 12 : 1 + Random().NextInt(3);
        long scale = Random().NextInt(4) == 0 ? 1L << 40 : 1;
        Item[] items = Enumerable.Range(0, count).Select(_ => new Item(
            Enumerable.Range(0, Gaps.Length).Where(w => Random().NextDouble() * Gaps[w] < 1).ToArray(),
            Enumerable.Range(0, Some(most)).Select(_ => "color" + Random().NextInt(distinct)).Distinct().ToArray(),
            Some(1) == 1 ? "size" + Random().NextInt(30) : null,
            Enumerable.Range(0, Some(most)).Select(_ => (Random().NextInt(1000) - 200) * scale).ToArray(),
            Some(1) == 1 ? Random().NextInt(1000) / 10.0 - 20 : null)).ToArray();
        int Some(int upTo) => everyHasValues ? 1 + Random().NextInt(upTo) : Random().NextInt(upTo + 1);

        FacetsConfig config = new FacetsConfig();
        config.SetMultiValued("color", true);
        config.SetMultiValued("ssdv_color", true);
        config.SetIndexFieldName("ssdv_color", "ssdv_colors");
        config.SetIndexFieldName("ssdv_size", "ssdv_sizes");
        using Directory dir = NewDirectory(), taxoDir = NewDirectory();
        using (DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir))
        using (IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))
        {
            Codec = TestUtil.GetDefaultCodec(),
            MergePolicy = NoMergePolicy.Instance,
            MaxBufferedDocs = Random().NextBoolean() ? count : TestUtil.NextInt(Random(), 1000, count),
            RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush
        }))
        {
            foreach (Item item in items)
            {
                Document doc = new Document { new TextField("text", string.Join(' ', item.Words.Select(w => "w" + w)), Field.Store.No) };
                foreach (string color in item.Colors)
                {
                    doc.Add(new FacetField("color", color));
                    doc.Add(new SortedSetDocValuesFacetField("ssdv_color", color));
                }

                if (item.Size != null)
                {
                    doc.Add(new FacetField("size", item.Size));
                    doc.Add(new SortedSetDocValuesFacetField("ssdv_size", item.Size));
                }

                foreach (long price in item.Prices)
                    doc.Add(new SortedNumericDocValuesField("prices", price));
                if (item.Prices.Length > 0)
                    doc.Add(new NumericDocValuesField("price", item.Prices[0]));
                if (item.Weight is { } weight)
                    doc.Add(new DoubleDocValuesField("weight", weight));
                writer.AddDocument(config.Build(taxoWriter, doc));
            }
        }

        using DirectoryReader reader = DirectoryReader.Open(dir);
        using DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        // no other wrapper, or the ways to test do not exist
        IndexSearcher searcher = new IndexSearcher(reader) { QueryCache = null };
        SortedSetDocValuesReaderState colors = new DefaultSortedSetDocValuesReaderState(reader, "ssdv_colors", config), sizes = new DefaultSortedSetDocValuesReaderState(reader, "ssdv_sizes", config);
        for (int w = -1; w < Gaps.Length; w++)
        {
            Query query = w == -1 ? MatchAllDocsQuery.Instance : new TermQuery(new Term("text", "w" + w));
            Item[] hits = items.Where(item => w == -1 || item.Words.Contains(w)).ToArray();
            FacetsCollector collector = Random().NextBoolean() ? searcher.Search(query, new FacetsCollectorManager()) : FacetsCollectorManager.Search(searcher, query, 10, new FacetsCollectorManager()).FacetsCollector;
            AssertEquals(hits.Length, collector.GetMatchingDocs().Sum(docs => docs.TotalHits));

            Dictionary<string, int> byColor = Count(hits.SelectMany(item => item.Colors)), bySize = Count(hits.Where(item => item.Size != null).Select(item => item.Size));
            Same(byColor, new FastTaxonomyFacetCounts(taxoReader, config, collector).GetAllChildren("color"));
            Same(bySize, new FastTaxonomyFacetCounts(taxoReader, config, collector).GetAllChildren("size"));
            Same(byColor, new SortedSetDocValuesFacetCounts(colors, collector).GetAllChildren("ssdv_color"));
            Same(bySize, new SortedSetDocValuesFacetCounts(sizes, collector).GetAllChildren("ssdv_size"));
            if (w == -1)
            {
                Same(byColor, new FastTaxonomyFacetCounts(FacetsConfig.DefaultIndexFieldName, reader, taxoReader, config).GetAllChildren("color"));
                Same(byColor, new SortedSetDocValuesFacetCounts(colors).GetAllChildren("ssdv_color"));
                Same(bySize, new SortedSetDocValuesFacetCounts(sizes).GetAllChildren("ssdv_size"));
            }

            for (int round = 0; round < 5; round++)
            {
                LongRange[] ranges = Ranges(scale);
                FacetResult result = new LongRangeFacetCounts("price", collector, ranges).GetAllChildren("price");
                Same(ranges, hits.Where(item => item.Prices.Length > 0).Select(item => item.Prices[..1]), result);
                result = new LongRangeFacetCounts("prices", collector, ranges).GetAllChildren("prices");
                Same(ranges, hits.Where(item => item.Prices.Length > 0).Select(item => item.Prices), result);

                DoubleRange[] weights = Enumerable.Range(0, Random().NextInt(5)).Select(i => new DoubleRange("r" + i, i * 13 - 10, true, i * 13 + Random().NextInt(20), false)).Where(r => r.Min <= r.Max).ToArray();
                result = new DoubleRangeFacetCounts("weight", collector, weights).GetAllChildren("weight");
                AssertEquals(weights.Length, result.LabelValues.Length);
                for (int i = 0; i < weights.Length; i++)
                    AssertEquals(weights[i].ToString(), hits.Count(item => item.Weight is { } weight && weights[i].Accept(weight)), result.LabelValues[i].Value.IntValue);
            }
        }
    }

    private static LongRange[] Ranges(long scale)
    {
        bool overlapping = Random().NextBoolean();
        int count = Random().NextInt(4) == 0 ? Random().NextInt(60) : Random().NextInt(8);
        List<LongRange> ranges = [];
        long from = -250;
        for (int i = 0; i < count; i++)
        {
            long min = overlapping ? Random().NextInt(1000) - 200 : from + Random().NextInt(20), max = min + 1 + Random().NextInt(overlapping ? 500 : 40);
            ranges.Add(new LongRange("r" + i, Random().NextInt(30) == 0 && ranges.Count == 0 ? long.MinValue : min * scale, true, Random().NextInt(30) == 0 && i == count - 1 ? long.MaxValue : max * scale, false));
            from = max;
        }

        return ranges.ToArray();
    }

    private static Dictionary<string, int> Count(IEnumerable<string> labels) => labels.GroupBy(label => label).ToDictionary(group => group.Key, group => group.Count());

    private static void Same(Dictionary<string, int> expected, FacetResult result)
    {
        if (result == null)
        {
            AssertEquals(0, expected.Count);
            return;
        }

        AssertEquals(expected.Count, result.LabelValues.Length);
        foreach (LabelAndValue found in result.LabelValues)
            AssertEquals(found.Label, expected[found.Label], found.Value.IntValue);
    }

    private static void Same(LongRange[] ranges, IEnumerable<long[]> values, FacetResult result)
    {
        long[][] all = values.ToArray();
        AssertEquals(ranges.Length, result.LabelValues.Length);
        for (int i = 0; i < ranges.Length; i++)
            AssertEquals(ranges[i].ToString(), all.Count(some => some.Any(ranges[i].Accept)), result.LabelValues[i].Value.IntValue);
        AssertEquals(all.Count(some => ranges.Any(range => some.Any(range.Accept))), result.Value.IntValue);
    }
}
