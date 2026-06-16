using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Tests.Search;
public class TestPerThreadPKLookup : LuceneTestCase
{
    public virtual void TestReopen()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Lucene.Document.Document doc;
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "1", Field.Store.NO));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "2", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Flush();
        // Terms in PK is null.
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK2", "3", Field.Store.NO));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK2", "4", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Flush();
        Lucene.Index.DirectoryReader reader1 = DirectoryReader.Open(writer);
        PerThreadPKLookup pkLookup1 = new PerThreadPKLookup(reader1, "PK");
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "5", Field.Store.NO));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "6", Field.Store.NO));
        writer.AddDocument(doc);
        // Update liveDocs.
        writer.DeleteDocuments(new Term("PK", "1"));
        writer.Flush();
        // Terms in PK is null.
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK2", "7", Field.Store.NO));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK2", "8", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Flush();
        AssertEquals(0, pkLookup1.Lookup(NewBytesRef("1")));
        AssertEquals(1, pkLookup1.Lookup(NewBytesRef("2")));
        AssertEquals(-1, pkLookup1.Lookup(NewBytesRef("5")));
        AssertEquals(-1, pkLookup1.Lookup(NewBytesRef("8")));
        Lucene.Index.DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader1);
        PerThreadPKLookup pkLookup2 = pkLookup1.Reopen(reader2);
        AssertEquals(-1, pkLookup2.Lookup(NewBytesRef("1")));
        AssertEquals(1, pkLookup2.Lookup(NewBytesRef("2")));
        AssertEquals(4, pkLookup2.Lookup(NewBytesRef("5")));
        AssertEquals(-1, pkLookup2.Lookup(NewBytesRef("8")));
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "9", Field.Store.NO));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "10", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Flush();
        AssertEquals(-1, pkLookup2.Lookup(NewBytesRef("9")));
        Lucene.Index.DirectoryReader reader3 = DirectoryReader.OpenIfChanged(reader2);
        PerThreadPKLookup pkLookup3 = pkLookup2.Reopen(reader3);
        AssertEquals(8, pkLookup3.Lookup(NewBytesRef("9")));
        Lucene.Index.DirectoryReader reader4 = DirectoryReader.OpenIfChanged(reader3);
        AssertNull(pkLookup3.Reopen(reader4));
        writer.Dispose();
        reader1.Dispose();
        reader2.Dispose();
        reader3.Dispose();
        dir.Dispose();
    }

    public virtual void TestPKLookupWithUpdate()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Lucene.Document.Document doc;
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "1", Field.Store.NO));
        doc.Add(new KeywordField("version", "1", Field.Store.NO));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "1", Field.Store.NO));
        doc.Add(new KeywordField("version", "2", Field.Store.NO));
        writer.UpdateDocument(new Term("PK", "1"), doc);
        doc = new Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "1", Field.Store.NO));
        doc.Add(new KeywordField("version", "3", Field.Store.NO));
        // PK updates will be merged to one update.
        writer.UpdateDocument(new Term("PK", "1"), doc);
        writer.Flush();
        writer.Dispose();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        PerThreadPKLookup pk = new PerThreadPKLookup(reader, "PK");
        int docID = pk.Lookup(NewBytesRef("1"));
        AssertEquals(2, docID);
        reader.Dispose();
        dir.Dispose();
    }
}