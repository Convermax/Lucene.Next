using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestSortedSetSortField : LuceneTestCase
{
    public virtual void TestEmptyIndex()
    {
        IndexSearcher empty = NewSearcher(new MultiReader());
        Query query = new TermQuery(new Term("contents", "foo"));
        TopDocs td = empty.Search(query, 10, new Sort(new SortedSetSortField("sortedset", false)), true);
        AssertEquals(0, td.totalHits.Value());
        // for an empty index, any selector should work
        foreach (SortedSetSelector.Type v in SortedSetSelector.Type.Values())
        {
            td = empty.Search(query, 10, new Sort(new SortedSetSortField("sortedset", false, v)), true);
            AssertEquals(0, td.totalHits.Value());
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
        AssertFalse(sf.Equals(new SortedSetSortField("a", false, SortedSetSelector.Type.MAX)));
        AssertFalse(sf.Equals("foo"));
    }

    public virtual void TestForward()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("value", NewBytesRef("baz"), Field.Store.NO));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("value", NewBytesRef("foo"), Field.Store.NO));
        doc.Add(new KeywordField("value", NewBytesRef("bar"), Field.Store.NO));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedSetSortField("value", false));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestReverse()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("value", NewBytesRef("foo"), Field.Store.NO));
        doc.Add(new KeywordField("value", NewBytesRef("bar"), Field.Store.NO));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("value", NewBytesRef("baz"), Field.Store.NO));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedSetSortField("value", true));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'bar' comes before 'baz'
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingFirst()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("value", NewBytesRef("baz"), Field.Store.NO));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("value", NewBytesRef("foo"), Field.Store.NO));
        doc.Add(new KeywordField("value", NewBytesRef("bar"), Field.Store.NO));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortedSetSortField("value", false);
        sortField.SetMissingValue(SortField.STRING_FIRST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // 'bar' comes before 'baz'
        // null comes first
        AssertEquals("3", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[2].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingLast()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("value", NewBytesRef("baz"), Field.Store.NO));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("value", NewBytesRef("foo"), Field.Store.NO));
        doc.Add(new KeywordField("value", NewBytesRef("bar"), Field.Store.NO));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        SortField sortField = new SortedSetSortField("value", false);
        sortField.SetMissingValue(SortField.STRING_LAST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        // null comes last
        AssertEquals("3", searcher.StoredFields().Document(td.scoreDocs[2].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestSingleton()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("value", NewBytesRef("baz"), Field.Store.NO));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("value", NewBytesRef("bar"), Field.Store.NO));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(new SortedSetSortField("value", false));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }
}