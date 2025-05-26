using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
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

namespace Org.Apache.Lucene.Search;
[SuppressCodecs("SimpleText", "Direct")]
public class TestSearcherManager : ThreadedIndexingAndSearchingTestCase
{
    internal bool warmCalled;
    private SearcherLifetimeManager.Pruner pruner;
    public virtual void TestSearcherManager()
    {
        pruner = new SearcherLifetimeManager.PruneByAge(TEST_NIGHTLY ? TestUtil.NextInt(Random(), 1, 20) : 1);
        RunTest("TestSearcherManager");
    }

    protected override IndexSearcher GetFinalSearcher()
    {
        if (!isNRT)
        {
            writer.Commit();
        }

        AssertTrue(mgr.MaybeRefresh() || mgr.IsSearcherCurrent());
        return mgr.Acquire();
    }

    private SearcherManager mgr;
    private SearcherLifetimeManager lifetimeMGR;
    private readonly IList<long> pastSearchers = new List();
    private bool isNRT;
    protected override void DoAfterWriter(ExecutorService es)
    {
        SearcherFactory factory = new AnonymousSearcherFactory(es);
        if (Random().NextBoolean())
        {
            // TODO: can we randomize the applyAllDeletes?  But
            // somehow for final searcher we must apply
            // deletes...
            mgr = new SearcherManager(writer, factory);
            isNRT = true;
        }
        else
        {
            // SearcherManager needs to see empty commit:
            writer.Commit();
            mgr = new SearcherManager(dir, factory);
            isNRT = false;
            assertMergedSegmentsWarmed = false;
        }

        lifetimeMGR = new SearcherLifetimeManager();
    }

    private sealed class AnonymousSearcherFactory : SearcherFactory
    {
        public override IndexSearcher NewSearcher(IndexReader r, IndexReader previous)
        {
            IndexSearcher s = new IndexSearcher(r, es);
            this.warmCalled = true;
            s.Search(new TermQuery(new Term("body", "united")), 10);
            return s;
        }

        private readonly ExecutorService es;
        public AnonymousSearcherFactory(ExecutorService es)
        {
            this.es = es;
        }
    }

    [SuppressForbidden(reason: "Thread sleep")]
    protected override void DoSearching(ExecutorService es, int maxIterations)
    {
        ThreadWrapper reopenThread = new AnonymousThreadWrapper(this, maxIterations);
        reopenThread.SetDaemon(true);
        reopenThread.Start();
        RunSearchThreads(maxIterations);
        reopenThread.Join();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        [SuppressForbidden(reason: "Thread sleep")]
        public void Run()
        {
            try
            {
                if (VERBOSE)
                {
                    System.@out.Println("[" + Thread.CurrentThread().GetName() + "]: launch reopen thread");
                }

                int iterations = 0;
                while (++iterations < maxIterations)
                {
                    Thread.Sleep(TestUtil.NextInt(Random(), 1, 100));
                    this.pclass.writer.Commit();
                    Thread.Sleep(TestUtil.NextInt(Random(), 1, 5));
                    bool block = Random().NextBoolean();
                    if (block)
                    {
                        this.pclass.mgr.MaybeRefreshBlocking();
                        this.pclass.lifetimeMGR.Prune(this.pclass.pruner);
                    }
                    else if (this.pclass.mgr.MaybeRefresh())
                    {
                        this.pclass.lifetimeMGR.Prune(this.pclass.pruner);
                    }
                }
            }
            catch (Exception t)
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: reopen thread hit exc");
                    t.PrintStackTrace(System.@out);
                }

                this.pclass.failed.Set(true);
                throw new Exception(t);
            }
        }

        private readonly TestSearcherManager pclass;
        private readonly int maxIterations;
        public AnonymousThreadWrapper(TestSearcherManager pclass, int maxIterations)
        {
            this.pclass = pclass;
            this.maxIterations = maxIterations;
        }
    }

    protected override IndexSearcher GetCurrentSearcher()
    {
        if (Random().NextInt(10) == 7)
        {
            // NOTE: not best practice to call maybeRefresh
            // synchronous to your search threads, but still we
            // test as apps will presumably do this for
            // simplicity:
            if (mgr.MaybeRefresh())
            {
                lifetimeMGR.Prune(pruner);
            }
        }

        IndexSearcher s = null;
        lock (pastSearchers)
        {
            while (pastSearchers.Count != 0 && Random().NextDouble() < 0.25)
            {
                // 1/4 of the time pull an old searcher, ie, simulate
                // a user doing a follow-on action on a previous
                // search (drilling down/up, clicking next/prev page,
                // etc.)
                long token = pastSearchers[Random().NextInt(pastSearchers.Count)];
                s = lifetimeMGR.Acquire(token);
                if (s == null)
                {
                    // Searcher was pruned
                    pastSearchers.Remove(token);
                }
                else
                {
                    break;
                }
            }
        }

        if (s == null)
        {
            s = mgr.Acquire();
            if (s.GetIndexReader().NumDocs() != 0)
            {
                long token = lifetimeMGR.Record(s);
                lock (pastSearchers)
                {
                    if (!pastSearchers.Contains(token))
                    {
                        pastSearchers.Add(token);
                    }
                }
            }
        }

        return s;
    }

    protected override void ReleaseSearcher(IndexSearcher s)
    {
        s.GetIndexReader().DecRef();
    }

    protected override void DoClose()
    {
        AssertTrue(warmCalled);
        if (VERBOSE)
        {
            System.@out.Println("TEST: now close SearcherManager");
        }

        mgr.Dispose();
        lifetimeMGR.Dispose();
    }

    public virtual void TestIntermediateClose()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // Test can deadlock if we use SMS:
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new ConcurrentMergeScheduler()));
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        CountDownLatch awaitEnterWarm = new CountDownLatch(1);
        CountDownLatch awaitClose = new CountDownLatch(1);
        AtomicBoolean triedReopen = new AtomicBoolean(false);
        ExecutorService es = Random().NextBoolean() ? null : Executors.NewCachedThreadPool(new NamedThreadFactory("testIntermediateClose"));
        SearcherFactory factory = new AnonymousSearcherFactory1(triedReopen, awaitEnterWarm, awaitClose, es);
        SearcherManager searcherManager = Random().NextBoolean() ? new SearcherManager(dir, factory) : new SearcherManager(writer, Random().NextBoolean(), false, factory);
        if (VERBOSE)
        {
            System.@out.Println("sm created");
        }

        IndexSearcher searcher = searcherManager.Acquire();
        try
        {
            AssertEquals(1, searcher.GetIndexReader().NumDocs());
        }
        finally
        {
            searcherManager.Release(searcher);
        }

        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        AtomicBoolean success = new AtomicBoolean(false);
        Exception[] exc = new Exception[1];
        ThreadWrapper thread = new ThreadWrapper(new AnonymousRunnable());
        thread.Start();
        if (VERBOSE)
        {
            System.@out.Println("THREAD started");
        }

        awaitEnterWarm.Await();
        if (VERBOSE)
        {
            System.@out.Println("NOW call close");
        }

        searcherManager.Dispose();
        awaitClose.CountDown();
        thread.Join();
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            searcherManager.Acquire();
        }));
        AssertFalse(success.Get());
        AssertTrue(triedReopen.Get());
        AssertNull("" + exc[0], exc[0]);
        writer.Dispose();
        dir.Dispose();
        if (es != null)
        {
            es.Shutdown();
            es.AwaitTermination(1, TimeUnit.SECONDS);
        }
    }

    private sealed class AnonymousSearcherFactory1 : SearcherFactory
    {
        public override IndexSearcher NewSearcher(IndexReader r, IndexReader previous)
        {
            try
            {
                if (triedReopen.Get())
                {
                    awaitEnterWarm.CountDown();
                    awaitClose.Await();
                }
            }
            catch (InterruptedException e)
            {
            }

            return new IndexSearcher(r, es);
        }

        private readonly AtomicBoolean triedReopen;
        private readonly CountDownLatch awaitEnterWarm;
        private readonly CountDownLatch awaitClose;
        private readonly ExecutorService es;
        public AnonymousSearcherFactory1(AtomicBoolean triedReopen, CountDownLatch awaitEnterWarm, CountDownLatch awaitClose, ExecutorService es)
        {
            this.triedReopen = triedReopen;
            this.awaitEnterWarm = awaitEnterWarm;
            this.awaitClose = awaitClose;
            this.es = es;
        }
    }

    private sealed class AnonymousRunnable : Runnable
    {
        public void Run()
        {
            try
            {
                triedReopen.Set(true);
                if (VERBOSE)
                {
                    System.@out.Println("NOW call maybeRefresh");
                }

                searcherManager.MaybeRefresh();
                success.Set(true);
            }
            catch (ObjectDisposedException e)
            {
            }
            catch (Exception e)
            {
                if (VERBOSE)
                {
                    System.@out.Println("FAIL: unexpected exc");
                    e.PrintStackTrace(System.@out);
                }

                exc[0] = e;
                // use success as the barrier here to make sure we see the write
                success.Set(false);
            }
        }
    }

    public virtual void TestCloseTwice()
    {
        // test that we can close SM twice (per Closeable's contract).
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null)).Dispose();
        SearcherManager sm = new SearcherManager(dir, null);
        sm.Dispose();
        sm.Dispose();
        dir.Dispose();
    }

    public virtual void TestReferenceDecrementIllegally()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new ConcurrentMergeScheduler()));
        SearcherManager sm = new SearcherManager(writer, false, false, new SearcherFactory());
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        sm.MaybeRefreshBlocking();
        IndexSearcher acquire = sm.Acquire();
        IndexSearcher acquire2 = sm.Acquire();
        sm.Release(acquire);
        sm.Release(acquire2);
        acquire = sm.Acquire();
        acquire.GetIndexReader().DecRef();
        sm.Release(acquire);
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            sm.Acquire();
        }));
        // sm.close(); -- already closed
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestEnsureOpen()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null)).Dispose();
        SearcherManager sm = new SearcherManager(dir, null);
        IndexSearcher s = sm.Acquire();
        sm.Dispose();
        // this should succeed;
        sm.Release(s);
        // this should fail
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            sm.Acquire();
        }));
        // this should fail
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            sm.MaybeRefresh();
        }));
        dir.Dispose();
    }

    public virtual void TestListenerCalled()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        AtomicBoolean afterRefreshCalled = new AtomicBoolean(false);
        SearcherManager sm = new SearcherManager(iw, false, false, new SearcherFactory());
        sm.AddListener(new AnonymousRefreshListener());
        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        iw.Commit();
        AssertFalse(afterRefreshCalled.Get());
        sm.MaybeRefreshBlocking();
        AssertTrue(afterRefreshCalled.Get());
        sm.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousRefreshListener : ReferenceManager.RefreshListener
    {
        public void BeforeRefresh()
        {
        }

        public void AfterRefresh(bool didRefresh)
        {
            if (didRefresh)
            {
                afterRefreshCalled.Set(true);
            }
        }
    }

    public virtual void TestEvilSearcherFactory()
    {
        Random random = Random();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(random, dir);
        w.Commit();
        IndexReader other = DirectoryReader.Open(dir);
        SearcherFactory theEvilOne = new AnonymousSearcherFactory2(other);
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            new SearcherManager(dir, theEvilOne);
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            new SearcherManager(w.w, random.NextBoolean(), false, theEvilOne);
        }));
        w.Dispose();
        other.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousSearcherFactory2 : SearcherFactory
    {
        public override IndexSearcher NewSearcher(IndexReader ignored, IndexReader previous)
        {
            return LuceneTestCase.NewSearcher(other);
        }

        private readonly IndexReader other;
        public AnonymousSearcherFactory2(IndexReader other)
        {
            this.other = other;
        }
    }

    public virtual void TestMaybeRefreshBlockingLock()
    {
        // make sure that maybeRefreshBlocking releases the lock, otherwise other
        // threads cannot obtain it.
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.Dispose();
        SearcherManager sm = new SearcherManager(dir, null);
        ThreadWrapper t = new AnonymousThreadWrapper1(sm);
        t.Start();
        t.Join();
        // if maybeRefreshBlocking didn't release the lock, this will fail.
        AssertTrue("failde to obtain the refreshLock!", sm.MaybeRefresh());
        sm.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                // this used to not release the lock, preventing other threads from obtaining it.
                sm.MaybeRefreshBlocking();
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly SearcherManager sm;
        public AnonymousThreadWrapper1(SearcherManager sm)
        {
            this.sm = sm;
        }
    }

    private class MyFilterLeafReader : FilterLeafReader
    {
        public MyFilterLeafReader(LeafReader @in) : base(@in)
        {
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }
    }

    private class MyFilterDirectoryReader : FilterDirectoryReader
    {
        public MyFilterDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper())
        {
        }

        private sealed class AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper : FilterDirectoryReader.SubReaderWrapper
        {
            public override LeafReader Wrap(LeafReader reader)
            {
                FilterLeafReader wrapped = new MyFilterLeafReader(reader);
                AssertEquals(reader, wrapped.GetDelegate());
                return wrapped;
            }
        }

        protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
        {
            return new MyFilterDirectoryReader(@in);
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }
    }

    // LUCENE-6087
    public virtual void TestCustomDirectoryReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Index.DirectoryReader nrtReader = w.GetReader();
        FilterDirectoryReader reader = new MyFilterDirectoryReader(nrtReader);
        AssertEquals(nrtReader, reader.GetDelegate());
        AssertEquals(FilterDirectoryReader.Unwrap(nrtReader), FilterDirectoryReader.Unwrap(reader));
        SearcherManager mgr = new SearcherManager(reader, null);
        for (int i = 0; i < 10; i++)
        {
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            mgr.MaybeRefresh();
            IndexSearcher s = mgr.Acquire();
            try
            {
                AssertTrue(s.GetIndexReader() is MyFilterDirectoryReader);
                foreach (LeafReaderContext ctx in s.GetIndexReader().Leaves())
                {
                    AssertTrue(ctx.Reader() is MyFilterLeafReader);
                }
            }
            finally
            {
                mgr.Release(s);
            }
        }

        mgr.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestPreviousReaderIsPassed()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        MySearcherFactory factory = new MySearcherFactory();
        SearcherManager sm = new SearcherManager(w, Random().NextBoolean(), false, factory);
        AssertEquals(1, factory.called);
        AssertNull(factory.lastPreviousReader);
        AssertNotNull(factory.lastReader);
        IndexSearcher acquire = sm.Acquire();
        AssertSame(factory.lastReader, acquire.GetIndexReader());
        sm.Release(acquire);
        IndexReader lastReader = factory.lastReader;
        // refresh
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        AssertTrue(sm.MaybeRefresh());
        acquire = sm.Acquire();
        AssertSame(factory.lastReader, acquire.GetIndexReader());
        sm.Release(acquire);
        AssertNotNull(factory.lastPreviousReader);
        AssertSame(lastReader, factory.lastPreviousReader);
        AssertNotSame(factory.lastReader, lastReader);
        AssertEquals(2, factory.called);
        w.Dispose();
        sm.Dispose();
        dir.Dispose();
    }

    internal class MySearcherFactory : SearcherFactory
    {
        internal IndexReader lastReader = null;
        internal IndexReader lastPreviousReader = null;
        internal int called = 0;
        public override IndexSearcher NewSearcher(IndexReader reader, IndexReader previousReader)
        {
            called++;
            lastReader = reader;
            lastPreviousReader = previousReader;
            return base.NewSearcher(reader, previousReader);
        }
    }

    public virtual void TestConcurrentIndexCloseSearchAndRefresh()
    {
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir());
        AtomicReference<Org.Apache.Lucene.Index.IndexWriter> writerRef = new AtomicReference();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(IndexWriter.MAX_TERM_LENGTH);
        writerRef.Set(new Org.Apache.Lucene.Index.IndexWriter(dir, EnsureSaneIWCOnNightly(NewIndexWriterConfig(analyzer))));
        AtomicReference<SearcherManager> mgrRef = new AtomicReference();
        mgrRef.Set(new SearcherManager(writerRef.Get(), null));
        AtomicBoolean stop = new AtomicBoolean();
        ThreadWrapper indexThread = new AnonymousThreadWrapper2(this, writerRef, analyzer, stop);
        ThreadWrapper searchThread = new AnonymousThreadWrapper3(stop, mgrRef);
        ThreadWrapper refreshThread = new AnonymousThreadWrapper4(stop, mgrRef);
        ThreadWrapper closeThread = new AnonymousThreadWrapper5(stop, mgrRef, writerRef);
        indexThread.Start();
        searchThread.Start();
        refreshThread.Start();
        closeThread.Start();
        indexThread.Join();
        searchThread.Join();
        refreshThread.Join();
        closeThread.Join();
        mgrRef.Get().Dispose();
        writerRef.Get().Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper2 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                int numDocs = TEST_NIGHTLY ? AtLeast(20000) : AtLeast(200);
                for (int i = 0; i < numDocs; i++)
                {
                    Org.Apache.Lucene.Index.IndexWriter w = writerRef.Get();
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(NewTextField("field", TestUtil.RandomAnalysisString(Random(), 256, false), Field.Store.YES));
                    w.AddDocument(doc);
                    if (Random().NextInt(1000) == 17)
                    {
                        if (Random().NextBoolean())
                        {
                            w.Dispose();
                        }
                        else
                        {
                            w.Rollback();
                        }

                        writerRef.Set(new Org.Apache.Lucene.Index.IndexWriter(this.pclass.dir, EnsureSaneIWCOnNightly(NewIndexWriterConfig(analyzer))));
                    }
                }

                if (VERBOSE)
                {
                    System.@out.Println("TEST: index count=" + writerRef.Get().GetDocStats().maxDoc);
                }
            }
            catch (System.IO.IOException ioe)
            {
                throw new Exception(ioe);
            }
            finally
            {
                stop.Set(true);
            }
        }

        private readonly TestSearcherManager pclass;
        private readonly AtomicReference<Org.Apache.Lucene.Index.IndexWriter> writerRef;
        private readonly MockAnalyzer analyzer;
        private readonly AtomicBoolean stop;
        public AnonymousThreadWrapper2(TestSearcherManager pclass, AtomicReference<Org.Apache.Lucene.Index.IndexWriter> writerRef, MockAnalyzer analyzer, AtomicBoolean stop)
        {
            this.pclass = pclass;
            this.writerRef = writerRef;
            this.analyzer = analyzer;
            this.stop = stop;
        }
    }

    private sealed class AnonymousThreadWrapper3 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                long totCount = 0;
                while (stop.Get() == false)
                {
                    SearcherManager mgr = mgrRef.Get();
                    if (mgr != null)
                    {
                        IndexSearcher searcher;
                        try
                        {
                            searcher = mgr.Acquire();
                        }
                        catch (ObjectDisposedException ace)
                        {
                            // ok
                            continue;
                        }

                        totCount += searcher.GetIndexReader().MaxDoc();
                        mgr.Release(searcher);
                    }
                }

                if (VERBOSE)
                {
                    System.@out.Println("TEST: search totCount=" + totCount);
                }
            }
            catch (System.IO.IOException ioe)
            {
                throw new Exception(ioe);
            }
        }

        private readonly AtomicBoolean stop;
        private readonly AtomicReference<SearcherManager> mgrRef;
        public AnonymousThreadWrapper3(AtomicBoolean stop, AtomicReference<SearcherManager> mgrRef)
        {
            this.stop = stop;
            this.mgrRef = mgrRef;
        }
    }

    private sealed class AnonymousThreadWrapper4 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                int refreshCount = 0;
                int aceCount = 0;
                while (stop.Get() == false)
                {
                    SearcherManager mgr = mgrRef.Get();
                    if (mgr != null)
                    {
                        refreshCount++;
                        try
                        {
                            mgr.MaybeRefreshBlocking();
                        }
                        catch (ObjectDisposedException ace)
                        {
                            // ok
                            aceCount++;
                            continue;
                        }
                    }
                }

                if (VERBOSE)
                {
                    System.@out.Println("TEST: refresh count=" + refreshCount + " aceCount=" + aceCount);
                }
            }
            catch (System.IO.IOException ioe)
            {
                throw new Exception(ioe);
            }
        }

        private readonly AtomicBoolean stop;
        private readonly AtomicReference<SearcherManager> mgrRef;
        public AnonymousThreadWrapper4(AtomicBoolean stop, AtomicReference<SearcherManager> mgrRef)
        {
            this.stop = stop;
            this.mgrRef = mgrRef;
        }
    }

    private sealed class AnonymousThreadWrapper5 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                int closeCount = 0;
                int aceCount = 0;
                while (stop.Get() == false)
                {
                    SearcherManager mgr = mgrRef.Get();
                    if (!(mgr != null))
                        Debug.Fail("mgr!=null");
                    mgr.Dispose();
                    closeCount++;
                    while (stop.Get() == false)
                    {
                        try
                        {
                            mgrRef.Set(new SearcherManager(writerRef.Get(), null));
                            break;
                        }
                        catch (ObjectDisposedException ace)
                        {
                            // ok
                            aceCount++;
                        }
                    }
                }

                if (VERBOSE)
                {
                    System.@out.Println("TEST: close count=" + closeCount + " aceCount=" + aceCount);
                }
            }
            catch (System.IO.IOException ioe)
            {
                throw new Exception(ioe);
            }
        }

        private readonly AtomicBoolean stop;
        private readonly AtomicReference<SearcherManager> mgrRef;
        private readonly AtomicReference<Org.Apache.Lucene.Index.IndexWriter> writerRef;
        public AnonymousThreadWrapper5(AtomicBoolean stop, AtomicReference<SearcherManager> mgrRef, AtomicReference<Org.Apache.Lucene.Index.IndexWriter> writerRef)
        {
            this.stop = stop;
            this.mgrRef = mgrRef;
            this.writerRef = writerRef;
        }
    }
}