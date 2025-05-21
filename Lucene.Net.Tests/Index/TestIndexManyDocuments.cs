using Org.Apache.Lucene.Document;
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

namespace Org.Apache.Lucene.Index;
public class TestIndexManyDocuments : LuceneTestCase
{
    public virtual void Test()
    {
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir());
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig();
        iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 100, 2000));
        int numDocs = AtLeast(10000);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        AtomicInt32 count = new AtomicInt32();
        ThreadWrapper[] threads = new ThreadWrapper[2];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper(count, numDocs, w);
            threads[i].Start();
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        AssertEquals("lost " + (numDocs - w.GetDocStats().maxDoc) + " documents; maxBufferedDocs=" + iwc.GetMaxBufferedDocs(), numDocs, w.GetDocStats().maxDoc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals(numDocs, r.MaxDoc());
        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            while (count.GetAndIncrement() < numDocs)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewTextField("field", "text", Field.Store.NO));
                try
                {
                    w.AddDocument(doc);
                }
                catch (System.IO.IOException ioe)
                {
                    throw new Exception(ioe);
                }
            }
        }

        private readonly AtomicInt32 count;
        private readonly int numDocs;
        private readonly Org.Apache.Lucene.Index.IndexWriter w;
        public AnonymousThreadWrapper(AtomicInt32 count, int numDocs, Org.Apache.Lucene.Index.IndexWriter w)
        {
            this.count = count;
            this.numDocs = numDocs;
            this.w = w;
        }
    }
}