using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Function.ValueSources;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Util;
using Lucene.Util.Mutable;

namespace Lucene.Search.Grouping;

public class TestGroupingSearch : AbstractGroupingTestCase
{
    // Tests some very basic usages...
    public virtual void TestBasic()
    {
        string groupField = "author";

        FieldType customType = new FieldType();
        customType.IsStored = true;

        Shard shard = new Shard();
        RandomIndexWriter w = shard.writer;

        bool canUseIDV = true;
        IList<Document> documents = new List<Document>();
        // 0
        Document doc = new Document();
        AddGroupField(doc, groupField, "author1", canUseIDV);
        doc.Add(new TextField("content", "random text", Field.Store.Yes));
        doc.Add(new Field("id", "1", customType));
        documents.Add(doc);

        // 1
        doc = new Document();
        AddGroupField(doc, groupField, "author1", canUseIDV);
        doc.Add(new TextField("content", "some more random text", Field.Store.Yes));
        doc.Add(new Field("id", "2", customType));
        documents.Add(doc);

        // 2
        doc = new Document();
        AddGroupField(doc, groupField, "author1", canUseIDV);
        doc.Add(new TextField("content", "some more random textual data", Field.Store.Yes));
        doc.Add(new Field("id", "3", customType));
        doc.Add(new StringField("groupend", "x", Field.Store.No));
        documents.Add(doc);
        w.AddDocuments(documents);
        documents.Clear();

        // 3
        doc = new Document();
        AddGroupField(doc, groupField, "author2", canUseIDV);
        doc.Add(new TextField("content", "some random text", Field.Store.Yes));
        doc.Add(new Field("id", "4", customType));
        doc.Add(new StringField("groupend", "x", Field.Store.No));
        w.AddDocument(doc);

        // 4
        doc = new Document();
        AddGroupField(doc, groupField, "author3", canUseIDV);
        doc.Add(new TextField("content", "some more random text", Field.Store.Yes));
        doc.Add(new Field("id", "5", customType));
        documents.Add(doc);

        // 5
        doc = new Document();
        AddGroupField(doc, groupField, "author3", canUseIDV);
        doc.Add(new TextField("content", "random", Field.Store.Yes));
        doc.Add(new Field("id", "6", customType));
        doc.Add(new StringField("groupend", "x", Field.Store.No));
        documents.Add(doc);
        w.AddDocuments(documents);
        documents.Clear();

        // 6 -- no author field
        doc = new Document();
        doc.Add(new TextField("content", "random word stuck in alot of other text", Field.Store.Yes));
        doc.Add(new Field("id", "6", customType));
        doc.Add(new StringField("groupend", "x", Field.Store.No));

        w.AddDocument(doc);

        IndexSearcher indexSearcher = shard.IndexSearcher;
        indexSearcher.Similarity = new BM25Similarity();
        w.Dispose();

        Sort groupSort = Sort.Relevance;
        if (Random().NextBoolean())
        {
            RunBasic<MutableValue>(indexSearcher, groupField, groupSort, 5, () => new GroupingSearch(new BytesRefFieldSource(groupField), new Dictionary<object, object>()));
        }
        else
        {
            RunBasic<BytesRef>(indexSearcher, groupField, groupSort, 5, () => new GroupingSearch(groupField));
        }

        Query lastDocInBlock = new TermQuery(new Term("groupend", "x"));
        GroupingSearch blockGroupingSearch = new GroupingSearch(lastDocInBlock);
        TopGroups<object> blockGroups = blockGroupingSearch.Search<object>(indexSearcher, new TermQuery(new Term("content", "random")), 0, 10);

        AssertEquals(7, blockGroups.TotalHitCount);
        AssertEquals(7, blockGroups.TotalGroupedHitCount);
        AssertEquals(4, blockGroups.TotalGroupCount.Value);
        AssertEquals(4, blockGroups.Groups.Length);

        shard.Dispose();
    }

    private void RunBasic<T>(IndexSearcher indexSearcher, string groupField, Sort groupSort, int docsInGroup, Func<GroupingSearch> factory)
    {
        GroupingSearch groupingSearch = factory();
        groupingSearch.SetGroupSort(groupSort);
        groupingSearch.SetGroupDocsLimit(docsInGroup);
        if (Random().NextBoolean())
        {
            groupingSearch.SetCachingInMB(4.0, true);
        }

        TopGroups<T> groups = groupingSearch.Search<T>(indexSearcher, new TermQuery(new Term("content", "random")), 0, 10);

        AssertEquals(7, groups.TotalHitCount);
        AssertEquals(7, groups.TotalGroupedHitCount);
        AssertEquals(4, groups.Groups.Length);

        // relevance order: 5, 0, 3, 4, 1, 2, 6

        // the later a document is added the higher this docId
        // value
        GroupDocs<T> group = groups.Groups[0];
        CompareGroupValue("author3", group.GroupValue);
        AssertEquals(2, group.ScoreDocs.Length);
        AssertEquals(5, group.ScoreDocs[0].Doc);
        AssertEquals(4, group.ScoreDocs[1].Doc);
        AssertTrue(group.ScoreDocs[0].Score >= group.ScoreDocs[1].Score);

        group = groups.Groups[1];
        CompareGroupValue("author1", group.GroupValue);
        AssertEquals(3, group.ScoreDocs.Length);
        AssertEquals(0, group.ScoreDocs[0].Doc);
        AssertEquals(1, group.ScoreDocs[1].Doc);
        AssertEquals(2, group.ScoreDocs[2].Doc);
        AssertTrue(group.ScoreDocs[0].Score >= group.ScoreDocs[1].Score);
        AssertTrue(group.ScoreDocs[1].Score >= group.ScoreDocs[2].Score);

        group = groups.Groups[2];
        CompareGroupValue("author2", group.GroupValue);
        AssertEquals(1, group.ScoreDocs.Length);
        AssertEquals(3, group.ScoreDocs[0].Doc);

        group = groups.Groups[3];
        CompareGroupValue(null, group.GroupValue);
        AssertEquals(1, group.ScoreDocs.Length);
        AssertEquals(6, group.ScoreDocs[0].Doc);
    }

    private void AddGroupField(Document doc, string groupField, string value, bool canUseIDV)
    {
        doc.Add(new TextField(groupField, value, Field.Store.Yes));
        if (canUseIDV)
        {
            doc.Add(new SortedDocValuesField(groupField, new BytesRef(value)));
        }
    }

    private void CompareGroupValue(string expected, object groupValue)
    {
        if (expected == null)
        {
            if (groupValue == null)
            {
                return;
            }
            else if (groupValue.GetType().IsAssignableFrom(typeof(MutableValueStr)))
            {
                return;
            }
            else if (((BytesRef)groupValue).Length == 0)
            {
                return;
            }

            Fail();
        }

        if (groupValue.GetType().IsAssignableFrom(typeof(BytesRef)))
        {
            AssertEquals(new BytesRef(expected), groupValue);
        }
        else if (groupValue.GetType().IsAssignableFrom(typeof(MutableValueStr)))
        {
            MutableValueStr v = new MutableValueStr();
            v.Value.CopyChars(expected);
            AssertEquals(v, groupValue);
        }
        else
        {
            Fail();
        }
    }

    public virtual void TestEmptyTopSearchGroups()
    {
        string groupField = "author";

        Shard shard = new Shard();
        RandomIndexWriter w = shard.writer;

        Document doc = new Document();
        doc.Add(new TextField(groupField, "author1", Field.Store.Yes));
        doc.Add(new SortedDocValuesField(groupField, new BytesRef("author1")));
        doc.Add(new TextField("content", "hello world", Field.Store.Yes));
        w.AddDocument(doc);

        IndexSearcher indexSearcher = shard.IndexSearcher;
        w.Dispose();

        GroupingSearch gs = new GroupingSearch(groupField);
        gs.SetGroupDocsLimit(5);
        gs.SetAllGroups(true);
        gs.SetAllGroupHeads(true);
        TopGroups<BytesRef> groups = gs.Search<BytesRef>(indexSearcher, new TermQuery(new Term("content", "hello")), 10, 10);

        AssertNotNull(groups);
        AssertEquals(0, groups.TotalHitCount);
        AssertEquals(0, groups.Groups.Length);

        AssertNotNull("getAllMatchingGroups() should not be null when no groups are found", gs.GetAllMatchingGroups<BytesRef>());
        AssertEquals(1, gs.GetAllMatchingGroups<BytesRef>().Count);

        AssertNotNull("getAllGroupHeads() should not be null when no groups are found", gs.AllGroupHeads);
        int count = 0;
        IBits bits = gs.AllGroupHeads;
        for (int i = 0; i < bits.Length; i++)
        {
            if (bits.Get(i))
                count++;
        }

        AssertEquals(1, count);
        shard.Dispose();
    }

    public virtual void TestSetAllGroups()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        config.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, config);
        Document doc = new Document();
        doc.Add(NewField("group", "foo", StringField.TypeNotStored));
        doc.Add(new SortedDocValuesField("group", new BytesRef("foo")));
        w.AddDocument(doc);

        IndexSearcher indexSearcher = NewSearcher(w.GetReader());
        w.Dispose();

        GroupingSearch gs = new GroupingSearch("group");
        gs.SetAllGroups(true);
        TopGroups<BytesRef> groups = gs.Search<BytesRef>(indexSearcher, new TermQuery(new Term("group", "foo")), 0, 10);
        AssertEquals(1, groups.TotalHitCount);
        // assertEquals(1, groups.totalGroupCount.intValue());
        AssertEquals(1, groups.TotalGroupedHitCount);
        AssertEquals(1, gs.GetAllMatchingGroups<BytesRef>().Count);
        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }
}
