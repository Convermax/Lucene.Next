using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestSortedSetSortField : LuceneTestCase
{
    public virtual void TestEmptyIndex()
    {
        IndexSearcher empty = NewSearcher(new MultiReader());
        Query query = new TermQuery(new Term("contents", "foo"));
        TopDocs td = empty.Search(query, 10, new Sort(new SortedSetSortField("sortedset", false)), true);
        AssertEquals(0, td.TotalHits.Value);
        // for an empty index, any selector should work
        foreach (SortedSetSelector.Type v in Enum.GetValues<SortedSetSelector.Type>())
        {
            td = empty.Search(query, 10, new Sort(new SortedSetSortField("sortedset", false, v)), true);
            AssertEquals(0, td.TotalHits.Value);
        }
    }

    public virtual void TestEquals()
    {
        SortField sf = new SortedSetSortField("a", false);
        AssertFalse(sf.Equals(null));
        AssertEquals(sf, sf);
        SortField sf2 = new SortedSetSortField("a", false);
        AssertEquals(sf, sf2);
        AssertEquals(sf.GetHashCode(), sf2.GetHashCode());
        AssertFalse(sf.Equals(new SortedSetSortField("a", true)));
        AssertFalse(sf.Equals(new SortedSetSortField("b", false)));
        AssertFalse(sf.Equals(new SortedSetSortField("a", false, SortedSetSelector.Type.Max)));
        AssertFalse(sf.Equals("foo"));
    }

    public virtual void TestForward()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new KeywordField("value", NewBytesRef("baz"), Field.Store.No));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new KeywordField("value", NewBytesRef("foo"), Field.Store.No));
        doc.Add(new KeywordField("value", NewBytesRef("bar"), Field.Store.No));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedSetSortField("value", false));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'bar' comes before 'baz'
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
        doc.Add(new KeywordField("value", NewBytesRef("foo"), Field.Store.No));
        doc.Add(new KeywordField("value", NewBytesRef("bar"), Field.Store.No));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new KeywordField("value", NewBytesRef("baz"), Field.Store.No));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedSetSortField("value", true));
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
        doc.Add(new KeywordField("value", NewBytesRef("baz"), Field.Store.No));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new KeywordField("value", NewBytesRef("foo"), Field.Store.No));
        doc.Add(new KeywordField("value", NewBytesRef("bar"), Field.Store.No));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "3", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.Min, SortField.StringFirst);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // 'bar' comes before 'baz'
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
        doc.Add(new KeywordField("value", NewBytesRef("baz"), Field.Store.No));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new KeywordField("value", NewBytesRef("foo"), Field.Store.No));
        doc.Add(new KeywordField("value", NewBytesRef("bar"), Field.Store.No));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "3", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.Min, SortField.StringLast);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // 'bar' comes before 'baz'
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
        doc.Add(new KeywordField("value", NewBytesRef("baz"), Field.Store.No));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new KeywordField("value", NewBytesRef("bar"), Field.Store.No));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedSetSortField("value", false));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }
}
