using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Grouping;

/// <summary>
/// Our own: the group of a document is found by a number, not by its value, as Java does it. The groups have to be those that a plain look at every
/// document gives, whether the field has few values or more than <see cref="TermGroupSelector"/> keeps an array for.
/// </summary>
public class TestGroupsByNumber : LuceneTestCase
{
    public virtual void TestAgainstEveryDocument()
    {
        const int MaxDoc = 20_000;
        int distinct = Random().NextInt(4) == 0 ? 1_000_000 : 1 << TestUtil.NextInt(Random(), 2, 12);
        string[] groups = new string[MaxDoc];
        int[] prices = new int[MaxDoc];
        int[] parts = new int[MaxDoc];
        using Directory dir = NewDirectory();
        using IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))
        {
            MergePolicy = NoMergePolicy.Instance,
            MaxBufferedDocs = Random().NextBoolean() ? MaxDoc : TestUtil.NextInt(Random(), 3000, MaxDoc),
            RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush
        });
        for (int doc = 0; doc < MaxDoc; doc++)
        {
            groups[doc] = Random().NextInt(20) == 0 ? null : "group" + Random().NextInt(distinct);
            prices[doc] = Random().NextInt(5000);
            parts[doc] = Random().NextInt(3);
            Document document = new Document();
            if (groups[doc] != null)
                document.Add(new SortedDocValuesField("group", new BytesRef(groups[doc])));
            document.Add(new NumericDocValuesField("price", prices[doc]));
            document.Add(new StringField("part", parts[doc].ToString(), Field.Store.No));
            writer.AddDocument(document);
        }

        using DirectoryReader reader = DirectoryReader.Open(writer);
        IndexSearcher searcher = new IndexSearcher(reader);
        for (int round = 0; round < 40; round++)
        {
            int part = Random().NextInt(3);
            Query query = new TermQuery(new Term("part", part.ToString()));
            bool descending = Random().NextBoolean();
            bool byPriceWithin = Random().NextBoolean();
            bool leaveOutNull = Random().NextBoolean();
            Sort byPrice = new Sort(new SortField("price", SortFieldType.Int, descending));
            int groupCount = TestUtil.NextInt(Random(), 1, Random().NextBoolean() ? 5 : 40);
            int docCount = TestUtil.NextInt(Random(), 1, 5);
            Func<GroupSelector<BytesRef>> selector = Random().NextInt(4) == 0 ? () => new ByValue("group") : () => new TermGroupSelector("group");

            int Price(int doc) => descending ? -prices[doc] : prices[doc];
            int[] matches = [.. Enumerable.Range(0, MaxDoc).Where(doc => parts[doc] == part)];
            (string Value, int[] Docs)[] expected = [.. matches
                .Where(doc => groups[doc] != null || leaveOutNull == false)
                .GroupBy(doc => groups[doc])
                .Select(group => (group.Key, Docs: group.OrderBy(Price).ThenBy(doc => doc).ToArray()))
                .OrderBy(group => Price(group.Docs[0])).ThenBy(group => group.Docs[0])
                .Take(groupCount)];

            ICollection<SearchGroup<BytesRef>> first = searcher.Search(query, new FirstPassGroupingCollectorManager<BytesRef>(selector, byPrice, 0, groupCount, leaveOutNull));
            AssertArrayEquals(expected.Select(group => group.Value).ToArray(), first.Select(group => group.GroupValue?.Utf8ToString()).ToArray());

            TopGroups<BytesRef> second = searcher.Search(query, new TopGroupsCollectorManager<BytesRef>(selector, first, byPrice, byPriceWithin ? byPrice : Sort.Relevance, 0, docCount, true));
            AssertEquals(matches.Length, second.TotalHitCount);
            AssertEquals(expected.Sum(group => group.Docs.Length), second.TotalGroupedHitCount);
            AssertEquals(expected.Length, second.Groups.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                AssertEquals(expected[i].Value, second.Groups[i].GroupValue?.Utf8ToString());
                AssertEquals(expected[i].Docs.Length, (int)second.Groups[i].TotalHits.Value);
                IEnumerable<int> docs = byPriceWithin ? expected[i].Docs : expected[i].Docs.Order();
                AssertArrayEquals(docs.Take(docCount).ToArray(), second.Groups[i].ScoreDocs.Select(hit => hit.Doc).ToArray());
            }
        }
    }

    /// <summary>
    /// A selector of a program: its groups have no numbers, because it might change the values.
    /// </summary>
    private sealed class ByValue(string field) : TermGroupSelector(field)
    {
    }
}
