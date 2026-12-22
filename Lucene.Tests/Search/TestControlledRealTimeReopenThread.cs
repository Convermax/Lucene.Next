using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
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

namespace Lucene.Search;
[SuppressCodecs("SimpleText", "Direct")]
public class TestControlledRealTimeReopenThread : ThreadedIndexingAndSearchingTestCase
{
    // Not guaranteed to reflect deletes:
    private SearcherManager nrtNoDeletes;
    // Is guaranteed to reflect deletes:
    private SearcherManager nrtDeletes;
    private Lucene.Index.IndexWriter genWriter;
    private ControlledRealTimeReopenThread<IndexSearcher> nrtDeletesThread;
    private ControlledRealTimeReopenThread<IndexSearcher> nrtNoDeletesThread;
    private readonly ThreadLocal<long> lastGens = new ThreadLocal<long>();
    private bool warmCalled;
    public virtual void DoTestControlledRealTimeReopenThread()
    {
        RunTest("TestControlledRealTimeReopenThread");
    }

    protected override IndexSearcher GetFinalSearcher()
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: finalSearcher maxGen=" + maxGen);
        }

        nrtDeletesThread.WaitForGeneration(maxGen);
        return nrtDeletes.Acquire();
    }

    protected override Lucene.Store.Directory GetDirectory(Lucene.Store.Directory @in)
    {
        // Randomly swap in NRTCachingDir
        if (Random().NextBoolean())
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: wrap NRTCachingDir");
            }

            return new NRTCachingDirectory(@in, 5.0, 60.0);
        }
        else
        {
            return @in;
        }
    }

    protected override void UpdateDocuments(Term id, IReadOnlyList<IEnumerable<IndexableField>> docs)
    {
        long gen = genWriter.UpdateDocuments(id, docs);
        // Randomly verify the update "took":
        if (Random().NextInt(20) == 2)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": nrt: verify updateDocuments " + id + " gen=" + gen);
            }

            nrtDeletesThread.WaitForGeneration(gen);
            AssertTrue(gen <= nrtDeletesThread.GetSearchingGen());
            IndexSearcher s = nrtDeletes.Acquire();
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": nrt: got deletes searcher=" + s);
            }

            try
            {
                AssertEquals("generation: " + gen, docs.Count, s.Search(new TermQuery(id), 10).totalHits.value);
            }
            finally
            {
                nrtDeletes.Release(s);
            }
        }

        lastGens.Set(gen);
    }

    protected override void AddDocuments(Term id, IReadOnlyList<IEnumerable<IndexableField>> docs)
    {
        long gen = genWriter.AddDocuments(docs);
        // Randomly verify the add "took":
        if (Random().NextInt(20) == 2)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": nrt: verify addDocuments " + id + " gen=" + gen);
            }

            nrtNoDeletesThread.WaitForGeneration(gen);
            AssertTrue(gen <= nrtNoDeletesThread.GetSearchingGen());
            IndexSearcher s = nrtNoDeletes.Acquire();
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": nrt: got noDeletes searcher=" + s);
            }

            try
            {
                AssertEquals("generation: " + gen, docs.Count, s.Search(new TermQuery(id), 10).totalHits.value);
            }
            finally
            {
                nrtNoDeletes.Release(s);
            }
        }

        lastGens.Set(gen);
    }

    protected override void AddDocument(Term id, IEnumerable<IndexableField> doc)
    {
        long gen = genWriter.AddDocument(doc);
        // Randomly verify the add "took":
        if (Random().NextInt(20) == 2)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": nrt: verify addDocument " + id + " gen=" + gen);
            }

            nrtNoDeletesThread.WaitForGeneration(gen);
            AssertTrue(gen <= nrtNoDeletesThread.GetSearchingGen());
            IndexSearcher s = nrtNoDeletes.Acquire();
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": nrt: got noDeletes searcher=" + s);
            }

            try
            {
                AssertEquals("generation: " + gen, 1, s.Search(new TermQuery(id), 10).totalHits.value);
            }
            finally
            {
                nrtNoDeletes.Release(s);
            }
        }

        lastGens.Set(gen);
    }

    protected override void UpdateDocument(Term id, IEnumerable<IndexableField> doc)
    {
        long gen = genWriter.UpdateDocument(id, doc);
        // Randomly verify the update "took":
        if (Random().NextInt(20) == 2)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": nrt: verify updateDocument " + id + " gen=" + gen);
            }

            nrtDeletesThread.WaitForGeneration(gen);
            AssertTrue(gen <= nrtDeletesThread.GetSearchingGen());
            IndexSearcher s = nrtDeletes.Acquire();
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": nrt: got deletes searcher=" + s);
            }

            try
            {
                AssertEquals("generation: " + gen, 1, s.Search(new TermQuery(id), 10).totalHits.value);
            }
            finally
            {
                nrtDeletes.Release(s);
            }
        }

        lastGens.Set(gen);
    }

    protected override void DeleteDocuments(Term id)
    {
        long gen = genWriter.DeleteDocuments(id);
        // randomly verify the delete "took":
        if (Random().NextInt(20) == 7)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": nrt: verify deleteDocuments " + id + " gen=" + gen);
            }

            nrtDeletesThread.WaitForGeneration(gen);
            AssertTrue(gen <= nrtDeletesThread.GetSearchingGen());
            IndexSearcher s = nrtDeletes.Acquire();
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": nrt: got deletes searcher=" + s);
            }

            try
            {
                AssertEquals(0, s.Search(new TermQuery(id), 10).totalHits.value);
            }
            finally
            {
                nrtDeletes.Release(s);
            }
        }

        lastGens.Set(gen);
    }

    protected override void DoAfterWriter(ExecutorService es)
    {
        Duration minReopenSec = Duration.OfMillis((long)((1 + 5 * Random().NextDouble())));
        Duration maxReopenSec = Duration.OfMillis((long)((minReopenSec.ToMillis() * (100 + 10 * Random().NextDouble()))));
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: make SearcherManager maxReopenSec=" + maxReopenSec + " minReopenSec=" + minReopenSec);
        }

        genWriter = writer;
        SearcherFactory sf = new AnonymousSearcherFactory(this, es);
        nrtNoDeletes = new SearcherManager(writer, false, false, sf);
        nrtDeletes = new SearcherManager(writer, sf);
        nrtDeletesThread = new ControlledRealTimeReopenThread<IndexSearcher>(genWriter, nrtDeletes, maxReopenSec, minReopenSec);
        nrtDeletesThread.SetName("NRTDeletes Reopen Thread");
        nrtDeletesThread.SetPriority((ThreadPriority)Math.Min(((int)Thread.CurrentThread.Priority) + 2, (int)ThreadPriority.Highest));
        nrtDeletesThread.SetDaemon(true);
        nrtDeletesThread.Start();
        nrtNoDeletesThread = new ControlledRealTimeReopenThread<IndexSearcher>(genWriter, nrtNoDeletes, maxReopenSec, minReopenSec);
        nrtNoDeletesThread.SetName("NRTNoDeletes Reopen Thread");
        nrtNoDeletesThread.SetPriority((ThreadPriority)Math.Min(((int)Thread.CurrentThread.Priority + 2), (int)ThreadPriority.Highest));
        nrtNoDeletesThread.SetDaemon(true);
        nrtNoDeletesThread.Start();
    }

    private sealed class AnonymousSearcherFactory : SearcherFactory
    {
        public override IndexSearcher NewSearcher(IndexReader r, IndexReader previous)
        {
            this.pclass.warmCalled = true;
            IndexSearcher s = new IndexSearcher(r, es);
            s.Search(new TermQuery(new Term("body", "united")), 10);
            return s;
        }

        private readonly ExecutorService es;
        private readonly TestControlledRealTimeReopenThread pclass;
        public AnonymousSearcherFactory(TestControlledRealTimeReopenThread pclass, ExecutorService es)
        {
            this.pclass = pclass;
            this.es = es;
        }
    }

    protected override void DoAfterIndexingThreadDone()
    {
        long gen = lastGens.Value;
        if (gen != null)
        {
            AddMaxGen(gen);
        }
    }

    private long maxGen = -1;
    private void AddMaxGen(long gen)
    {
        lock (this)
        {
            maxGen = Math.Max(gen, maxGen);
        }
    }

    protected override void DoSearching(ExecutorService es, int maxIterations)
    {
        RunSearchThreads(maxIterations);
    }

    protected override IndexSearcher GetCurrentSearcher()
    {
        // Test doesn't assert deletions until the end, so we
        // can randomize whether dels must be applied
        SearcherManager nrt;
        if (Random().NextBoolean())
        {
            nrt = nrtDeletes;
        }
        else
        {
            nrt = nrtNoDeletes;
        }

        return nrt.Acquire();
    }

    protected override void ReleaseSearcher(IndexSearcher s)
    {
        // NOTE: a bit iffy... technically you should release
        // against the same SearcherManager you acquired from... but
        // both impls just decRef the underlying reader so we
        // can get away w/ cheating:
        nrtNoDeletes.Release(s);
    }

    protected override void DoClose()
    {
        AssertTrue(warmCalled);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: now close SearcherManagers");
        }

        nrtDeletesThread.Dispose();
        nrtDeletes.Dispose();
        nrtNoDeletesThread.Dispose();
        nrtNoDeletes.Dispose();
    }

    /*
     * LUCENE-3528 - NRTManager hangs in certain situations
     */
    public virtual void TestThreadStarvationNoDeleteNRTReader()
    {
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Store.Directory d = NewDirectory();
        CountDownLatch latch = new CountDownLatch(1);
        CountDownLatch signal = new CountDownLatch(1);
        LatchedIndexWriter writer = new LatchedIndexWriter(d, conf, latch, signal);
        SearcherManager manager = new SearcherManager(writer, false, false, null);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("test", "test", Field.Store.YES));
        writer.AddDocument(doc);
        manager.MaybeRefresh();
        ThreadWrapper t = new AnonymousThreadWrapper(this, signal, manager, latch);
        t.Start();
        // wait in addDocument to let some reopens go through
        writer.waitAfterUpdate = true;
        long lastGen = writer.UpdateDocument(new Term("foo", "bar"), doc); // once this returns the doc is already reflected in the last reopen
        // We now eagerly resolve deletes so the manager should see it after update:
        AssertTrue(manager.IsSearcherCurrent());
        IndexSearcher searcher = manager.Acquire();
        try
        {
            AssertEquals(2, searcher.GetIndexReader().NumDocs());
        }
        finally
        {
            manager.Release(searcher);
        }

        ControlledRealTimeReopenThread<IndexSearcher> thread = new ControlledRealTimeReopenThread<IndexSearcher>(writer, manager, Duration.OfMillis(1), Duration.OfMillis(1));
        // start reopening
        thread.Start();
        if (VERBOSE)
        {
            DummySystem.@out.Println("waiting now for generation " + lastGen);
        }

        AtomicBoolean finished = new AtomicBoolean(false);
        ThreadWrapper waiter = new AnonymousThreadWrapper1(thread, lastGen, finished);
        waiter.Start();
        manager.MaybeRefresh();
        waiter.Join(1000);
        if (!finished.Get())
        {
            waiter.Interrupt();
            Fail("thread deadlocked on waitForGeneration");
        }

        thread.Dispose();
        thread.Join();
        writer.Dispose();
        IOUtils.Dispose(manager, d);
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                signal.Await();
                manager.MaybeRefresh();
                this.pclass.writer.DeleteDocuments(new TermQuery(new Term("foo", "barista")));
                // kick off another reopen so we inc. the internal gen
                manager.MaybeRefresh();
            }
            catch (Exception e)
            {
                e.PrintStackTrace();
            }
            finally
            {
                // let the add below finish
                latch.CountDown();
            }
        }

        private readonly TestControlledRealTimeReopenThread pclass;
        private readonly CountDownLatch signal;
        private readonly SearcherManager manager;
        private readonly CountDownLatch latch;
        public AnonymousThreadWrapper(TestControlledRealTimeReopenThread pclass, CountDownLatch signal, SearcherManager manager, CountDownLatch latch)
        {
            this.pclass = pclass;
            this.signal = signal;
            this.manager = manager;
            this.latch = latch;
        }
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                thread.WaitForGeneration(lastGen);
            }
            catch (System.Threading.ThreadInterruptedException ie)
            {
                Thread.CurrentThread.Interrupt();
                throw new Exception(nameof(System.Threading.ThreadInterruptedException), ie);
            }

            finished.Set(true);
        }

        private readonly ControlledRealTimeReopenThread<IndexSearcher> thread;
        private readonly long lastGen;
        private readonly AtomicBoolean finished;
        public AnonymousThreadWrapper1(ControlledRealTimeReopenThread<IndexSearcher> thread, long lastGen, AtomicBoolean finished)
        {
            this.thread = thread;
            this.lastGen = lastGen;
            this.finished = finished;
        }
    }

    public class LatchedIndexWriter : Lucene.Index.IndexWriter
    {
        private CountDownLatch latch;
        internal bool waitAfterUpdate = false;
        private CountDownLatch signal;
        public LatchedIndexWriter(Lucene.Store.Directory d, Lucene.Index.IndexWriterConfig conf, CountDownLatch latch, CountDownLatch signal) : base(d, conf)
        {
            this.latch = latch;
            this.signal = signal;
        }

        public override long UpdateDocument(Term term, IEnumerable<IndexableField> doc)
        {
            long result = base.UpdateDocument(term, doc);
            try
            {
                if (waitAfterUpdate)
                {
                    signal.CountDown();
                    latch.Await();
                }
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new Util.ThreadInterruptedException(e);
            }

            return result;
        }
    }

    public virtual void TestEvilSearcherFactory()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.Commit();
        IndexReader other = DirectoryReader.Open(dir);
        SearcherFactory theEvilOne = new AnonymousSearcherFactory1(other);
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            new SearcherManager(w.w, false, false, theEvilOne);
        }));
        w.Dispose();
        other.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousSearcherFactory1 : SearcherFactory
    {
        public override IndexSearcher NewSearcher(IndexReader ignored, IndexReader previous)
        {
            return LuceneTestCase.NewSearcher(other);
        }

        private readonly IndexReader other;
        public AnonymousSearcherFactory1(IndexReader other)
        {
            this.other = other;
        }
    }

    public virtual void TestListenerCalled()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null));
        AtomicBoolean afterRefreshCalled = new AtomicBoolean(false);
        SearcherManager sm = new SearcherManager(iw, new SearcherFactory());
        sm.AddListener(new AnonymousRefreshListener(afterRefreshCalled));
        iw.AddDocument(new Lucene.Document.Document());
        iw.Commit();
        AssertFalse(afterRefreshCalled.Get());
        sm.MaybeRefreshBlocking();
        AssertTrue(afterRefreshCalled.Get());
        sm.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousRefreshListener : ReferenceManager<IndexSearcher>.RefreshListener
    {
        private AtomicBoolean afterRefreshCalled;

        public AnonymousRefreshListener(AtomicBoolean afterRefreshCalled)
        {
            this.afterRefreshCalled = afterRefreshCalled;
        }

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

    // Relies on wall clock time, so it can easily false-fail when the machine is otherwise busy:
    [AwaitsFix(bugUrl: "https://issues.apache.org/jira/browse/LUCENE-5737")]
    public virtual // LUCENE-5461
 void TestCRTReopen()
    {
        // test behaving badly
        // should be high enough
        Duration maxStale = Duration.OfSeconds(20);
        // build crap data just to store it.
        string s = "        abcdefghijklmnopqrstuvwxyz     ";
        char[] chars = s.ToCharArray();
        StringBuilder builder = new StringBuilder(2048);
        for (int i = 0; i < 2048; i++)
        {
            builder.Append(chars[Random().NextInt(chars.Length)]);
        }

        string content = builder.ToString();
        SnapshotDeletionPolicy sdp = new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
        Lucene.Store.Directory dir = new NRTCachingDirectory(NewFSDirectory(CreateTempDir("nrt")), 5, 128);
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        config.SetCommitOnClose(true);
        config.SetIndexDeletionPolicy(sdp);
        config.SetOpenMode(IndexWriterConfig.OpenMode.CREATE_OR_APPEND);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, config);
        SearcherManager sm = new SearcherManager(iw, new SearcherFactory());
        ControlledRealTimeReopenThread<IndexSearcher> controlledRealTimeReopenThread = new ControlledRealTimeReopenThread<IndexSearcher>(iw, sm, maxStale, Duration.OfSeconds(0));
        controlledRealTimeReopenThread.SetDaemon(true);
        controlledRealTimeReopenThread.Start();
        IList<ThreadWrapper> commitThreads = new List<ThreadWrapper>();
        for (int i = 0; i < 500; i++)
        {
            if (i > 0 && i % 50 == 0)
            {
                ThreadWrapper commitThread = new ThreadWrapper(new AnonymousRunnable(this, sdp, iw).Run);
                commitThread.Start();
                commitThreads.Add(commitThread);
            }

            Lucene.Document.Document d = new Lucene.Document.Document();
            d.Add(new TextField("count", i + "", Field.Store.NO));
            d.Add(new TextField("content", content, Field.Store.YES));
            long start = DummySystem.NanoTime();
            long l = iw.AddDocument(d);
            controlledRealTimeReopenThread.WaitForGeneration(l);
            long wait = DummySystem.NanoTime() - start;
            AssertTrue("waited too long for generation " + wait, wait < (maxStale.ToNanos()));
            IndexSearcher searcher = sm.Acquire();
            TopDocs td = searcher.Search(new TermQuery(new Term("count", i + "")), 10);
            sm.Release(searcher);
            AssertEquals(1, td.totalHits.value);
        }

        foreach (ThreadWrapper commitThread in commitThreads)
        {
            commitThread.Join();
        }

        controlledRealTimeReopenThread.Dispose();
        sm.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousRunnable/* : Runnable*/
    {
        public void Run()
        {
            try
            {
                iw.Commit();
                IndexCommit ic = sdp.Snapshot();
                foreach (string name in ic.GetFileNames())
                {
                    // distribute, and backup
                    // System.out.println(names);
                    AssertTrue(SlowFileExists(this.pclass.dir, name));
                }
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }
        private readonly TestControlledRealTimeReopenThread pclass;
        private SnapshotDeletionPolicy sdp;
        private IndexWriter iw;

        public AnonymousRunnable(TestControlledRealTimeReopenThread pclass, SnapshotDeletionPolicy sdp, IndexWriter iw)
        {
            this.pclass = pclass;
            this.sdp = sdp;
            this.iw = iw;
        }
    }

    public virtual void TestDeleteAll()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        SearcherManager mgr = new SearcherManager(w, new SearcherFactory());
        nrtDeletesThread = new ControlledRealTimeReopenThread<IndexSearcher>(w, mgr, Duration.OfMillis(10), Duration.OfMillis(1));
        nrtDeletesThread.SetName("NRTDeletes Reopen Thread");
        nrtDeletesThread.SetDaemon(true);
        nrtDeletesThread.Start();
        w.AddDocument(new Lucene.Document.Document());
        long gen2 = w.DeleteAll();
        nrtDeletesThread.WaitForGeneration(gen2);
        IOUtils.Dispose(nrtDeletesThread, nrtDeletes, w, dir);
    }
}