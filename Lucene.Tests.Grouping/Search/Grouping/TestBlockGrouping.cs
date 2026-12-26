using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Util;

namespace Lucene.Search.Grouping;

public class TestBlockGrouping : AbstractGroupingTestCase
{
    public virtual void TestSimple()
    {
        Shard shard = new Shard();
        IndexRandomDocs(shard.writer);
        IndexSearcher searcher = shard.IndexSearcher;

        Query blockEndQuery = new TermQuery(new Term("blockEnd", "true"));
        GroupingSearch grouper = new GroupingSearch(blockEndQuery);
        grouper.SetGroupDocsLimit(10);

        Query topLevel = new TermQuery(new Term("text", "grandmother"));
        TopGroups<object> tg = grouper.Search<object>(searcher, topLevel, 0, 5);

        // We're sorting by score, so the score of the top group should be the same as the
        // score of the top document from the same query with no grouping
        TopDocs topDoc = searcher.Search(topLevel, 1);
        AssertEquals(topDoc.ScoreDocs[0].Score, tg.Groups[0].ScoreDocs[0].Score, 0);

        for (int i = 0; i < tg.Groups.Length; i++)
        {
            string bookName = searcher.GetStoredFields().GetDocument(tg.Groups[i].ScoreDocs[0].Doc).Get("book");
            // The contents of each group should be equal to the results of a search for
            // that group alone
            Query filtered = new BooleanQuery.Builder().Add(topLevel, Occur.Must).Add(new TermQuery(new Term("book", bookName)), Occur.Filter).Build();
            TopDocs td = searcher.Search(filtered, 10);
            AssertScoreDocsEquals(td.ScoreDocs, tg.Groups[i].ScoreDocs);
        }

        shard.Dispose();
    }

    public virtual void TestGroupOffset()
    {
        Shard shard = new Shard();
        IndexRandomDocs(shard.writer);
        IndexSearcher searcher = shard.IndexSearcher;

        Query blockEndQuery = new TermQuery(new Term("blockEnd", "true"));
        GroupingSearch grouper = new GroupingSearch(blockEndQuery);
        grouper.SetGroupDocsLimit(10);

        Query topLevel = new TermQuery(new Term("text", "grandmother"));

        int topN = 10;
        int offset = Random().NextInt(1, topN);
        TopGroups<object> all = grouper.Search<object>(searcher, topLevel, 0, topN);
        TopGroups<object> offsetGroups = grouper.Search<object>(searcher, topLevel, offset, topN - offset);

        AssertNotNull(offsetGroups);
        AssertEquals(all.Groups.Length - offset, offsetGroups.Groups.Length);

        for (int i = 0; i < offsetGroups.Groups.Length; i++)
        {
            AssertScoreDocsEquals(all.Groups[i + offset].ScoreDocs, offsetGroups.Groups[i].ScoreDocs);
        }

        shard.Dispose();
    }

    public virtual void TestTopLevelSort()
    {
        Shard shard = new Shard();
        IndexRandomDocs(shard.writer);
        IndexSearcher searcher = shard.IndexSearcher;

        Sort sort = new Sort(new SortField("length", SortFieldType.Long));

        Query blockEndQuery = new TermQuery(new Term("blockEnd", "true"));
        GroupingSearch grouper = new GroupingSearch(blockEndQuery);
        grouper.SetGroupDocsLimit(10);
        // groups returned sorted by length, chapters within group sorted by relevancy
        grouper.SetGroupSort(sort);

        Query topLevel = new TermQuery(new Term("text", "grandmother"));
        TopGroups<object> tg = grouper.Search<object>(searcher, topLevel, 0, 5);

        // The sort value of the top doc in the top group should be the same as the sort value
        // of the top result from the same search done with no grouping
        TopDocs topDoc = searcher.Search(topLevel, 1, sort);
        AssertEquals(((FieldDoc)topDoc.ScoreDocs[0]).Fields.GetValue(0), tg.Groups[0].GroupSortValues[0]);

        for (int i = 0; i < tg.Groups.Length; i++)
        {
            string bookName = searcher.GetStoredFields().GetDocument(tg.Groups[i].ScoreDocs[0].Doc).Get("book");
            // The contents of each group should be equal to the results of a search for
            // that group alone, sorted by score
            Query filtered = new BooleanQuery.Builder().Add(topLevel, Occur.Must).Add(new TermQuery(new Term("book", bookName)), Occur.Filter).Build();
            TopDocs td = searcher.Search(filtered, 10);
            AssertScoreDocsEquals(td.ScoreDocs, tg.Groups[i].ScoreDocs);
            if (i > 1)
            {
                AssertSortsBefore(tg.Groups[i - 1], tg.Groups[i]);
            }
        }

        shard.Dispose();
    }

    public virtual void TestWithinGroupSort()
    {
        Shard shard = new Shard();
        IndexRandomDocs(shard.writer);
        IndexSearcher searcher = shard.IndexSearcher;

        Sort sort = new Sort(new SortField("length", SortFieldType.Long));

        Query blockEndQuery = new TermQuery(new Term("blockEnd", "true"));
        GroupingSearch grouper = new GroupingSearch(blockEndQuery);
        grouper.SetGroupDocsLimit(10);
        // groups returned sorted by relevancy, chapters within group sorted by length
        grouper.SetSortWithinGroup(sort);

        Query topLevel = new TermQuery(new Term("text", "grandmother"));
        TopGroups<object> tg = grouper.Search<object>(searcher, topLevel, 0, 5);

        // We're sorting by score, so the score of the top group should be the same as the
        // score of the top document from the same query with no grouping
        TopDocs topDoc = searcher.Search(topLevel, 1);
        AssertEquals(topDoc.ScoreDocs[0].Score, (float)tg.Groups[0].GroupSortValues[0], 0);

        for (int i = 0; i < tg.Groups.Length; i++)
        {
            string bookName = searcher.GetStoredFields().GetDocument(tg.Groups[i].ScoreDocs[0].Doc).Get("book");
            // The contents of each group should be equal to the results of a search for
            // that group alone, sorted by length
            Query filtered = new BooleanQuery.Builder().Add(topLevel, Occur.Must).Add(new TermQuery(new Term("book", bookName)), Occur.Filter).Build();
            TopDocs td = searcher.Search(filtered, 10, sort);
            AssertFieldDocsEquals(td.ScoreDocs, tg.Groups[i].ScoreDocs);
            // We're sorting by score, so the group sort value for each group should be a float,
            // and the value for the previous group should be higher or equal to the value for this one
            if (i > 0)
            {
                float prevScore = (float)tg.Groups[i - 1].GroupSortValues[0];
                float thisScore = (float)tg.Groups[i].GroupSortValues[0];
                AssertTrue(prevScore >= thisScore);
            }
        }

        shard.Dispose();
    }

    public virtual void TestMergeBlockGroupsWithEmptyGroups()
    {
        SortField[] groupSort = Sort.Relevance.GetSort();
        SortField[] withinGroupSort = Sort.Relevance.GetSort();

        GroupDocs<BytesRef> group = new GroupDocs<BytesRef>(1.0F, 1.0F, new TotalHits(1, TotalHitsRelation.EqualTo), new ScoreDoc[] { new ScoreDoc(0, 1.0F) }, new BytesRef("group1"), new object[] { 1.0F });
        TopGroups<BytesRef> shardWithGroups = new TopGroups<BytesRef>(new TopGroups<BytesRef>(groupSort, withinGroupSort, 1, 1, new GroupDocs<BytesRef>[] { group }, 1.0F), 1);

        TopGroups<BytesRef> shardWithNoGroups = new TopGroups<BytesRef>(new TopGroups<BytesRef>(groupSort, withinGroupSort, 0, 0, new GroupDocs<BytesRef>[0], float.NaN), 0);

        TopGroups<BytesRef> merged = TopGroups<BytesRef>.MergeBlockGroups(ListUtils.Of(shardWithGroups, shardWithNoGroups), Sort.Relevance, 0, 5, Sort.Relevance);

        AssertNotNull(merged);
        AssertEquals(1, merged.TotalHitCount);
        AssertEquals(1, merged.Groups.Length);
        AssertEquals(new BytesRef("group1"), merged.Groups[0].GroupValue);
    }

    private static void IndexRandomDocs(RandomIndexWriter writer)
    {
        int bookCount = AtLeast(20);
        for (int i = 0; i < bookCount; i++)
        {
            writer.AddDocuments(CreateRandomBlock(i));
        }
    }

    private static IList<Document> CreateRandomBlock(int book)
    {
        IList<Document> block = new List<Document>();
        string bookName = "book" + book;
        int chapterCount = AtLeast(10);
        for (int j = 0; j < chapterCount; j++)
        {
            Document doc = new Document();
            string chapterName = "chapter" + j;
            string chapterText = RandomText();
            doc.Add(new TextField("book", bookName, Field.Store.Yes));
            doc.Add(new TextField("chapter", chapterName, Field.Store.Yes));
            doc.Add(new TextField("text", chapterText, Field.Store.No));
            doc.Add(new NumericDocValuesField("length", chapterText.Length));
            doc.Add(new SortedDocValuesField("book", new BytesRef(bookName)));
            if (j == chapterCount - 1)
            {
                doc.Add(new TextField("blockEnd", "true", Field.Store.No));
            }

            block.Add(doc);
        }

        return block;
    }

    private static readonly string[] text = new string[] { "It was the day my grandmother exploded", "It was the best of times, it was the worst of times", "It was a bright cold morning in April", "It is a truth universally acknowledged", "I have just returned from a visit to my landlord", "I've been here and I've been there" };

    private static string RandomText()
    {
        StringBuilder sb = new StringBuilder(text[Random().NextInt(text.Length)]);
        int sentences = Random().NextInt(20);
        for (int i = 0; i < sentences; i++)
        {
            sb.Append(" ").Append(text[Random().NextInt(text.Length)]);
        }

        return sb.ToString();
    }

    private void AssertSortsBefore(GroupDocs<object> first, GroupDocs<object> second)
    {
        object[] groupSortValues = second.GroupSortValues;
        object[] prevSortValues = first.GroupSortValues;
        AssertTrue(((long)prevSortValues[0]).CompareTo((long)groupSortValues[0]) <= 0);
    }

    protected static void AssertFieldDocsEquals(ScoreDoc[] expected, ScoreDoc[] actual)
    {
        AssertEquals(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            AssertEquals(expected[i].Doc, actual[i].Doc);
            FieldDoc e = (FieldDoc)expected[i];
            FieldDoc a = (FieldDoc)actual[i];
            AssertArrayEquals(e.Fields, a.Fields);
        }
    }
}
