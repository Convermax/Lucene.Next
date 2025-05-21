using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Tests.Search;
public class TestPerThreadPKLookup : LuceneTestCase
{
    public virtual void TestPKLookupWithUpdate()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document doc;
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "1", Field.Store.NO));
        doc.Add(new KeywordField("version", "1", Field.Store.NO));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "1", Field.Store.NO));
        doc.Add(new KeywordField("version", "2", Field.Store.NO));
        writer.UpdateDocument(new Term("PK", "1"), doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new KeywordField("PK", "1", Field.Store.NO));
        doc.Add(new KeywordField("version", "3", Field.Store.NO));
        // PK updates will be merged to one update.
        writer.UpdateDocument(new Term("PK", "1"), doc);
        writer.Flush();
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        PerThreadPKLookup pk = new PerThreadPKLookup(reader, "PK");
        int docID = pk.Lookup(NewBytesRef("1"));
        AssertEquals(2, docID);
        reader.Dispose();
        dir.Dispose();
    }
}