using Org.Apache.Lucene.Document;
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

namespace Org.Apache.Lucene.Index;
public class TestRollback : LuceneTestCase
{
    // LUCENE-2536
    public virtual void TestRollbackIntegrityWithBufferFlush()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter rw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 5; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("pk", Convert.ToString(i), Field.Store.YES));
            rw.AddDocument(doc);
        }

        rw.Dispose();
        // If buffer size is small enough to cause a flush, errors ensue...
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetOpenMode(IndexWriterConfig.OpenMode.APPEND));
        for (int i = 0; i < 3; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string value = Convert.ToString(i);
            doc.Add(NewStringField("pk", value, Field.Store.YES));
            doc.Add(NewStringField("text", "foo", Field.Store.YES));
            w.UpdateDocument(new Term("pk", value), doc);
        }

        w.Rollback();
        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals("index should contain same number of docs post rollback", 5, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }
}