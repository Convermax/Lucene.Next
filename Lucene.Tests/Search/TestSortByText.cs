using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Our own: where every document has a text, a search sorted by it takes the ordinals from the decoded block, without the iterator of the values. The
/// hits are those that sorting by hand finds, whatever part of the documents has a text and however far the matches are apart.
/// </summary>
public class TestSortByText : LuceneTestCase
{
    public virtual void TestAgainstSortingByHand()
    {
        for (int round = 0; round < 6; round++)
        {
            CompareWithSortingByHand();
        }
    }

    private static void CompareWithSortingByHand()
    {
        using Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig();
        config.MergePolicy = NoMergePolicy.Instance;
        if (Random().NextInt(4) != 0)
        {
            config.Codec = TestUtil.GetDefaultCodec();
        }

        var texts = new List<string>();
        var numbers = new List<int>();
        int[] gaps = [1, 3, 40, 700];
        using (var writer = new IndexWriter(dir, config))
        {
            // Mostly a text is in one segment only, and those of the others lie between them: then the last hit so far has no ordinal here.
            bool shared = Random().NextInt(3) == 0;
            for (int segment = 0; segment < 4; segment++)
            {
                int count = TestUtil.NextInt(Random(), 1, 1500), different = new[] { 2, 6, 300, 100_000 }[Random().NextInt(4)];
                int without = Random().NextInt(3) != 0 ? 0 : Random().NextInt(100); // percent
                for (int i = 0; i < count; i++)
                {
                    var doc = new Document();
                    string text = Random().NextInt(100) < without ? null : "t" + (Random().NextInt(different) * 4 + (shared ? 0 : segment)).ToString("d6");
                    if (text != null)
                    {
                        doc.Add(new SortedDocValuesField("text", new BytesRef(text)));
                    }

                    numbers.Add(Random().NextInt(5));
                    doc.Add(new NumericDocValuesField("number", numbers[^1]));
                    foreach (int gap in gaps)
                    {
                        if (texts.Count % gap == 0)
                        {
                            doc.Add(new StringField("every", gap.ToString(), Field.Store.No));
                        }
                    }

                    texts.Add(text);
                    writer.AddDocument(doc);
                }

                writer.Commit();
            }
        }

        using DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(texts.Count, reader.MaxDoc);
        foreach (int gap in gaps)
        {
            var query = new TermQuery(new Term("every", gap.ToString()));
            foreach (bool reverse in new[] { false, true })
            {
                foreach (bool missingLast in new[] { false, true })
                {
                    var byText = new SortField("text", SortFieldType.String, reverse, missingLast ? SortField.StringLast : SortField.StringFirst);
                    int Order(int a, int b) => texts[a] == null || texts[b] == null
                        ? texts[a] == texts[b] ? 0 : texts[a] == null == missingLast ? 1 : -1
                        : string.CompareOrdinal(texts[a], texts[b]);
                    Comparer<int> comparer = Comparer<int>.Create((a, b) => reverse ? Order(b, a) : Order(a, b));
                    IEnumerable<int> matches = Enumerable.Range(0, texts.Count).Where(doc => doc % gap == 0);
                    Check(reader, query, new Sort(byText), [.. matches.OrderBy(doc => doc, comparer)]);
                    Check(reader, query, new Sort(new SortField("number", SortFieldType.Int), byText), [.. matches.OrderBy(doc => numbers[doc]).ThenBy(doc => doc, comparer)]);
                }
            }
        }
    }

    private static void Check(DirectoryReader reader, Query query, Sort sort, int[] expected)
    {
        int hits = TestUtil.NextInt(Random(), 1, 60);
        var searcher = new IndexSearcher(reader);
        string of = $"{query} by {sort}, {hits} hits";
        AssertEquals(of, expected.Take(hits), searcher.Search(query, hits, sort).ScoreDocs.Select(hit => hit.Doc));

        // as a program does it that walks over the matches itself
        TopFieldCollector collector = new TopFieldCollectorManager(sort, hits, int.MaxValue).NewCollector();
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), collector.ScoreMode, 1f);
        foreach (LeafReaderContext leaf in reader.Leaves)
        {
            ILeafCollector leafCollector = collector.GetLeafCollector(leaf);
            Scorer scorer = weight.GetScorer(leaf);
            if (scorer != null)
            {
                leafCollector.SetScorer(scorer);
                DocIdSetIterator iterator = scorer.GetIterator();
                for (int doc = iterator.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = iterator.NextDoc())
                {
                    leafCollector.Collect(doc);
                }
            }
        }

        AssertEquals(of + ", one by one", expected.Take(hits), collector.GetTopDocs().ScoreDocs.Select(hit => hit.Doc));
    }
}
