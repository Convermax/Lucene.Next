using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Index;
public class TestAssertingLeafReader : LuceneTestCase
{
    public virtual void TestAssertBits()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        // Not deleted:
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        // Does get deleted:
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "0", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        w.DeleteDocuments(new Term("id", "0"));
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.Leaves().Count);
        AssertEquals(2, r.MaxDoc());
        AssertEquals(1, r.NumDocs());
        r = new AssertingDirectoryReader((Org.Apache.Lucene.Index.DirectoryReader)(r));
        IndexReader r2 = r;
        ThreadWrapper thread = new AnonymousThreadWrapper(r2);
        thread.Start();
        thread.Join();
        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            foreach (LeafReaderContext context in r2.Leaves())
            {
                context.Reader().GetLiveDocs()[0];
            }
        }

        private readonly IndexReader r2;
        public AnonymousThreadWrapper(IndexReader r2)
        {
            this.r2 = r2;
        }
    }
}