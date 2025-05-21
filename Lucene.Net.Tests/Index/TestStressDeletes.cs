using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestStressDeletes : LuceneTestCase
{
    /// <summary>
    /// Make sure that order of adds/deletes across threads is respected as long as each ID is only
    /// changed by one thread at a time.
    /// </summary>
    public virtual void Test()
    {
        int numIDs = AtLeast(100);
        object[] locks = new object[numIDs];
        for (int i = 0; i < locks.Length; i++)
        {
            locks[i] = new object ();
        }

        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        int iters = AtLeast(2000);
        Dictionary<int, bool> exists = new ConcurrentDictionary();
        ThreadWrapper[] threads = new ThreadWrapper[TestUtil.NextInt(Random(), 2, 6)];
        CountDownLatch startingGun = new CountDownLatch(1);
        int deleteMode = Random().NextInt(3);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper(startingGun, iters, numIDs, locks, exists, w, deleteMode);
            threads[i].Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r);
        foreach (KeyValuePair<int, bool> ent in exists.EntrySet())
        {
            int id = ent.GetKey();
            TopDocs hits = s.Search(new TermQuery(new Term("id", "" + id)), 1);
            if (ent.GetValue())
            {
                AssertEquals(1, hits.totalHits.Value());
            }
            else
            {
                AssertEquals(0, hits.totalHits.Value());
            }
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                startingGun.Await();
                for (int iter = 0; iter < iters; iter++)
                {
                    int id = Random().NextInt(numIDs);
                    lock (locks[id])
                    {
                        bool v = exists[id];
                        if (v == null || v.BooleanValue() == false)
                        {
                            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                            doc.Add(NewStringField("id", "" + id, Field.Store.NO));
                            w.AddDocument(doc);
                            exists.Put(id, true);
                        }
                        else
                        {
                            if (deleteMode == 0)
                            {
                                // Always delete by term
                                w.DeleteDocuments(new Term("id", "" + id));
                            }
                            else if (deleteMode == 1)
                            {
                                // Always delete by query
                                w.DeleteDocuments(new TermQuery(new Term("id", "" + id)));
                            }
                            else
                            {
                                // Mixed
                                if (Random().NextBoolean())
                                {
                                    w.DeleteDocuments(new Term("id", "" + id));
                                }
                                else
                                {
                                    w.DeleteDocuments(new TermQuery(new Term("id", "" + id)));
                                }
                            }

                            exists.Put(id, false);
                        }
                    }

                    if (Random().NextInt(500) == 2)
                    {
                        DirectoryReader.Open(w, Random().NextBoolean(), false).Dispose();
                    }

                    if (Random().NextInt(500) == 2)
                    {
                        w.Commit();
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly int iters;
        private readonly int numIDs;
        private readonly object[] locks;
        private readonly Dictionary<int, bool> exists;
        private readonly Org.Apache.Lucene.Index.IndexWriter w;
        private readonly int deleteMode;
        public AnonymousThreadWrapper(CountDownLatch startingGun, int iters, int numIDs, object[] locks, Dictionary<int, bool> exists, Org.Apache.Lucene.Index.IndexWriter w, int deleteMode)
        {
            this.startingGun = startingGun;
            this.iters = iters;
            this.numIDs = numIDs;
            this.locks = locks;
            this.exists = exists;
            this.w = w;
            this.deleteMode = deleteMode;
        }
    }
}