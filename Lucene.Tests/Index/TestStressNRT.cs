using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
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

namespace Lucene.Index;
public class TestStressNRT : LuceneTestCase
{
    internal volatile Lucene.Index.DirectoryReader reader;
    internal readonly ConcurrentDictionary<int, long> model = new ConcurrentDictionary<int, long>();
    internal Dictionary<int, long> committedModel = new Dictionary<int, long>();
    internal long snapshotCount;
    internal long committedModelClock;
    internal volatile int lastId;
    internal readonly string field = "val_l";
    internal object[] syncArr;
    private void InitModel(int ndocs)
    {
        snapshotCount = 0;
        committedModelClock = 0;
        lastId = 0;
        syncArr = new object[ndocs];
        for (int i = 0; i < ndocs; i++)
        {
            model.Put(i, -1L);
            syncArr[i] = new object ();
        }

        committedModel.PutAll(model);
    }

    public virtual void Test()
    {
        // update variables
        int commitPercent = Random().NextInt(20);
        // what percent of the commits are soft
        int softCommitPercent = Random().NextInt(100);
        int deletePercent = Random().NextInt(50);
        int deleteByQueryPercent = Random().NextInt(25);
        int ndocs = AtLeast(50);
        int nWriteThreads = TestUtil.NextInt(Random(), 1, TEST_NIGHTLY ? 10 : 5);
        int maxConcurrentCommits = TestUtil.NextInt(Random(), 1, TEST_NIGHTLY ? 10 : 5); // number of committers at a time... needed if we want to avoid commit errors
        // due to exceeding the max
        bool useSoftDeletes = Random().NextInt(10) < 3;
        bool tombstones = Random().NextBoolean();
        // query variables
        AtomicInt64 operations = new AtomicInt64(AtLeast(10000)); // number of query operations to perform in total
        int nReadThreads = TestUtil.NextInt(Random(), 1, TEST_NIGHTLY ? 10 : 5);
        InitModel(ndocs);
        FieldType storedOnlyType = new FieldType();
        storedOnlyType.SetStored(true);
        if (VERBOSE)
        {
            DummySystem.@out.Println("\n");
            DummySystem.@out.Println("TEST: commitPercent=" + commitPercent);
            DummySystem.@out.Println("TEST: softCommitPercent=" + softCommitPercent);
            DummySystem.@out.Println("TEST: deletePercent=" + deletePercent);
            DummySystem.@out.Println("TEST: deleteByQueryPercent=" + deleteByQueryPercent);
            DummySystem.@out.Println("TEST: ndocs=" + ndocs);
            DummySystem.@out.Println("TEST: nWriteThreads=" + nWriteThreads);
            DummySystem.@out.Println("TEST: nReadThreads=" + nReadThreads);
            DummySystem.@out.Println("TEST: maxConcurrentCommits=" + maxConcurrentCommits);
            DummySystem.@out.Println("TEST: tombstones=" + tombstones);
            DummySystem.@out.Println("TEST: operations=" + operations);
            DummySystem.@out.Println("\n");
        }

        AtomicInt32 numCommitting = new AtomicInt32();
        IList<ThreadWrapper> threads = new List<ThreadWrapper>();
        Lucene.Store.Directory dir = NewMaybeVirusCheckingDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())), useSoftDeletes);
        writer.SetDoRandomForceMergeAssert(false);
        writer.Commit();
        if (useSoftDeletes)
        {
            reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(dir), writer.w.GetConfig().GetSoftDeletesField());
        }
        else
        {
            reader = DirectoryReader.Open(dir);
        }

        for (int i = 0; i < nWriteThreads; i++)
        {
            ThreadWrapper thread = new AnonymousThreadWrapper("WRITER" + i, this, operations, commitPercent, numCommitting, maxConcurrentCommits, softCommitPercent, writer, ndocs, deletePercent, tombstones, storedOnlyType, deleteByQueryPercent);
            threads.Add(thread);
        }

        for (int i = 0; i < nReadThreads; i++)
        {
            ThreadWrapper thread = new AnonymousThreadWrapper1("READER" + i, this, operations, ndocs, tombstones);
            threads.Add(thread);
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Start();
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        writer.Dispose();
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: close reader=" + reader);
        }

        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        internal Random rand = new Random(Random().NextInt());
        public override void Run()
        {
            try
            {
                while (operations.Get() > 0)
                {
                    int oper = rand.NextInt(100);
                    if (oper < commitPercent)
                    {
                        if (numCommitting.IncrementAndGet() <= maxConcurrentCommits)
                        {
                            Dictionary<int, long> newCommittedModel;
                            long version;
                            Lucene.Index.DirectoryReader oldReader;
                            lock (this)
                            {
                                // take a snapshot
                                newCommittedModel = new Dictionary<int, long>(this.pclass.model);
                                version = this.pclass.snapshotCount++;
                                oldReader = this.pclass.reader;
                                // increment the reference since we will use this for
                                oldReader.IncRef(); // reopening
                            }

                            Lucene.Index.DirectoryReader newReader;
                            if (rand.NextInt(100) < softCommitPercent)
                            {
                                // assertU(h.commit("softCommit","true"));
                                if (Random().NextBoolean())
                                {
                                    if (VERBOSE)
                                    {
                                        DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": call writer.getReader");
                                    }

                                    newReader = writer.GetReader();
                                }
                                else
                                {
                                    if (VERBOSE)
                                    {
                                        DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": reopen reader=" + oldReader + " version=" + version);
                                    }

                                    newReader = DirectoryReader.OpenIfChanged(oldReader, writer.w);
                                }
                            }
                            else
                            {
                                // assertU(commit());
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": commit+reopen reader=" + oldReader + " version=" + version);
                                }

                                writer.Commit();
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": now reopen after commit");
                                }

                                newReader = DirectoryReader.OpenIfChanged(oldReader);
                            }

                            // Code below assumes newReader comes w/
                            // extra ref:
                            if (newReader == null)
                            {
                                oldReader.IncRef();
                                newReader = oldReader;
                            }

                            oldReader.DecRef();
                            lock (this)
                            {
                                // install the new reader if it's newest (and check the current version
                                // since another reader may have already been installed)
                                // System.out.println(Thread.currentThread().getName() + ": newVersion=" +
                                // newReader.getVersion());
                                if (Asserts.Enabled && !(newReader.GetRefCount() > 0))
                                    throw new InvalidOperationException("newReader.GetRefCount()>0");
                                if (Asserts.Enabled && !(this.pclass.reader.GetRefCount() > 0))
                                    throw new InvalidOperationException("reader.GetRefCount()>0");
                                if (newReader.GetVersion() > this.pclass.reader.GetVersion())
                                {
                                    if (VERBOSE)
                                    {
                                        DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": install new reader=" + newReader);
                                    }

                                    this.pclass.reader.DecRef();
                                    this.pclass.reader = newReader;
                                    // Silly: forces fieldInfos to be
                                    // loaded so we don't hit IOE on later
                                    // reader.toString
                                    newReader.ToString();
                                    // install this snapshot only if it's newer than the current one
                                    if (version >= this.pclass.committedModelClock)
                                    {
                                        if (VERBOSE)
                                        {
                                            DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": install new model version=" + version);
                                        }

                                        this.pclass.committedModel = newCommittedModel;
                                        this.pclass.committedModelClock = version;
                                    }
                                    else
                                    {
                                        if (VERBOSE)
                                        {
                                            DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": skip install new model version=" + version);
                                        }
                                    }
                                }
                                else
                                {
                                    // if the same reader, don't decRef.
                                    if (VERBOSE)
                                    {
                                        DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": skip install new reader=" + newReader);
                                    }

                                    newReader.DecRef();
                                }
                            }
                        }

                        numCommitting.DecrementAndGet();
                    }
                    else
                    {
                        int id = rand.NextInt(ndocs);
                        object sync = this.pclass.syncArr[id];
                        // set the lastId before we actually change it sometimes to try and
                        // uncover more race conditions between writing and reading
                        bool before = Random().NextBoolean();
                        if (before)
                        {
                            this.pclass.lastId = id;
                        }

                        // We can't concurrently update the same document and retain our invariants of
                        // increasing values
                        // since we can't guarantee what order the updates will be executed.
                        lock (sync)
                        {
                            long val = this.pclass.model[id];
                            long nextVal = Math.Abs(val) + 1;
                            if (oper < commitPercent + deletePercent)
                            {
                                // assertU("<delete><id>" + id + "</id></delete>");
                                // add tombstone first
                                if (tombstones)
                                {
                                    Lucene.Document.Document d = new Lucene.Document.Document();
                                    d.Add(NewStringField("id", "-" + Convert.ToString(id), Field.Store.YES));
                                    d.Add(NewField(this.pclass.field, Convert.ToString(nextVal), storedOnlyType));
                                    writer.UpdateDocument(new Term("id", "-" + Convert.ToString(id)), d);
                                }

                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": term delDocs id:" + id + " nextVal=" + nextVal);
                                }

                                writer.DeleteDocuments(new Term("id", Convert.ToString(id)));
                                this.pclass.model.Put(id, -nextVal);
                            }
                            else if (oper < commitPercent + deletePercent + deleteByQueryPercent)
                            {
                                // assertU("<delete><query>id:" + id + "</query></delete>");
                                // add tombstone first
                                if (tombstones)
                                {
                                    Lucene.Document.Document d = new Lucene.Document.Document();
                                    d.Add(NewStringField("id", "-" + Convert.ToString(id), Field.Store.YES));
                                    d.Add(NewField(this.pclass.field, Convert.ToString(nextVal), storedOnlyType));
                                    writer.UpdateDocument(new Term("id", "-" + Convert.ToString(id)), d);
                                }

                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": query delDocs id:" + id + " nextVal=" + nextVal);
                                }

                                writer.DeleteDocuments(new TermQuery(new Term("id", Convert.ToString(id))));
                                this.pclass.model.Put(id, -nextVal);
                            }
                            else
                            {
                                // assertU(adoc("id",Integer.toString(id), field, Long.toString(nextVal)));
                                Lucene.Document.Document d = new Lucene.Document.Document();
                                d.Add(NewStringField("id", Convert.ToString(id), Field.Store.YES));
                                d.Add(NewField(this.pclass.field, Convert.ToString(nextVal), storedOnlyType));
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": u id:" + id + " val=" + nextVal);
                                }

                                writer.UpdateDocument(new Term("id", Convert.ToString(id)), d);
                                if (tombstones)
                                {
                                    // remove tombstone after new addition (this should be optional?)
                                    writer.DeleteDocuments(new Term("id", "-" + Convert.ToString(id)));
                                }

                                this.pclass.model.Put(id, nextVal);
                            }
                        }

                        if (!before)
                        {
                            this.pclass.lastId = id;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": FAILED: unexpected exception");
                e.PrintStackTrace(DummySystem.@out);
                throw new Exception(nameof(Exception), e);
            }
        }

        private readonly TestStressNRT pclass;
        private readonly // query variables
        AtomicInt64 operations;
        private readonly // update variables
        int commitPercent;
        private readonly AtomicInt32 numCommitting;
        private readonly int maxConcurrentCommits;
        private readonly // what percent of the commits are soft
        int softCommitPercent;
        private readonly RandomIndexWriter writer;
        private readonly int ndocs;
        private readonly int deletePercent;
        private readonly bool tombstones;
        private readonly FieldType storedOnlyType;
        private readonly int deleteByQueryPercent;
        public AnonymousThreadWrapper(string arg1, TestStressNRT pclass, // query variables
        AtomicInt64 operations, // update variables
        int commitPercent, AtomicInt32 numCommitting, int maxConcurrentCommits, // what percent of the commits are soft
        int softCommitPercent, RandomIndexWriter writer, int ndocs, int deletePercent, bool tombstones, FieldType storedOnlyType, int deleteByQueryPercent) : base(arg1)
        {
            this.pclass = pclass;
            this.operations = operations;
            this.commitPercent = commitPercent;
            this.numCommitting = numCommitting;
            this.maxConcurrentCommits = maxConcurrentCommits;
            this.softCommitPercent = softCommitPercent;
            this.writer = writer;
            this.ndocs = ndocs;
            this.deletePercent = deletePercent;
            this.tombstones = tombstones;
            this.storedOnlyType = storedOnlyType;
            this.deleteByQueryPercent = deleteByQueryPercent;
        }
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        internal Random rand = new Random(Random().NextInt());
        public override void Run()
        {
            try
            {
                IndexReader lastReader = null;
                IndexSearcher lastSearcher = null;
                while (operations.DecrementAndGet() >= 0)
                {
                    // bias toward a recently changed doc
                    int id = rand.NextInt(100) < 25 ? this.pclass.lastId : rand.NextInt(ndocs);
                    long val;
                    Lucene.Index.DirectoryReader r;
                    lock (this)
                    {
                        val = this.pclass.committedModel[id];
                        r = this.pclass.reader;
                        r.IncRef();
                    }

                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: " + Thread.CurrentThread.GetName() + ": s id=" + id + " val=" + val + " r=" + r.GetVersion());
                    }

                    //  sreq = req("wt","json", "q","id:"+Integer.toString(id), "omitHeader","true");
                    IndexSearcher searcher;
                    if (r == lastReader)
                    {
                        // Just re-use lastSearcher, else
                        // newSearcher may create too many thread
                        // pools (ExecutorService):
                        searcher = lastSearcher;
                    }
                    else
                    {
                        searcher = NewSearcher(r);
                        lastReader = r;
                        lastSearcher = searcher;
                    }

                    Query q = new TermQuery(new Term("id", Convert.ToString(id)));
                    TopDocs results = searcher.Search(q, 10);
                    if (results.totalHits.value == 0 && tombstones)
                    {
                        // if we couldn't find the doc, look for its tombstone
                        q = new TermQuery(new Term("id", "-" + Convert.ToString(id)));
                        results = searcher.Search(q, 1);
                        if (results.totalHits.value == 0)
                        {
                            if (val == -1L)
                            {
                                // expected... no doc was added yet
                                r.DecRef();
                                continue;
                            }

                            Fail("No documents or tombstones found for id " + id + ", expected at least " + val + " reader=" + r);
                        }
                    }

                    if (results.totalHits.value == 0 && !tombstones)
                    {
                    }
                    else
                    {
                        // we should have found the document, or its tombstone
                        if (results.totalHits.value != 1)
                        {
                            DummySystem.@out.Println("FAIL: hits id:" + id + " val=" + val);
                            foreach (ScoreDoc sd in results.scoreDocs)
                            {
                                Lucene.Document.Document subdoc = r.StoredFields().Document(sd.doc);
                                DummySystem.@out.Println("  docID=" + sd.doc + " id:" + subdoc["id"] + " foundVal=" + subdoc[this.pclass.field]);
                            }

                            Fail("id=" + id + " reader=" + r + " totalHits=" + results.totalHits.value);
                        }

                        Lucene.Document.Document doc = searcher.StoredFields().Document(results.scoreDocs[0].doc);
                        long foundVal = long.Parse(doc[this.pclass.field]);
                        if (foundVal < Math.Abs(val))
                        {
                            Fail("foundVal=" + foundVal + " val=" + val + " id=" + id + " reader=" + r);
                        }
                    }

                    r.DecRef();
                }
            }
            catch (Exception e)
            {
                operations.Set(-1L);
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": FAILED: unexpected exception");
                e.PrintStackTrace(DummySystem.@out);
                throw new Exception(nameof(Exception), e);
            }
        }

        private readonly TestStressNRT pclass;
        private readonly // query variables
        AtomicInt64 operations;
        private readonly int ndocs;
        private readonly bool tombstones;
        public AnonymousThreadWrapper1(string arg1, TestStressNRT pclass, // query variables
        AtomicInt64 operations, int ndocs, bool tombstones) : base(arg1)
        {
            this.pclass = pclass;
            this.operations = operations;
            this.ndocs = ndocs;
            this.tombstones = tombstones;
        }
    }
}