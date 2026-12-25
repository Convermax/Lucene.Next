using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Search;

public class TestSort : LuceneTestCase
{
    private void AssertEquals(Sort a, Sort b)
    {
        LuceneTestCase.AssertEquals(a, b);
        LuceneTestCase.AssertEquals(b, a);
        LuceneTestCase.AssertEquals(a.GetHashCode(), b.GetHashCode());
    }

    private void AssertDifferent(Sort a, Sort b)
    {
        AssertNotEquals(a, b);
        AssertNotEquals(b, a);
        AssertNotEquals(a.GetHashCode(), b.GetHashCode());
    }

    public virtual void TestEquals()
    {
        SortField sortField1 = new SortField("foo", SortFieldType.String);
        SortField sortField2 = new SortField("foo", SortFieldType.String);
        AssertEquals(new Sort(sortField1), new Sort(sortField2));
        sortField2 = new SortField("bar", SortFieldType.String);
        AssertDifferent(new Sort(sortField1), new Sort(sortField2));
        sortField2 = new SortField("foo", SortFieldType.Long);
        AssertDifferent(new Sort(sortField1), new Sort(sortField2));
        sortField2 = new SortField("foo", SortFieldType.String, false, SortField.StringFirst);
        AssertDifferent(new Sort(sortField1), new Sort(sortField2));
        sortField2 = new SortField("foo", SortFieldType.String, false);
        AssertEquals(new Sort(sortField1), new Sort(sortField2));
        sortField2 = new SortField("foo", SortFieldType.String, true);
        AssertDifferent(new Sort(sortField1), new Sort(sortField2));
    }

    public virtual void TestStringMissingValues()
    {
        Exception e = ExpectThrows(typeof(ArgumentException), () =>
        {
            new Sort(new SortField("foo", SortFieldType.String, false, "invalid value"));
        });
        AssertThat(e.GetMessage(), EqualTo("For Type.STRING, missing value must be either STRING_FIRST or STRING_LAST"));
    }

    /// <summary>
    /// Tests sorting on type string
    /// </summary>
    public virtual void TestString()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedDocValuesField("value", NewBytesRef("foo")));
        doc.Add(NewStringField("value", "foo", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("value", "bar", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.String));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'bar' comes before 'foo'
        AssertEquals("bar", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("foo", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests reverse sorting on type string
    /// </summary>
    public virtual void TestStringReverse()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("value", "bar", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedDocValuesField("value", NewBytesRef("foo")));
        doc.Add(NewStringField("value", "foo", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.String, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'foo' comes after 'bar' in reverse order
        AssertEquals("foo", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("bar", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type string_val
    /// </summary>
    public virtual void TestStringVal()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new BinaryDocValuesField("value", NewBytesRef("foo")));
        doc.Add(NewStringField("value", "foo", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new BinaryDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("value", "bar", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.StringVal));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'bar' comes before 'foo'
        AssertEquals("bar", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("foo", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests reverse sorting on type string_val
    /// </summary>
    public virtual void TestStringValReverse()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new BinaryDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("value", "bar", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new BinaryDocValuesField("value", NewBytesRef("foo")));
        doc.Add(NewStringField("value", "foo", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.StringVal, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // 'foo' comes after 'bar' in reverse order
        AssertEquals("foo", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("bar", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type int
    /// </summary>
    public virtual void TestInt()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("value", 300000));
        doc.Add(NewStringField("value", "300000", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Int));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // numeric order
        AssertEquals("-1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("300000", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type int in reverse
    /// </summary>
    public virtual void TestIntReverse()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("value", 300000));
        doc.Add(NewStringField("value", "300000", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Int, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // reverse numeric order
        AssertEquals("300000", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("-1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type int with a missing value
    /// </summary>
    public virtual void TestIntMissing()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Int));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null is treated as a 0
        AssertEquals("-1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertNull(searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("4", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type int, specifying the missing value should be treated as int.MaxValue
    /// </summary>
    public virtual void TestIntMissingLast()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortField("value", SortFieldType.Int, false, int.MaxValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null is treated as a int.MaxValue
        AssertEquals("-1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertNull(searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type long
    /// </summary>
    public virtual void TestLong()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("value", 3000000000L));
        doc.Add(NewStringField("value", "3000000000", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Long));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // numeric order
        AssertEquals("-1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("3000000000", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type long in reverse
    /// </summary>
    public virtual void TestLongReverse()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("value", 3000000000L));
        doc.Add(NewStringField("value", "3000000000", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Long, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // reverse numeric order
        AssertEquals("3000000000", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("-1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type long with a missing value
    /// </summary>
    public virtual void TestLongMissing()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Long));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null is treated as 0
        AssertEquals("-1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertNull(searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("4", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type long, specifying the missing value should be treated as long.MaxValue
    /// </summary>
    public virtual void TestLongMissingLast()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortField("value", SortFieldType.Long, false, long.MaxValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null is treated as long.MaxValue
        AssertEquals("-1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertNull(searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type float
    /// </summary>
    public virtual void TestFloat()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new FloatDocValuesField("value", 30.1F));
        doc.Add(NewStringField("value", "30.1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FloatDocValuesField("value", -1.3F));
        doc.Add(NewStringField("value", "-1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FloatDocValuesField("value", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Float));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // numeric order
        AssertEquals("-1.3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4.2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("30.1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type float in reverse
    /// </summary>
    public virtual void TestFloatReverse()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new FloatDocValuesField("value", 30.1F));
        doc.Add(NewStringField("value", "30.1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FloatDocValuesField("value", -1.3F));
        doc.Add(NewStringField("value", "-1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FloatDocValuesField("value", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Float, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // reverse numeric order
        AssertEquals("30.1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4.2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("-1.3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type float with a missing value
    /// </summary>
    public virtual void TestFloatMissing()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FloatDocValuesField("value", -1.3F));
        doc.Add(NewStringField("value", "-1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FloatDocValuesField("value", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Float));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null is treated as 0
        AssertEquals("-1.3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertNull(searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("4.2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type float, specifying the missing value should be treated as float.MaxValue
    /// </summary>
    public virtual void TestFloatMissingLast()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FloatDocValuesField("value", -1.3F));
        doc.Add(NewStringField("value", "-1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FloatDocValuesField("value", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortField("value", SortFieldType.Float, false, float.MaxValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null is treated as float.MaxValue
        AssertEquals("-1.3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4.2", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertNull(searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type double
    /// </summary>
    public virtual void TestDouble()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new DoubleDocValuesField("value", 30.1));
        doc.Add(NewStringField("value", "30.1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", -1.3));
        doc.Add(NewStringField("value", "-1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333333));
        doc.Add(NewStringField("value", "4.2333333333333", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333332));
        doc.Add(NewStringField("value", "4.2333333333332", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Double));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(4, td.TotalHits.Value);
        // numeric order
        AssertEquals("-1.3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4.2333333333332", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("4.2333333333333", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        AssertEquals("30.1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[3].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type double with +/- zero
    /// </summary>
    public virtual void TestDoubleSignedZero()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new DoubleDocValuesField("value", +0D));
        doc.Add(NewStringField("value", "+0", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", -0D));
        doc.Add(NewStringField("value", "-0", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Double));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        // numeric order
        AssertEquals("-0", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("+0", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type double in reverse
    /// </summary>
    public virtual void TestDoubleReverse()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new DoubleDocValuesField("value", 30.1));
        doc.Add(NewStringField("value", "30.1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", -1.3));
        doc.Add(NewStringField("value", "-1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333333));
        doc.Add(NewStringField("value", "4.2333333333333", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333332));
        doc.Add(NewStringField("value", "4.2333333333332", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Double, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(4, td.TotalHits.Value);
        // numeric order
        AssertEquals("30.1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4.2333333333333", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("4.2333333333332", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        AssertEquals("-1.3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[3].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type double with a missing value
    /// </summary>
    public virtual void TestDoubleMissing()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", -1.3));
        doc.Add(NewStringField("value", "-1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333333));
        doc.Add(NewStringField("value", "4.2333333333333", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333332));
        doc.Add(NewStringField("value", "4.2333333333332", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Double));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(4, td.TotalHits.Value);
        // null treated as a 0
        AssertEquals("-1.3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertNull(searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("4.2333333333332", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        AssertEquals("4.2333333333333", searcher.GetStoredFields().GetDocument(td.ScoreDocs[3].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type double, specifying the missing value should be treated as
    /// double.MaxValue
    /// </summary>
    public virtual void TestDoubleMissingLast()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", -1.3));
        doc.Add(NewStringField("value", "-1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333333));
        doc.Add(NewStringField("value", "4.2333333333333", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333332));
        doc.Add(NewStringField("value", "4.2333333333332", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortField("value", SortFieldType.Double, false, double.MaxValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(4, td.TotalHits.Value);
        // null treated as double.MaxValue
        AssertEquals("-1.3", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4.2333333333332", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("4.2333333333333", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value"]);
        AssertNull(searcher.GetStoredFields().GetDocument(td.ScoreDocs[3].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on multiple sort fields
    /// </summary>
    public virtual void TestMultiSort()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new SortedDocValuesField("value1", NewBytesRef("foo")));
        doc.Add(new NumericDocValuesField("value2", 0));
        doc.Add(NewStringField("value1", "foo", Field.Store.Yes));
        doc.Add(NewStringField("value2", "0", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedDocValuesField("value1", NewBytesRef("bar")));
        doc.Add(new NumericDocValuesField("value2", 1));
        doc.Add(NewStringField("value1", "bar", Field.Store.Yes));
        doc.Add(NewStringField("value2", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedDocValuesField("value1", NewBytesRef("bar")));
        doc.Add(new NumericDocValuesField("value2", 0));
        doc.Add(NewStringField("value1", "bar", Field.Store.Yes));
        doc.Add(NewStringField("value2", "0", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedDocValuesField("value1", NewBytesRef("foo")));
        doc.Add(new NumericDocValuesField("value2", 1));
        doc.Add(NewStringField("value1", "foo", Field.Store.Yes));
        doc.Add(NewStringField("value2", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value1", SortFieldType.String), new SortField("value2", SortFieldType.Long));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(4, td.TotalHits.Value);
        // 'bar' comes before 'foo'
        AssertEquals("bar", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value1"]);
        AssertEquals("bar", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value1"]);
        AssertEquals("foo", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value1"]);
        AssertEquals("foo", searcher.GetStoredFields().GetDocument(td.ScoreDocs[3].Doc)["value1"]);
        // 0 comes before 1
        AssertEquals("0", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value2"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[1].Doc)["value2"]);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(td.ScoreDocs[2].Doc)["value2"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(td.ScoreDocs[3].Doc)["value2"]);
        // Now with overflow
        td = searcher.Search(MatchAllDocsQuery.Instance, 1, sort);
        AssertEquals(4, td.TotalHits.Value);
        AssertEquals("bar", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value1"]);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(td.ScoreDocs[0].Doc)["value2"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestRewrite()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        using (DirectoryReader reader = writer.GetReader())
        {
            IndexSearcher searcher = NewSearcher(reader);
            LongValuesSource longSource = LongValuesSource.Constant(1L);
            Sort sort = new Sort(longSource.GetSortField(false));
            AssertSame(sort, sort.Rewrite(searcher));
            DoubleValuesSource doubleSource = DoubleValuesSource.Constant(1.0);
            sort = new Sort(doubleSource.GetSortField(false));
            AssertSame(sort, sort.Rewrite(searcher));
        }
    }

    public virtual void TestStringGhost()
    {
        DoTestStringGhost(true);
        DoTestStringGhost(false);
    }

    private void DoTestStringGhost(bool indexed)
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig());
        Document doc = new Document();
        doc.Add(new SortedDocValuesField("value", NewBytesRef("foo")));
        if (indexed)
        {
            doc.Add(NewStringField("value", "foo", Field.Store.Yes));
        }

        doc.Add(new StringField("id", "0", Field.Store.No));
        writer.AddDocument(doc);
        writer.AddDocument(new Document());
        writer.Flush();
        writer.AddDocument(new Document());
        writer.Flush();
        writer.DeleteDocuments(new Term("id", "0"));
        writer.ForceMerge(1);
        IndexReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.String));
        TopFieldDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        AssertNull(((FieldDoc)td.ScoreDocs[0]).Fields.GetValue(0));
        AssertNull(((FieldDoc)td.ScoreDocs[1]).Fields.GetValue(0));
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestIntGhost()
    {
        DoTestIntGhost(true);
        DoTestIntGhost(false);
    }

    private void DoTestIntGhost(bool indexed)
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig());
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("value", 3));
        if (indexed)
        {
            doc.Add(new IntPoint("value", 3));
        }

        doc.Add(new StringField("id", "0", Field.Store.No));
        writer.AddDocument(doc);
        writer.AddDocument(new Document());
        writer.Flush();
        writer.AddDocument(new Document());
        writer.Flush();
        writer.DeleteDocuments(new Term("id", "0"));
        writer.ForceMerge(1);
        IndexReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Int));
        TopFieldDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        AssertEquals(0, ((FieldDoc)td.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(0, ((FieldDoc)td.ScoreDocs[1]).Fields.GetValue(0));
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestLongGhost()
    {
        DoTestLongGhost(true);
        DoTestLongGhost(false);
    }

    private void DoTestLongGhost(bool indexed)
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig());
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("value", 3L));
        if (indexed)
        {
            doc.Add(new LongPoint("value", 3L));
        }

        doc.Add(new StringField("id", "0", Field.Store.No));
        writer.AddDocument(doc);
        writer.AddDocument(new Document());
        writer.Flush();
        writer.AddDocument(new Document());
        writer.Flush();
        writer.DeleteDocuments(new Term("id", "0"));
        writer.ForceMerge(1);
        IndexReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Long));
        TopFieldDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        AssertEquals(0L, ((FieldDoc)td.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(0L, ((FieldDoc)td.ScoreDocs[1]).Fields.GetValue(0));
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestDoubleGhost()
    {
        DoTestDoubleGhost(true);
        DoTestDoubleGhost(false);
    }

    private void DoTestDoubleGhost(bool indexed)
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig());
        Document doc = new Document();
        doc.Add(new DoubleDocValuesField("value", 1.25));
        if (indexed)
        {
            doc.Add(new DoublePoint("value", 1.25));
        }

        doc.Add(new StringField("id", "0", Field.Store.No));
        writer.AddDocument(doc);
        writer.AddDocument(new Document());
        writer.Flush();
        writer.AddDocument(new Document());
        writer.Flush();
        writer.DeleteDocuments(new Term("id", "0"));
        writer.ForceMerge(1);
        IndexReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Double));
        TopFieldDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        AssertEquals(0.0, ((FieldDoc)td.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(0.0, ((FieldDoc)td.ScoreDocs[1]).Fields.GetValue(0));
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFloatGhost()
    {
        DoTestFloatGhost(true);
        DoTestFloatGhost(false);
    }

    private void DoTestFloatGhost(bool indexed)
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig());
        Document doc = new Document();
        doc.Add(new FloatDocValuesField("value", 1.25F));
        if (indexed)
        {
            doc.Add(new FloatPoint("value", 1.25F));
        }

        doc.Add(new StringField("id", "0", Field.Store.No));
        writer.AddDocument(doc);
        writer.AddDocument(new Document());
        writer.Flush();
        writer.AddDocument(new Document());
        writer.Flush();
        writer.DeleteDocuments(new Term("id", "0"));
        writer.ForceMerge(1);
        IndexReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortFieldType.Float));
        TopFieldDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(2, td.TotalHits.Value);
        AssertEquals(0.0F, ((FieldDoc)td.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(0.0F, ((FieldDoc)td.ScoreDocs[1]).Fields.GetValue(0));
        ir.Dispose();
        dir.Dispose();
    }
}
