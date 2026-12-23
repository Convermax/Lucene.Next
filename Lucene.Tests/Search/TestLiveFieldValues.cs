using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Search;
public class TestLiveFieldValues : LuceneTestCase
{
    public virtual void Test()
    {
        Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("livefieldupdates"));
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        SearcherManager mgr = new SearcherManager(w, new AnonymousSearcherFactory());
        int missing = -1;
        LiveFieldValues<IndexSearcher, int?> rt = new AnonymousLiveFieldValues(mgr, missing);
        int numThreads = TestUtil.NextInt(Random(), 2, 5);
        if (VERBOSE)
        {
            DummySystem.@out.Println(numThreads + " threads");
        }

        CountDownLatch startingGun = new CountDownLatch(1);
        IList<ThreadWrapper> threads = new List<ThreadWrapper>();
        int iters = AtLeast(1000);
        int idCount = TestUtil.NextInt(Random(), 100, 10000);
        double reopenChance = Random().NextDouble() * 0.01;
        double deleteChance = Random().NextDouble() * 0.25;
        double addChance = Random().NextDouble() * 0.5;
        for (int t = 0; t < numThreads; t++)
        {
            int threadID = t;
            Random threadRandom = new Random(Random().NextInt());
            ThreadWrapper thread = new AnonymousThreadWrapper(startingGun, iters, threadRandom, addChance, threadID, idCount, w, rt, deleteChance, missing, reopenChance, mgr);
            threads.Add(thread);
            thread.Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        mgr.MaybeRefresh();
        AssertEquals(0, rt.Size());
        rt.Dispose();
        mgr.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousSearcherFactory : SearcherFactory
    {
        public override IndexSearcher NewSearcher(IndexReader r, IndexReader previous)
        {
            return new IndexSearcher(r);
        }
    }

    private sealed class AnonymousLiveFieldValues : LiveFieldValues<IndexSearcher, int?>
    {
        public AnonymousLiveFieldValues(ReferenceManager<IndexSearcher> mgr, int? missingValue) : base(mgr, missingValue)
        {
        }

        protected override int? LookupFromSearcher(IndexSearcher s, string id)
        {
            TermQuery tq = new TermQuery(new Term("id", id));
            TopDocs hits = s.Search(tq, 1);
            AssertTrue(hits.totalHits.value <= 1);
            if (hits.totalHits.value == 0)
            {
                return null;
            }
            else
            {
                Lucene.Document.Document doc = s.StoredFields().Document(hits.scoreDocs[0].doc);
                return (int)(doc.GetField("field").NumericValue());
            }
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                Dictionary<string, int> values = new Dictionary<string, int>();
                IList<string> allIDs = Collections.SynchronizedList(new List<string>());
                startingGun.Await();
                for (int iter = 0; iter < iters; iter++)
                {
                    // Add/update a document
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    // Threads must not update the same id at the
                    // same time:
                    if (threadRandom.NextDouble() <= addChance)
                    {
                        string id = String.Format(Locale.ROOT, "{0}_{1:x4}", threadID, threadRandom.NextInt(idCount));
                        int field = threadRandom.NextInt(int.MaxValue);
                        doc.Add(NewStringField("id", NewBytesRef(id), Field.Store.YES));
                        doc.Add(new StoredField("field", field));
                        w.UpdateDocument(new Term("id", id), doc);
                        rt.Add(id, field);
                        if (values.Put(id, field) == null)
                        {
                            allIDs.Add(id);
                        }
                    }

                    if (allIDs.Count > 0 && threadRandom.NextDouble() <= deleteChance)
                    {
                        string randomID = allIDs[threadRandom.NextInt(allIDs.Count)];
                        w.DeleteDocuments(new Term("id", NewBytesRef(randomID)));
                        rt.Delete(randomID);
                        values.Put(randomID, missing);
                    }

                    if (threadRandom.NextDouble() <= reopenChance || rt.Size() > 10000)
                    {
                        // System.out.println("refresh @ " + rt.size());
                        mgr.MaybeRefresh();
                        if (VERBOSE)
                        {
                            IndexSearcher s = mgr.Acquire();
                            try
                            {
                                DummySystem.@out.Println("TEST: reopen " + s);
                            }
                            finally
                            {
                                mgr.Release(s);
                            }

                            DummySystem.@out.Println("TEST: " + values.Count + " values");
                        }
                    }

                    if (threadRandom.NextInt(10) == 7)
                    {
                        AssertEquals(null, rt["foo"]);
                    }

                    if (allIDs.Count > 0)
                    {
                        string randomID = allIDs[threadRandom.NextInt(allIDs.Count)];
                        int? expected = values[randomID];
                        if (Objects.Equals(expected, missing))
                        {
                            expected = null;
                        }

                        AssertEquals("id=" + randomID, expected, rt[randomID]);
                    }
                }
            }
            catch (Exception t)
            {
                throw new Exception(nameof(Exception), t);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly int iters;
        private readonly Random threadRandom;
        private readonly double addChance;
        private readonly int threadID;
        private readonly int idCount;
        private readonly Lucene.Index.IndexWriter w;
        private readonly LiveFieldValues<IndexSearcher, int?> rt;
        private readonly double deleteChance;
        private readonly int missing;
        private readonly double reopenChance;
        private readonly SearcherManager mgr;
        public AnonymousThreadWrapper(CountDownLatch startingGun, int iters, Random threadRandom, double addChance, int threadID, int idCount, Lucene.Index.IndexWriter w, LiveFieldValues<IndexSearcher, int?> rt, double deleteChance, int missing, double reopenChance, SearcherManager mgr)
        {
            this.startingGun = startingGun;
            this.iters = iters;
            this.threadRandom = threadRandom;
            this.addChance = addChance;
            this.threadID = threadID;
            this.idCount = idCount;
            this.w = w;
            this.rt = rt;
            this.deleteChance = deleteChance;
            this.missing = missing;
            this.reopenChance = reopenChance;
            this.mgr = mgr;
        }
    }
}
