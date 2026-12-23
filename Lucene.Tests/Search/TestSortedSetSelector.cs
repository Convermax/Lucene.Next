using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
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
[SuppressCodecs("SimpleText")]
public class TestSortedSetSelector : LuceneTestCase
{
    public virtual void TestMax()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MAX));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'baz' comes before 'foo'
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxReverse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", true, SortedSetSelector.Type.MAX));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'baz' comes before 'foo'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxMissingFirst()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MAX, SortField.STRING_FIRST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MAX, SortField.STRING_LAST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MAX));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMin()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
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
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'b' comes before 'c'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMinReverse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", true, SortedSetSelector.Type.MIDDLE_MIN));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'b' comes before 'c'
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMinMissingFirst()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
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
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MIN, SortField.STRING_FIRST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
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
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MIN, SortField.STRING_LAST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MIN));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMax()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MAX));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'b' comes before 'c'
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMaxReverse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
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
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'b' comes before 'c'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMiddleMaxMissingFirst()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MAX, SortField.STRING_FIRST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("a")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("c")));
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("d")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("b")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        SortField sortField = new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MAX, SortField.STRING_LAST);
        Sort sort = new Sort(sortField);
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(3, td.totalHits.value);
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("baz")));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("value", NewBytesRef("bar")));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        // slow wrapper does not support random access ordinals (there is no need for that!)
        IndexSearcher searcher = NewSearcher(ir, false);
        Sort sort = new Sort(new SortedSetSortField("value", false, SortedSetSelector.Type.MIDDLE_MAX));
        TopDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
        AssertEquals(2, td.totalHits.value);
        // 'bar' comes before 'baz'
        AssertEquals("1", searcher.StoredFields().Document(td.scoreDocs[0].doc)["id"]);
        AssertEquals("2", searcher.StoredFields().Document(td.scoreDocs[1].doc)["id"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestMinIntoBitSetAtOrPastUpTo()
    {
        DoTestIntoBitSetAtOrPastUpTo(SortedSetSelector.Type.MIN, "a", "e");
    }

    public virtual void TestMaxIntoBitSetAtOrPastUpTo()
    {
        DoTestIntoBitSetAtOrPastUpTo(SortedSetSelector.Type.MAX, "d", "f");
    }

    public virtual void TestMiddleMinIntoBitSetAtOrPastUpTo()
    {
        DoTestIntoBitSetAtOrPastUpTo(SortedSetSelector.Type.MIDDLE_MIN, "b", "e");
    }

    public virtual void TestMiddleMaxIntoBitSetAtOrPastUpTo()
    {
        DoTestIntoBitSetAtOrPastUpTo(SortedSetSelector.Type.MIDDLE_MAX, "c", "f");
    }

    private void DoTestIntoBitSetAtOrPastUpTo(SortedSetSelector.Type type, string expected0, string expected1)
    {
        Lucene.Store.Directory dir = NewDirectory();
        // The assertions below rely on doc IDs matching the insertion order, so use a merge policy
        // that never reorders documents (MockRandomMergePolicy may reverse them).
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        foreach (string value in new string[] { "a", "b", "c", "d" })
        {
            doc.Add(new SortedSetDocValuesField("value", NewBytesRef(value)));
        }

        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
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
        AssertEquals(NewBytesRef(expected0), values.LookupOrd(values.OrdValue()));

        // Already at upTo: this must be a no-op and keep the current value
        FixedBitSet bitSet = new FixedBitSet(leaf.MaxDoc());
        values.IntoBitSet(0, bitSet, 0);
        AssertEquals(0, values.DocID());
        AssertEquals(0, bitSet.Cardinality());
        AssertEquals(NewBytesRef(expected0), values.LookupOrd(values.OrdValue()));

        values.IntoBitSet(1, bitSet, 0);
        AssertEquals(1, values.DocID());
        AssertTrue(bitSet.Get(0));
        AssertEquals(NewBytesRef(expected1), values.LookupOrd(values.OrdValue()));

        ir.Dispose();
        dir.Dispose();
    }
}