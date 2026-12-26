using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

[SuppressCodecs("SimpleText")]
public class TestSortedSetSelector : LuceneTestCase
{
    public virtual void TestMax()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.Max));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'baz' comes before 'foo'
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxReverse()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", true, SortedSetSelector.Type.Max));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'baz' comes before 'foo'
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxMissingFirst()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "3", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.Max, SortField.StringFirst);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null comes first
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        // 'baz' comes before 'foo'
        AssertEquals("3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxMissingLast()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "3", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.Max, SortField.StringLast);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // 'baz' comes before 'foo'
        AssertEquals("3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        // null comes last
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxSingleton()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.Max));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMin()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MiddleMin));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'b' comes before 'c'
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMinReverse()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", true, SortedSetSelector.Type.MiddleMin));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'b' comes before 'c'
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMinMissingFirst()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(NewStringField("id", "3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MiddleMin, SortField.StringFirst);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null comes first
        AssertEquals("3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        // 'b' comes before 'c'
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMinMissingLast()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(NewStringField("id", "3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MiddleMin, SortField.StringLast);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // 'b' comes before 'c'
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        // null comes last
        AssertEquals("3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMinSingleton()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MiddleMin));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMax()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MiddleMax));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'b' comes before 'c'
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMaxReverse()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", true, SortedSetSelector.Type.MiddleMax));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'b' comes before 'c'
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMaxMissingFirst()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(NewStringField("id", "3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MiddleMax, SortField.StringFirst);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null comes first
        AssertEquals("3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        // 'b' comes before 'c'
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMaxMissingLast()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(NewStringField("id", "3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MiddleMax, SortField.StringLast);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // 'b' comes before 'c'
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        // null comes last
        AssertEquals("3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMaxSingleton()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MiddleMax));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["id"]);
        AssertEquals("2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMinIntoBitSetAtOrPastUpTo()
    {
        DoTestIntoBitSetAtOrPastUpTo(SortedSetSelector.Type.Min, "a", "e");
    }

    public virtual void TestMaxIntoBitSetAtOrPastUpTo()
    {
        DoTestIntoBitSetAtOrPastUpTo(SortedSetSelector.Type.Max, "d", "f");
    }

    public virtual void TestMiddleMinIntoBitSetAtOrPastUpTo()
    {
        DoTestIntoBitSetAtOrPastUpTo(SortedSetSelector.Type.MiddleMin, "b", "e");
    }

    public virtual void TestMiddleMaxIntoBitSetAtOrPastUpTo()
    {
        DoTestIntoBitSetAtOrPastUpTo(SortedSetSelector.Type.MiddleMax, "c", "f");
    }

    private void DoTestIntoBitSetAtOrPastUpTo(SortedSetSelector.Type type, string expected0, string expected1)
    {
        Directory dir = NewDirectory();
        // The assertions below rely on doc IDs matching the insertion order, so use a merge policy
        // that never reorders documents (MockRandomMergePolicy may reverse them).
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        foreach (string value in new string[] { "a", "b", "c", "d" })
        {
            doc.Add(new SortedSetDocValuesField("value", NewBytesRef(value)));
        }

        writer.AddDocument(doc);
        doc = new Document();
        foreach (string value in new string[] { "e", "f" })
        {
            doc.Add(new SortedSetDocValuesField("value", NewBytesRef(value)));
        }

        writer.AddDocument(doc);
        writer.ForceMerge(1);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        LeafReader leaf = GetOnlyLeafReader(ir);

        SortedDocValues values = SortedSetSelector.Wrap(DocValues.GetSortedSet(leaf, "value"), type);
        AssertEquals(0, values.NextDoc());
        AssertEquals(NewBytesRef(expected0), values.LookupOrd(values.OrdValue));

        // Already at upTo: this must be a no-op and keep the current value
        FixedBitSet bitSet = new FixedBitSet(leaf.MaxDoc);
        values.IntoBitSet(0, bitSet, 0);
        AssertEquals(0, values.DocID);
        AssertEquals(0, bitSet.Cardinality());
        AssertEquals(NewBytesRef(expected0), values.LookupOrd(values.OrdValue));

        values.IntoBitSet(1, bitSet, 0);
        AssertEquals(1, values.DocID);
        AssertTrue(bitSet.Get(0));
        AssertEquals(NewBytesRef(expected1), values.LookupOrd(values.OrdValue));

        ir.Dispose();
        dir.Dispose();
    }
}
