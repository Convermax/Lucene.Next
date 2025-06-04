using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Index;
public class TestIndexManyDocuments : LuceneTestCase
{
    // TODO: incredibly slow
    [Nightly]
    public virtual void Test()
    {
        Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir());
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 100, 2000));
        int numDocs = AtLeast(10000);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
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
        public override void Run()
        {
            while (count.GetAndIncrement() < numDocs)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField("field", "text", Field.Store.NO));
                try
                {
                    w.AddDocument(doc);
                }
                catch (System.IO.IOException ioe)
                {
                    throw new Exception(nameof(IOException), ioe);
                }
            }
        }

        private readonly AtomicInt32 count;
        private readonly int numDocs;
        private readonly Lucene.Index.IndexWriter w;
        public AnonymousThreadWrapper(AtomicInt32 count, int numDocs, Lucene.Index.IndexWriter w)
        {
            this.count = count;
            this.numDocs = numDocs;
            this.w = w;
        }
    }
}