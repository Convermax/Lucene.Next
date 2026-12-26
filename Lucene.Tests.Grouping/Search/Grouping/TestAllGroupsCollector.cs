using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.ValueSources;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Grouping;

public class TestAllGroupsCollector : LuceneTestCase
{
    public virtual void TestTotalGroupCount()
    {
        string groupField = "author";
        FieldType customType = new FieldType();
        customType.IsStored = true;

        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        config.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, config);

        // 0
        Document doc = new Document();
        AddGroupField(doc, groupField, "author1");
        doc.Add(new TextField("content", "random text", Field.Store.Yes));
        doc.Add(new Field("id", "1", customType));
        w.AddDocument(doc);

        // 1
        doc = new Document();
        AddGroupField(doc, groupField, "author1");
        doc.Add(new TextField("content", "some more random text blob", Field.Store.Yes));
        doc.Add(new Field("id", "2", customType));
        w.AddDocument(doc);

        // 2
        doc = new Document();
        AddGroupField(doc, groupField, "author1");
        doc.Add(new TextField("content", "some more random textual data", Field.Store.Yes));
        doc.Add(new Field("id", "3", customType));
        w.AddDocument(doc);
        w.Commit(); // To ensure a second segment

        // 3
        doc = new Document();
        AddGroupField(doc, groupField, "author2");
        doc.Add(new TextField("content", "some random text", Field.Store.Yes));
        doc.Add(new Field("id", "4", customType));
        w.AddDocument(doc);

        // 4
        doc = new Document();
        AddGroupField(doc, groupField, "author3");
        doc.Add(new TextField("content", "some more random text", Field.Store.Yes));
        doc.Add(new Field("id", "5", customType));
        w.AddDocument(doc);

        // 5
        doc = new Document();
        AddGroupField(doc, groupField, "author3");
        doc.Add(new TextField("content", "random blob", Field.Store.Yes));
        doc.Add(new Field("id", "6", customType));
        w.AddDocument(doc);

        // 6 -- no author field
        doc = new Document();
        doc.Add(new TextField("content", "random word stuck in alot of other text", Field.Store.Yes));
        doc.Add(new Field("id", "6", customType));
        w.AddDocument(doc);

        IndexSearcher indexSearcher = NewSearcher(w.GetReader());
        w.Dispose();

        AssertEquals(4, CountRandomGroups(indexSearcher, groupField, "random"));
        AssertEquals(3, CountRandomGroups(indexSearcher, groupField, "some"));
        AssertEquals(2, CountRandomGroups(indexSearcher, groupField, "blob"));

        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    private void AddGroupField(Document doc, string groupField, string value)
    {
        doc.Add(new TextField(groupField, value, Field.Store.Yes));
        doc.Add(new SortedDocValuesField(groupField, new BytesRef(value)));
    }

    private int CountRandomGroups(IndexSearcher indexSearcher, string groupField, string term)
    {
        if (Random().NextBoolean())
        {
            return indexSearcher.Search(new TermQuery(new Term("content", term)), new AllGroupsCollectorManager<BytesRef>(() => new TermGroupSelector(groupField))).Count;
        }
        else
        {
            ValueSource vs = new BytesRefFieldSource(groupField);
            return indexSearcher.Search(new TermQuery(new Term("content", term)), new AllGroupsCollectorManager<Lucene.Util.Mutable.MutableValue>(() => new ValueSourceGroupSelector(vs, new Dictionary<object, object>()))).Count;
        }
    }
}
