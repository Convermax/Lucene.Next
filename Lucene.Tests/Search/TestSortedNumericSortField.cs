using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestSortedNumericSortField : LuceneTestCase
{
    public virtual void TestEmptyIndex()
    {
        IndexSearcher empty = NewSearcher(new MultiReader());
        Query query = new TermQuery(new Term("contents", "foo"));
        TopDocs td = empty.Search(query, 10, new Sort(new SortedNumericSortField("sortednumeric", SortFieldType.Long)), true);
        AssertEquals(0, td.TotalHits.Value);
        // for an empty index, any selector should work
        foreach (SortedNumericSelector.Type v in Enum.GetValues<SortedNumericSelector.Type>())
        {
            td = empty.Search(query, 10, new Sort(new SortedNumericSortField("sortednumeric", SortFieldType.Long, false, v)), true);
            AssertEquals(0, td.TotalHits.Value);
        }
    }

    public virtual void TestEquals()
    {
        SortField sf = new SortedNumericSortField("a", SortFieldType.Long);
        AssertFalse(sf.Equals(null));
        AssertEquals(sf, sf);
        SortField sf2 = new SortedNumericSortField("a", SortFieldType.Long);
        AssertEquals(sf, sf2);
        AssertEquals(sf.GetHashCode(), sf2.GetHashCode());
        AssertFalse(sf.Equals(new SortedNumericSortField("a", SortFieldType.Long, true)));
        AssertFalse(sf.Equals(new SortedNumericSortField("a", SortFieldType.Float)));
        AssertFalse(sf.Equals(new SortedNumericSortField("b", SortFieldType.Long)));
        AssertFalse(sf.Equals(new SortedNumericSortField("a", SortFieldType.Long, false, SortedNumericSelector.Type.Max)));
        AssertFalse(sf.Equals("foo"));
    }

    public virtual void TestForward()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new IntField("value", 5, Field.Store.No));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new IntField("value", 3, Field.Store.No));
        doc.Add(new IntField("value", 7, Field.Store.No));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedNumericSortField("value", SortFieldType.Int));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 3 comes before 5
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestReverse()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new IntField("value", 3, Field.Store.No));
        doc.Add(new IntField("value", 7, Field.Store.No));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new IntField("value", 5, Field.Store.No));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedNumericSortField("value", SortFieldType.Int, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'bar' comes before 'baz'
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingFirst()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new IntField("value", 5, Field.Store.No));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new IntField("value", 3, Field.Store.No));
        doc.Add(new IntField("value", 7, Field.Store.No));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "3", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortedNumericSortField("value", SortFieldType.Int, false, SortedNumericSelector.Type.Min, int.MinValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // 3 comes before 5
        // null comes first
        AssertEquals("3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingLast()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new IntField("value", 5, Field.Store.No));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new IntField("value", 3, Field.Store.No));
        doc.Add(new IntField("value", 7, Field.Store.No));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "3", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortedNumericSortField("value", SortFieldType.Int, false, SortedNumericSelector.Type.Min, int.MaxValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // 3 comes before 5
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        // null comes last
        AssertEquals("3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestSingleton()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new IntField("value", 5, Field.Store.No));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new IntField("value", 3, Field.Store.No));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedNumericSortField("value", SortFieldType.Int));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 3 comes before 5
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFloat()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new FloatField("value", -3F, Field.Store.No));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FloatField("value", -5F, Field.Store.No));
        doc.Add(new FloatField("value", 7F, Field.Store.No));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedNumericSortField("value", SortFieldType.Float));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // -5 comes before -3
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestDouble()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new DoubleField("value", -3D, Field.Store.Yes));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleField("value", -5D, Field.Store.Yes));
        doc.Add(new DoubleField("value", 7D, Field.Store.Yes));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedNumericSortField("value", SortFieldType.Double));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // -5 comes before -3
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }
}
