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

namespace Lucene.Search;
public class TestSortedNumericSortField : LuceneTestCase
{
    public virtual void TestEmptyIndex()
    {
        IndexSearcher empty = NewSearcher(new MultiReader());
        Query query = new TermQuery(new Term("contents", "foo"));
        TopDocs td = empty.Search(query, 10, new Sort(new SortedNumericSortField("sortednumeric", SortField.Type.LONG)), true);
        AssertEquals(0, td.totalHits.value);
        // for an empty index, any selector should work
        foreach (SortedNumericSelector.Type v in Enum.GetValues<SortedNumericSelector.Type>())
        {
            td = empty.Search(query, 10, new Sort(new SortedNumericSortField("sortednumeric", SortField.Type.LONG, false, v)), true);
            AssertEquals(0, td.totalHits.value);
        }
    }

    public virtual void TestEquals()
    {
        SortField sf = new SortedNumericSortField("a", SortField.Type.LONG);
        AssertFalse(sf.Equals(null));
        AssertEquals(sf, sf);
        SortField sf2 = new SortedNumericSortField("a", SortField.Type.LONG);
        AssertEquals(sf, sf2);
        AssertEquals(sf.GetHashCode(), sf2.GetHashCode());
        AssertFalse(sf.Equals(new SortedNumericSortField("a", SortField.Type.LONG, true)));
        AssertFalse(sf.Equals(new SortedNumericSortField("a", SortField.Type.FLOAT)));
        AssertFalse(sf.Equals(new SortedNumericSortField("b", SortField.Type.LONG)));
        AssertFalse(sf.Equals(new SortedNumericSortField("a", SortField.Type.LONG, false, SortedNumericSelector.Type.MAX)));
        AssertFalse(sf.Equals("foo"));
    }

    public virtual void TestForward()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntField("value", 5, Field.Store.NO));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntField("value", 3, Field.Store.NO));
        doc.Add(new IntField("value", 7, Field.Store.NO));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedNumericSortField("value", SortField.Type.INT));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 3 comes before 5
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestReverse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntField("value", 3, Field.Store.NO));
        doc.Add(new IntField("value", 7, Field.Store.NO));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntField("value", 5, Field.Store.NO));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedNumericSortField("value", SortField.Type.INT, true));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'bar' comes before 'baz'
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingFirst()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntField("value", 5, Field.Store.NO));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntField("value", 3, Field.Store.NO));
        doc.Add(new IntField("value", 7, Field.Store.NO));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortedNumericSortField("value", SortField.Type.INT, false, SortedNumericSelector.Type.MIN, int.MinValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // 3 comes before 5
        // null comes first
        AssertEquals("3", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[2].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingLast()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntField("value", 5, Field.Store.NO));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntField("value", 3, Field.Store.NO));
        doc.Add(new IntField("value", 7, Field.Store.NO));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortedNumericSortField("value", SortField.Type.INT, false, SortedNumericSelector.Type.MIN, int.MaxValue);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // 3 comes before 5
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        // null comes last
        AssertEquals("3", searcher.StoredFields().Document(td.scoreDocs[2].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestSingleton()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntField("value", 5, Field.Store.NO));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntField("value", 3, Field.Store.NO));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedNumericSortField("value", SortField.Type.INT));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 3 comes before 5
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFloat()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new FloatField("value", -3F, Field.Store.NO));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatField("value", -5F, Field.Store.NO));
        doc.Add(new FloatField("value", 7F, Field.Store.NO));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedNumericSortField("value", SortField.Type.FLOAT));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // -5 comes before -3
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestDouble()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new DoubleField("value", -3D, Field.Store.YES));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoubleField("value", -5D, Field.Store.YES));
        doc.Add(new DoubleField("value", 7D, Field.Store.YES));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedNumericSortField("value", SortField.Type.DOUBLE));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // -5 comes before -3
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }
}