using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

using static System.MatcherAssert.Matchers;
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
        SortField sortField1 = new SortField("foo", SortField.Type.STRING);
        SortField sortField2 = new SortField("foo", SortField.Type.STRING);
        AssertEquals(new Sort(sortField1), new Sort(sortField2));
        sortField2 = new SortField("bar", SortField.Type.STRING);
        AssertDifferent(new Sort(sortField1), new Sort(sortField2));
        sortField2 = new SortField("foo", SortField.Type.LONG);
        AssertDifferent(new Sort(sortField1), new Sort(sortField2));
        sortField2 = new SortField("foo", SortField.Type.STRING, false, SortField.STRING_FIRST);
        AssertDifferent(new Sort(sortField1), new Sort(sortField2));
        sortField2 = new SortField("foo", SortField.Type.STRING, false);
        AssertEquals(new Sort(sortField1), new Sort(sortField2));
        sortField2 = new SortField("foo", SortField.Type.STRING, true);
        AssertDifferent(new Sort(sortField1), new Sort(sortField2));
    }

    public virtual void TestStringMissingValues()
    {
        Exception e = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new Sort(new SortField("foo", SortField.Type.STRING, false, "invalid value"));
        }));
        AssertThat(e.GetMessage(), EqualTo("For Type.STRING, missing value must be either STRING_FIRST or STRING_LAST"));
    }

    /// <summary>
    /// Tests sorting on type string
    /// </summary>
    public virtual void TestString()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("value", NewBytesRef("foo")));
        doc.Add(NewStringField("value", "foo", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("value", "bar", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.STRING));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'bar' comes before 'foo'
        AssertEquals("bar", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("foo", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests reverse sorting on type string
    /// </summary>
    public virtual void TestStringReverse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("value", "bar", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("value", NewBytesRef("foo")));
        doc.Add(NewStringField("value", "foo", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.STRING, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'foo' comes after 'bar' in reverse order
        AssertEquals("foo", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("bar", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type string_val
    /// </summary>
    public virtual void TestStringVal()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("value", NewBytesRef("foo")));
        doc.Add(NewStringField("value", "foo", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("value", "bar", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.STRING_VAL));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'bar' comes before 'foo'
        AssertEquals("bar", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("foo", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests reverse sorting on type string_val
    /// </summary>
    public virtual void TestStringValReverse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("value", "bar", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("value", NewBytesRef("foo")));
        doc.Add(NewStringField("value", "foo", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.STRING_VAL, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'foo' comes after 'bar' in reverse order
        AssertEquals("foo", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("bar", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type int
    /// </summary>
    public virtual void TestInt()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 300000));
        doc.Add(NewStringField("value", "300000", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.INT));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // numeric order
        AssertEquals("-1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("300000", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type int in reverse
    /// </summary>
    public virtual void TestIntReverse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 300000));
        doc.Add(NewStringField("value", "300000", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.INT, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // reverse numeric order
        AssertEquals("300000", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("-1", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type int with a missing value
    /// </summary>
    public virtual void TestIntMissing()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.INT));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // null is treated as a 0
        AssertEquals("-1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertNull(searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("4", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type int, specifying the missing value should be treated as int.MaxValue
    /// </summary>
    public virtual void TestIntMissingLast()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortField("value", SortField.Type.INT, false, int.MaxValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // null is treated as a int.MaxValue
        AssertEquals("-1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertNull(searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type long
    /// </summary>
    public virtual void TestLong()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 3000000000L));
        doc.Add(NewStringField("value", "3000000000", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.LONG));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // numeric order
        AssertEquals("-1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("3000000000", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type long in reverse
    /// </summary>
    public virtual void TestLongReverse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 3000000000L));
        doc.Add(NewStringField("value", "3000000000", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.LONG, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // reverse numeric order
        AssertEquals("3000000000", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("-1", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type long with a missing value
    /// </summary>
    public virtual void TestLongMissing()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.LONG));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // null is treated as 0
        AssertEquals("-1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertNull(searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("4", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type long, specifying the missing value should be treated as long.MaxValue
    /// </summary>
    public virtual void TestLongMissingLast()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", -1));
        doc.Add(NewStringField("value", "-1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 4));
        doc.Add(NewStringField("value", "4", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortField("value", SortField.Type.LONG, false, long.MaxValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // null is treated as long.MaxValue
        AssertEquals("-1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertNull(searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type float
    /// </summary>
    public virtual void TestFloat()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new FloatDocValuesField("value", 30.1F));
        doc.Add(NewStringField("value", "30.1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatDocValuesField("value", -1.3F));
        doc.Add(NewStringField("value", "-1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatDocValuesField("value", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.FLOAT));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // numeric order
        AssertEquals("-1.3", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4.2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("30.1", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type float in reverse
    /// </summary>
    public virtual void TestFloatReverse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new FloatDocValuesField("value", 30.1F));
        doc.Add(NewStringField("value", "30.1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatDocValuesField("value", -1.3F));
        doc.Add(NewStringField("value", "-1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatDocValuesField("value", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.FLOAT, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // reverse numeric order
        AssertEquals("30.1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4.2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("-1.3", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type float with a missing value
    /// </summary>
    public virtual void TestFloatMissing()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatDocValuesField("value", -1.3F));
        doc.Add(NewStringField("value", "-1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatDocValuesField("value", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.FLOAT));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // null is treated as 0
        AssertEquals("-1.3", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertNull(searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("4.2", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type float, specifying the missing value should be treated as float.MaxValue
    /// </summary>
    public virtual void TestFloatMissingLast()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatDocValuesField("value", -1.3F));
        doc.Add(NewStringField("value", "-1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatDocValuesField("value", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortField("value", SortField.Type.FLOAT, false, float.MaxValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
        // null is treated as float.MaxValue
        AssertEquals("-1.3", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4.2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertNull(searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type double
    /// </summary>
    public virtual void TestDouble()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", 30.1));
        doc.Add(NewStringField("value", "30.1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", -1.3));
        doc.Add(NewStringField("value", "-1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333333));
        doc.Add(NewStringField("value", "4.2333333333333", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333332));
        doc.Add(NewStringField("value", "4.2333333333332", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.DOUBLE));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(4, td.totalHits.value);
        // numeric order
        AssertEquals("-1.3", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4.2333333333332", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("4.2333333333333", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        AssertEquals("30.1", searcher.StoredFields().Document(td.scoreDocs[3].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type double with +/- zero
    /// </summary>
    public virtual void TestDoubleSignedZero()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", +0D));
        doc.Add(NewStringField("value", "+0", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", -0D));
        doc.Add(NewStringField("value", "-0", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.DOUBLE));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // numeric order
        AssertEquals("-0", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("+0", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type double in reverse
    /// </summary>
    public virtual void TestDoubleReverse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", 30.1));
        doc.Add(NewStringField("value", "30.1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", -1.3));
        doc.Add(NewStringField("value", "-1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333333));
        doc.Add(NewStringField("value", "4.2333333333333", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333332));
        doc.Add(NewStringField("value", "4.2333333333332", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.DOUBLE, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(4, td.totalHits.value);
        // numeric order
        AssertEquals("30.1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4.2333333333333", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("4.2333333333332", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        AssertEquals("-1.3", searcher.StoredFields().Document(td.scoreDocs[3].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type double with a missing value
    /// </summary>
    public virtual void TestDoubleMissing()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", -1.3));
        doc.Add(NewStringField("value", "-1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333333));
        doc.Add(NewStringField("value", "4.2333333333333", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333332));
        doc.Add(NewStringField("value", "4.2333333333332", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.DOUBLE));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(4, td.totalHits.value);
        // null treated as a 0
        AssertEquals("-1.3", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertNull(searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("4.2333333333332", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        AssertEquals("4.2333333333333", searcher.StoredFields().Document(td.scoreDocs[3].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on type double, specifying the missing value should be treated as
    /// double.MaxValue
    /// </summary>
    public virtual void TestDoubleMissingLast()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", -1.3));
        doc.Add(NewStringField("value", "-1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333333));
        doc.Add(NewStringField("value", "4.2333333333333", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", 4.2333333333332));
        doc.Add(NewStringField("value", "4.2333333333332", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortField("value", SortField.Type.DOUBLE, false, double.MaxValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(4, td.totalHits.value);
        // null treated as double.MaxValue
        AssertEquals("-1.3", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4.2333333333332", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("4.2333333333333", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value"]);
        AssertNull(searcher.StoredFields().Document(td.scoreDocs[3].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests sorting on multiple sort fields
    /// </summary>
    public virtual void TestMultiSort()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("value1", NewBytesRef("foo")));
        doc.Add(new NumericDocValuesField("value2", 0));
        doc.Add(NewStringField("value1", "foo", Field.Store.YES));
        doc.Add(NewStringField("value2", "0", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("value1", NewBytesRef("bar")));
        doc.Add(new NumericDocValuesField("value2", 1));
        doc.Add(NewStringField("value1", "bar", Field.Store.YES));
        doc.Add(NewStringField("value2", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("value1", NewBytesRef("bar")));
        doc.Add(new NumericDocValuesField("value2", 0));
        doc.Add(NewStringField("value1", "bar", Field.Store.YES));
        doc.Add(NewStringField("value2", "0", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("value1", NewBytesRef("foo")));
        doc.Add(new NumericDocValuesField("value2", 1));
        doc.Add(NewStringField("value1", "foo", Field.Store.YES));
        doc.Add(NewStringField("value2", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value1", SortField.Type.STRING), new SortField("value2", SortField.Type.LONG));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(4, td.totalHits.value);
        // 'bar' comes before 'foo'
        AssertEquals("bar", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value1"]);
        AssertEquals("bar", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value1"]);
        AssertEquals("foo", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value1"]);
        AssertEquals("foo", searcher.StoredFields().Document(td.scoreDocs[3].doc)["value1"]);
        // 0 comes before 1
        AssertEquals("0", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value2"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["value2"]);
        AssertEquals("0", searcher.StoredFields().Document(td.scoreDocs[2].doc)["value2"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[3].doc)["value2"]);
        // Now with overflow
        td = searcher.Search(MatchAllDocsQuery.INSTANCE, 1, sort);
        AssertEquals(4, td.totalHits.value);
        AssertEquals("bar", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value1"]);
        AssertEquals("0", searcher.StoredFields().Document(td.scoreDocs[0].doc)["value2"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestRewrite()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        using (Lucene.Index.DirectoryReader reader = writer.GetReader())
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("value", NewBytesRef("foo")));
        if (indexed)
        {
            doc.Add(NewStringField("value", "foo", Field.Store.YES));
        }

        doc.Add(new StringField("id", "0", Field.Store.NO));
        writer.AddDocument(doc);
        writer.AddDocument(new Lucene.Document.Document());
        writer.Flush();
        writer.AddDocument(new Lucene.Document.Document());
        writer.Flush();
        writer.DeleteDocuments(new Term("id", "0"));
        writer.ForceMerge(1);
        IndexReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.STRING));
        TopFieldDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        AssertNull(((FieldDoc)(td.scoreDocs[0])).fields.GetValue(0));
        AssertNull(((FieldDoc)(td.scoreDocs[1])).fields.GetValue(0));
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 3));
        if (indexed)
        {
            doc.Add(new IntPoint("value", 3));
        }

        doc.Add(new StringField("id", "0", Field.Store.NO));
        writer.AddDocument(doc);
        writer.AddDocument(new Lucene.Document.Document());
        writer.Flush();
        writer.AddDocument(new Lucene.Document.Document());
        writer.Flush();
        writer.DeleteDocuments(new Term("id", "0"));
        writer.ForceMerge(1);
        IndexReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.INT));
        TopFieldDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        AssertEquals(0, ((FieldDoc)(td.scoreDocs[0])).fields.GetValue(0));
        AssertEquals(0, ((FieldDoc)(td.scoreDocs[1])).fields.GetValue(0));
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("value", 3L));
        if (indexed)
        {
            doc.Add(new LongPoint("value", 3L));
        }

        doc.Add(new StringField("id", "0", Field.Store.NO));
        writer.AddDocument(doc);
        writer.AddDocument(new Lucene.Document.Document());
        writer.Flush();
        writer.AddDocument(new Lucene.Document.Document());
        writer.Flush();
        writer.DeleteDocuments(new Term("id", "0"));
        writer.ForceMerge(1);
        IndexReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.LONG));
        TopFieldDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        AssertEquals(0L, ((FieldDoc)(td.scoreDocs[0])).fields.GetValue(0));
        AssertEquals(0L, ((FieldDoc)(td.scoreDocs[1])).fields.GetValue(0));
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new DoubleDocValuesField("value", 1.25));
        if (indexed)
        {
            doc.Add(new DoublePoint("value", 1.25));
        }

        doc.Add(new StringField("id", "0", Field.Store.NO));
        writer.AddDocument(doc);
        writer.AddDocument(new Lucene.Document.Document());
        writer.Flush();
        writer.AddDocument(new Lucene.Document.Document());
        writer.Flush();
        writer.DeleteDocuments(new Term("id", "0"));
        writer.ForceMerge(1);
        IndexReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.DOUBLE));
        TopFieldDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        AssertEquals(0.0, ((FieldDoc)(td.scoreDocs[0])).fields.GetValue(0));
        AssertEquals(0.0, ((FieldDoc)(td.scoreDocs[1])).fields.GetValue(0));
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new FloatDocValuesField("value", 1.25F));
        if (indexed)
        {
            doc.Add(new FloatPoint("value", 1.25F));
        }

        doc.Add(new StringField("id", "0", Field.Store.NO));
        writer.AddDocument(doc);
        writer.AddDocument(new Lucene.Document.Document());
        writer.Flush();
        writer.AddDocument(new Lucene.Document.Document());
        writer.Flush();
        writer.DeleteDocuments(new Term("id", "0"));
        writer.ForceMerge(1);
        IndexReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortField("value", SortField.Type.FLOAT));
        TopFieldDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        AssertEquals(0.0F, ((FieldDoc)(td.scoreDocs[0])).fields.GetValue(0));
        AssertEquals(0.0F, ((FieldDoc)(td.scoreDocs[1])).fields.GetValue(0));
        ir.Dispose();
        dir.Dispose();
    }
}