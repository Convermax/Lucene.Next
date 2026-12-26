using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Our own: the best hits are found block by block, in ways that Java does not have. They have to be the best of all hits, whatever the query, the sort and
/// the way the values are stored.
/// </summary>
public class TestBestHitsByBlock : LuceneTestCase
{
    // of how many documents one has the word
    private static readonly double[] Gaps = [1.2, 2, 4, 5, 8, 20, 60, 500];

    private Directory dir;
    private DirectoryReader reader;
    private int maxDoc;
    private int[] ints;
    private long[] longs;
    private float[] floats;
    private double[] doubles;
    private string[] texts;

    private void Index(bool withMissing, Sort order = null)
    {
        dir = NewDirectory();
        maxDoc = AtLeast(12_000);
        ints = new int[maxDoc];
        longs = new long[maxDoc];
        floats = new float[maxDoc];
        doubles = new double[maxDoc];
        texts = new string[maxDoc];
        IndexWriterConfig config = new IndexWriterConfig(new MockAnalyzer(Random()))
        {
            Codec = TestUtil.GetDefaultCodec(),
            MergePolicy = NoMergePolicy.Instance,
            MaxBufferedDocs = Random().NextBoolean() ? maxDoc : TestUtil.NextInt(Random(), 3000, maxDoc),
            RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush
        };
        if (order != null)
            config.IndexSort = order;
        using IndexWriter writer = new IndexWriter(dir, config);
        int distinct = 1 << TestUtil.NextInt(Random(), 1, 18);
        for (int doc = 0; doc < maxDoc; doc++)
        {
            Document document = new Document();
            List<string> words = [];
            for (int w = 0; w < Gaps.Length; w++)
            {
                if (Random().NextDouble() * Gaps[w] < 1)
                    words.AddRange(Enumerable.Repeat("w" + w, Random().NextInt(30) == 0 ? 1 + Random().NextInt(20) : 1 + Random().NextInt(2)));
            }

            // fields of very different lengths
            words.AddRange(Enumerable.Repeat("x", Random().NextInt(1 << Random().NextInt(8))));
            document.Add(new TextField("text", string.Join(' ', words), Field.Store.No));
            ints[doc] = Random().NextInt(distinct) - distinct / 3;
            longs[doc] = Random().NextInt(10) == 0 ? Random().NextLong() : Random().NextInt(distinct) * 1000L;
            floats[doc] = Random().NextInt(50) == 0 ? Random().NextBoolean() ? -0F : float.NegativeInfinity : (Random().NextFloat() - 0.5F) * distinct;
            doubles[doc] = Random().NextInt(50) == 0 ? double.MaxValue : (Random().NextDouble() - 0.5) * distinct;
            texts[doc] = "t" + Random().NextInt(distinct).ToString("000000");
            document.Add(new IntPoint("int", ints[doc]));
            document.Add(new NumericDocValuesField("int", ints[doc]));
            document.Add(new NumericDocValuesField("long", longs[doc]));
            document.Add(new FloatDocValuesField("float", floats[doc]));
            document.Add(new DoubleDocValuesField("double", doubles[doc]));
            document.Add(new SortedDocValuesField("title", new BytesRef(texts[doc])));
            if (!withMissing || doc % 5 != 0)
                document.Add(new NumericDocValuesField("some", ints[doc]));
            document.Add(new StringField("tenth", (doc % 10).ToString(), Field.Store.No));
            writer.AddDocument(document);
        }

        if (Random().NextBoolean())
            writer.DeleteDocuments(new Term("tenth", "3"));
        reader = DirectoryReader.Open(writer);
    }

    private void Dispose_()
    {
        reader.Dispose();
        dir.Dispose();
    }

    private static Query Word() => new TermQuery(new Term("text", "w" + Random().NextInt(Gaps.Length)));

    private Query Filter()
    {
        int a = ints[Random().NextInt(maxDoc)], b = ints[Random().NextInt(maxDoc)];
        return Random().NextInt(5) switch
        {
            0 => Word(),
            1 => IntPoint.NewRangeQuery("int", Math.Min(a, b), Math.Max(a, b)),
            2 => NumericDocValuesField.NewSlowRangeQuery("int", Math.Min(a, b), Math.Max(a, b)),
            3 => NumericDocValuesField.NewSlowRangeQuery("some", Math.Min(a, b), Math.Max(a, b)),
            _ => new TermQuery(new Term("tenth", Random().NextInt(10).ToString()))
        };
    }

    private Query RandomQuery()
    {
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        switch (Random().NextInt(6))
        {
            case 0:
                return Word();
            case 1:
                return Random().NextBoolean() ? MatchAllDocsQuery.Instance : new ConstantScoreQuery(Filter());
            case 2: // one word with filters
                builder.Add(Word(), Occur.Must);
                for (int i = Random().NextInt(3); i >= 0; i--)
                    builder.Add(Filter(), Occur.Filter);
                break;
            case 3: // all required
                for (int i = Random().NextInt(3); i >= -1; i--)
                    builder.Add(Word(), Occur.Must);
                if (Random().NextInt(3) == 0)
                    builder.Add(Filter(), Occur.Filter);
                break;
            case 4: // any of them, with a filter now and then
                for (int i = Random().NextInt(5); i >= -1; i--)
                    builder.Add(new BoostQuery(Word(), Random().NextInt(4) == 0 ? 0F : 0.5F + Random().NextFloat()), Occur.Should);
                if (Random().NextInt(3) == 0)
                    builder.Add(Filter(), Occur.Filter).SetMinimumNumberShouldMatch(1);
                break;
            default:
                builder.Add(Word(), Occur.Must).Add(Word(), Occur.Should);
                if (Random().NextBoolean())
                    builder.Add(Filter(), Occur.MustNot);
                break;
        }

        return builder.Build();
    }

    public virtual void TestByScore()
    {
        Index(true);
        IndexSearcher searcher = new IndexSearcher(reader) { QueryCache = null };
        for (int round = 0; round < 400; round++)
        {
            searcher.Similarity = Random().NextBoolean() ? new BM25Similarity() : new ClassicSimilarity();
            Query query = RandomQuery();
            int n = TestUtil.NextInt(Random(), 1, 60);
            TopDocs all = searcher.Search(query, new TopScoreDocCollectorManager(n, null, int.MaxValue));
            TopDocs best = searcher.Search(query, new TopScoreDocCollectorManager(n, null, Random().NextInt(200)));
            AssertEquals(query.ToString(), all.ScoreDocs.Length, best.ScoreDocs.Length);
            for (int i = 0; i < all.ScoreDocs.Length; i++)
            {
                AssertEquals(query + ", hit " + i, all.ScoreDocs[i].Doc, best.ScoreDocs[i].Doc);
                AssertEquals(query + ", hit " + i, all.ScoreDocs[i].Score, best.ScoreDocs[i].Score, 0F);
            }

            AssertTrue(best.TotalHits.Relation == TotalHitsRelation.EqualTo ? best.TotalHits.Value == all.TotalHits.Value : best.TotalHits.Value <= all.TotalHits.Value);
        }

        Dispose_();
    }

    public virtual void TestBySort()
    {
        Index(true);
        IndexSearcher searcher = new IndexSearcher(reader) { QueryCache = null };
        for (int round = 0; round < 300; round++)
        {
            Query query = RandomQuery();
            bool[] matches = new bool[maxDoc];
            foreach (ScoreDoc hit in searcher.Search(query, maxDoc).ScoreDocs)
                matches[hit.Doc] = true;
            bool reverse = Random().NextBoolean();
            (SortField field, Comparison<int> compare) = Random().NextInt(6) switch
            {
                0 => (new SortField("int", SortFieldType.Int, reverse), (a, b) => ints[a].CompareTo(ints[b])),
                1 => (new SortField("long", SortFieldType.Long, reverse), (a, b) => longs[a].CompareTo(longs[b])),
                2 => (new SortField("float", SortFieldType.Float, reverse), (a, b) => FloatUtils.Compare(floats[a], floats[b])),
                3 => (new SortField("double", SortFieldType.Double, reverse), (a, b) => DoubleUtils.Compare(doubles[a], doubles[b])),
                4 => (new SortField("title", SortFieldType.String, reverse), (a, b) => string.CompareOrdinal(texts[a], texts[b])),
                _ => (new SortField("some", SortFieldType.Int, reverse), (Comparison<int>)((a, b) => (a % 5 == 0 ? 0 : ints[a]).CompareTo(b % 5 == 0 ? 0 : ints[b])))
            };
            int[] expected = Enumerable.Range(0, maxDoc).Where(doc => matches[doc]).ToArray();
            Array.Sort(expected, (a, b) => compare(a, b) is not 0 and int order ? reverse ? -order : order : a - b);
            int n = TestUtil.NextInt(Random(), 1, 60);
            TopFieldDocs best = searcher.Search(query, new TopFieldCollectorManager(new Sort(field), n, Random().NextBoolean() ? Random().NextInt(200) : int.MaxValue));
            AssertEquals(query + " " + field, Math.Min(n, expected.Length), best.ScoreDocs.Length);
            for (int i = 0; i < best.ScoreDocs.Length; i++)
                AssertEquals(query + " " + field + ", hit " + i, expected[i], best.ScoreDocs[i].Doc);
            if (best.TotalHits.Relation == TotalHitsRelation.EqualTo)
                AssertEquals(expected.Length, (int)best.TotalHits.Value);
            AssertEquals(query.ToString(), expected.Length, searcher.Count(query));
        }

        Dispose_();
    }

    /// <summary>
    /// Where the index is in the order of the search, the hits after the best ones are only counted, and it is not an exception that ends the search.
    /// </summary>
    public virtual void TestBySortOfTheIndex()
    {
        SortField number = new SortField("int", SortFieldType.Int, Random().NextBoolean());
        SortField title = new SortField("title", SortFieldType.String, Random().NextBoolean());
        Index(true, new Sort(number, title));
        IndexSearcher searcher = new IndexSearcher(reader) { QueryCache = null };
        for (int round = 0; round < 400; round++)
        {
            Query query = RandomQuery();
            Sort sort = Random().NextInt(4) switch
            {
                0 => Sort.Indexorder,
                1 => new Sort(number, title),
                _ => new Sort(number)
            };
            int n = TestUtil.NextInt(Random(), 1, 60);
            int threshold = Random().NextInt(4) == 0 ? int.MaxValue : Random().NextInt(1 << Random().NextInt(14));
            // the page after some hit, now and then
            FieldDoc after = null;
            if (Random().NextInt(3) == 0 && searcher.Search(query, new TopFieldCollectorManager(sort, 100, null, int.MaxValue)).ScoreDocs is { Length: > 0 } hits)
                after = (FieldDoc)hits[Random().NextInt(hits.Length)];
            TopFieldDocs expected = searcher.Search(query, new OneByOneManager(new TopFieldCollectorManager(sort, n, after, threshold)));
            TopFieldDocs best = searcher.Search(query, new TopFieldCollectorManager(sort, n, after, threshold));
            string what = query + " by " + sort + ", " + n + " of " + threshold + (after == null ? "" : " after " + after);
            AssertEquals(what, expected.TotalHits, best.TotalHits);
            AssertEquals(what, expected.ScoreDocs.Length, best.ScoreDocs.Length);
            for (int i = 0; i < best.ScoreDocs.Length; i++)
            {
                AssertEquals(what + ", hit " + i, expected.ScoreDocs[i].Doc, best.ScoreDocs[i].Doc);
                AssertArrayEquals(((FieldDoc)expected.ScoreDocs[i]).Fields, ((FieldDoc)best.ScoreDocs[i]).Fields);
            }
        }

        Dispose_();
    }

    private sealed class OneByOneManager(TopFieldCollectorManager manager) : ICollectorManager<OneByOne, TopFieldDocs>
    {
        public OneByOne NewCollector() => new OneByOne(manager.NewCollector());

        public TopFieldDocs Reduce(ICollection<OneByOne> collectors) => manager.Reduce([.. collectors.Select(one => one.Collector)]);
    }

    /// <summary>
    /// Hands on one document after the other, as Java does.
    /// </summary>
    private sealed class OneByOne(TopFieldCollector collector) : FilterCollector(collector)
    {
        internal TopFieldCollector Collector => collector;

        public override ILeafCollector GetLeafCollector(LeafReaderContext context) => new Leaf(base.GetLeafCollector(context));

        private sealed class Leaf(ILeafCollector leaf) : FilterLeafCollector(leaf), ILeafCollector
        {
            public DocIdSetIterator GetCompetitiveIterator() => @in.GetCompetitiveIterator();
        }
    }
}
