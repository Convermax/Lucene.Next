using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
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
[SuppressCodecs("SimpleText")]
public class TestSortedSetSelector : LuceneTestCase
{
    public virtual void TestMax()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MAX));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'baz' comes before 'foo'
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxReverse()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", true, SortedSetSelector.Type.MAX));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'baz' comes before 'foo'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxMissingFirst()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MAX);
        sortField.SetMissingValue(SortField.STRING_FIRST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // null comes first
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        // 'baz' comes before 'foo'
        AssertEquals("3", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[2].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxMissingLast()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MAX);
        sortField.SetMissingValue(SortField.STRING_LAST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // 'baz' comes before 'foo'
        AssertEquals("3", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        // null comes last
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[2].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxSingleton()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MAX));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMin()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MIN));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'b' comes before 'c'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMinReverse()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", true, SortedSetSelector.Type.MIDDLE_MIN));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'b' comes before 'c'
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMinMissingFirst()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MIN);
        sortField.SetMissingValue(SortField.STRING_FIRST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // null comes first
        AssertEquals("3", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        // 'b' comes before 'c'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[2].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMinMissingLast()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MIN);
        sortField.SetMissingValue(SortField.STRING_LAST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // 'b' comes before 'c'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        // null comes last
        AssertEquals("3", searcher.StoredFields().Document(td.scoreDocs[2].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMinSingleton()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MIN));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMax()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MAX));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'b' comes before 'c'
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMaxReverse()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", true, SortedSetSelector.Type.MIDDLE_MAX));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'b' comes before 'c'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMaxMissingFirst()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MAX);
        sortField.SetMissingValue(SortField.STRING_FIRST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // null comes first
        AssertEquals("3", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        // 'b' comes before 'c'
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[2].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMaxMissingLast()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MAX);
        sortField.SetMissingValue(SortField.STRING_LAST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // 'b' comes before 'c'
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        // null comes last
        AssertEquals("3", searcher.StoredFields().Document(td.scoreDocs[2].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMaxSingleton()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MAX));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(2, td.totalHits.Value());
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }
}