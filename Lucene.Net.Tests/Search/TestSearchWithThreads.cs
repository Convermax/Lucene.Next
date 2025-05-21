using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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

namespace Org.Apache.Lucene.Search;
public class TestSearchWithThreads : LuceneTestCase
{
    public virtual void Test()
    {
        int numThreads = TEST_NIGHTLY ? 5 : 2;
        int numSearches = TEST_NIGHTLY ? AtLeast(2000) : AtLeast(500);
        int numDocs = TEST_NIGHTLY ? AtLeast(10000) : AtLeast(200);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field body = NewTextField("body", "", Field.Store.NO);
        doc.Add(body);
        StringBuilder sb = new StringBuilder();
        for (int docCount = 0; docCount < numDocs; docCount++)
        {
            int numTerms = Random().NextInt(10);
            for (int termCount = 0; termCount < numTerms; termCount++)
            {
                sb.Append(Random().NextBoolean() ? "aaa" : "bbb");
                sb.Append(' ');
            }

            body.SetStringValue(sb.ToString());
            w.AddDocument(doc);
            sb.Delete(0, sb.Length());
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        AtomicBoolean failed = new AtomicBoolean();
        AtomicInt64 netSearch = new AtomicInt64();
        CollectorManager<object, int> collectorManager = DummyTotalHitCountCollector.CreateManager();
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        for (int threadID = 0; threadID < numThreads; threadID++)
        {
            threads[threadID] = new AnonymousThreadWrapper(numSearches, failed, s, collectorManager, netSearch);
            threads[threadID].SetDaemon(true);
        }

        foreach (ThreadWrapper t in threads)
        {
            t.Start();
        }

        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        if (VERBOSE)
            System.@out.Println(numThreads + " threads did " + netSearch.Get() + " searches");
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                long totHits = 0;
                long totSearch = 0;
                for (; totSearch < numSearches && !failed.Get(); totSearch++)
                {
                    totHits += s.Search(new TermQuery(new Term("body", "aaa")), collectorManager);
                    totHits += s.Search(new TermQuery(new Term("body", "bbb")), collectorManager);
                }

                AssertTrue(totSearch > 0 && totHits > 0);
                netSearch.AddAndGet(totSearch);
            }
            catch (Exception exc)
            {
                failed.Set(true);
                throw new Exception(exc);
            }
        }

        private readonly int numSearches;
        private readonly AtomicBoolean failed;
        private readonly IndexSearcher s;
        private readonly CollectorManager<object, int> collectorManager;
        private readonly AtomicInt64 netSearch;
        public AnonymousThreadWrapper(int numSearches, AtomicBoolean failed, IndexSearcher s, CollectorManager<object, int> collectorManager, AtomicInt64 netSearch)
        {
            this.numSearches = numSearches;
            this.failed = failed;
            this.s = s;
            this.collectorManager = collectorManager;
            this.netSearch = netSearch;
        }
    }
}