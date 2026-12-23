using Lucene.Document;
using Lucene.Index;
using Lucene.Internal.Tests;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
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

namespace Lucene.Tests.Index;
public abstract class ThreadedIndexingAndSearchingTestCase : LuceneTestCase
{
    private static readonly IndexWriterAccess INDEX_WRITER_ACCESS = TestSecrets.GetIndexWriterAccess();
    private static readonly SegmentReaderAccess SEGMENT_READER_ACCESS = TestSecrets.GetSegmentReaderAccess();
    protected readonly AtomicBoolean failed = new AtomicBoolean();
    protected readonly AtomicInt32 addCount = new AtomicInt32();
    protected readonly AtomicInt32 delCount = new AtomicInt32();
    protected readonly AtomicInt32 packCount = new AtomicInt32();
    protected AtomicInt64 maxAdvancedSegmentCounter = new AtomicInt64(0);
    protected Lucene.Store.Directory dir;
    protected Lucene.Index.IndexWriter writer;
    private class SubDocs
    {
        public readonly string packID;
        public readonly IList<string> subIDs;
        public bool deleted;
        public SubDocs(string packID, IList<string> subIDs)
        {
            this.packID = packID;
            this.subIDs = subIDs;
        }
    }

    // Called per-search
    protected abstract IndexSearcher GetCurrentSearcher();
    protected abstract IndexSearcher GetFinalSearcher();
    protected virtual void ReleaseSearcher(IndexSearcher s)
    {
    }

    // Called once to run searching
    protected abstract void DoSearching(ExecutorService es, int maxIterations);
    protected virtual Lucene.Store.Directory GetDirectory(Lucene.Store.Directory @in)
    {
        return @in;
    }

    protected virtual void UpdateDocuments(Term id, IReadOnlyList<IEnumerable<IndexableField>> docs)
    {
        writer.UpdateDocuments(id, docs);
    }

    protected virtual void AddDocuments(Term id, IReadOnlyList<IEnumerable<IndexableField>> docs)
    {
        writer.AddDocuments(docs);
    }

    protected virtual void AddDocument(Term id, IEnumerable<IndexableField> doc)
    {
        writer.AddDocument(doc);
    }

    protected virtual void UpdateDocument(Term term, IEnumerable<IndexableField> doc)
    {
        writer.UpdateDocument(term, doc);
    }

    protected virtual void DeleteDocuments(Term term)
    {
        writer.DeleteDocuments(term);
    }

    protected virtual void DoAfterIndexingThreadDone()
    {
    }

    private ThreadWrapper[] LaunchIndexingThreads(LineFileDocs docs, int numThreads, int maxIterations, ICollection<string> delIDs, ICollection<string> delPackIDs, IList<SubDocs> allSubDocs)
    {
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        for (int thread = 0; thread < numThreads; thread++)
        {
            threads[thread] = new AnonymousThreadWrapper(this, maxIterations, docs, allSubDocs, delIDs, delPackIDs);
            threads[thread].Start();
        }

        return threads;
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        [SuppressForbidden(reason: "Thread sleep")]
        public override void Run()
        {
            // TODO: would be better if this were cross thread, so that we make sure one thread
            // deleting another added docs works:
            IList<string> toDeleteIDs = new List<string>();
            IList<SubDocs> toDeleteSubDocs = new List<SubDocs>();
            int iterations = 0;
            while (++iterations < maxIterations && !this.pclass.failed.Get())
            {
                try
                {
                    // Occasional longish pause if running
                    // nightly
                    if (LuceneTestCase.TEST_NIGHTLY && Random().NextInt(6) == 3)
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": now long sleep");
                        }

                        Thread.Sleep(TestUtil.NextInt(Random(), 50, 500));
                    }

                    // Rate limit ingest rate:
                    if (Random().NextInt(7) == 5)
                    {
                        Thread.Sleep(TestUtil.NextInt(Random(), 1, 10));
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": done sleep");
                        }
                    }

                    Lucene.Document.Document doc = docs.NextDoc();
                    if (doc == null)
                    {
                        break;
                    }

                    // Maybe add randomly named field
                    string addedField;
                    if (Random().NextBoolean())
                    {
                        addedField = "extra" + Random().NextInt(40);
                        doc.Add(NewTextField(addedField, "a random field", Field.Store.YES));
                    }
                    else
                    {
                        addedField = null;
                    }

                    // Maybe advance segment counter. Run with a relatively low probability to avoid
                    // testing slowdowns caused by synchronous operations.
                    if (Random().NextInt(7) == 5)
                    {
                        long newSegmentCounter = this.pclass.writer.GetSegmentInfosCounter() + 100;
                        this.pclass.writer.AdvanceSegmentInfosCounter(newSegmentCounter);
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println(Thread.CurrentThread.GetName() + " advance segment counter to " + newSegmentCounter);
                        }

                        this.pclass.maxAdvancedSegmentCounter.AccumulateAndGet(newSegmentCounter, Math.Max);
                    }

                    if (Random().NextBoolean())
                    {
                        if (Random().NextBoolean())
                        {
                            // Add/update doc block:
                            string packID;
                            SubDocs delSubDocs;
                            if (toDeleteSubDocs.Count > 0 && Random().NextBoolean())
                            {
                                delSubDocs = toDeleteSubDocs[Random().NextInt(toDeleteSubDocs.Count)];
                                if (Asserts.Enabled && !(!delSubDocs.deleted))
                                    throw new InvalidOperationException("!delSubDocs.deleted");
                                toDeleteSubDocs.Remove(delSubDocs);
                                // Update doc block, replacing prior packID
                                packID = delSubDocs.packID;
                            }
                            else
                            {
                                delSubDocs = null;
                                // Add doc block, using new packID
                                packID = this.pclass.packCount.GetAndIncrement() + "";
                            }

                            Lucene.Document.Field packIDField = NewStringField("packID", packID, Field.Store.YES);
                            IList<string> docIDs = new List<string>();
                            SubDocs subDocs = new SubDocs(packID, docIDs);
                            List<Lucene.Document.Document> docsList = new List<Lucene.Document.Document>();
                            allSubDocs.Add(subDocs);
                            doc.Add(packIDField);
                            docsList.Add(TestUtil.CloneDocument(doc));
                            docIDs.Add(doc["docid"]);
                            int maxDocCount = TestUtil.NextInt(Random(), 1, 10);
                            while (docsList.Count < maxDocCount)
                            {
                                doc = docs.NextDoc();
                                if (doc == null)
                                {
                                    break;
                                }

                                docsList.Add(TestUtil.CloneDocument(doc));
                                docIDs.Add(doc["docid"]);
                            }

                            this.pclass.addCount.AddAndGet(docsList.Count);
                            Term packIDTerm = new Term("packID", packID);
                            if (delSubDocs != null)
                            {
                                delSubDocs.deleted = true;
                                delIDs.AddAll(delSubDocs.subIDs);
                                this.pclass.delCount.AddAndGet(delSubDocs.subIDs.Count);
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": update pack packID=" + delSubDocs.packID + " count=" + docsList.Count + " docs=" + docIDs);
                                }

                                this.pclass.UpdateDocuments(packIDTerm, docsList);
                            }
                            else
                            {
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": add pack packID=" + packID + " count=" + docsList.Count + " docs=" + docIDs);
                                }

                                this.pclass.AddDocuments(packIDTerm, docsList);
                            }

                            doc.RemoveField("packID");
                            if (Random().NextInt(5) == 2)
                            {
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": buffer del id:" + packID);
                                }

                                toDeleteSubDocs.Add(subDocs);
                            }
                        }
                        else
                        {
                            // Add single doc
                            string docid = doc["docid"];
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": add doc docid:" + docid);
                            }

                            this.pclass.AddDocument(new Term("docid", docid), doc);
                            this.pclass.addCount.GetAndIncrement();
                            if (Random().NextInt(5) == 3)
                            {
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": buffer del id:" + doc["docid"]);
                                }

                                toDeleteIDs.Add(docid);
                            }
                        }
                    }
                    else
                    {
                        // Update single doc, but we never re-use
                        // and ID so the delete will never
                        // actually happen:
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": update doc id:" + doc["docid"]);
                        }

                        string docid = doc["docid"];
                        this.pclass.UpdateDocument(new Term("docid", docid), doc);
                        this.pclass.addCount.GetAndIncrement();
                        if (Random().NextInt(5) == 3)
                        {
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": buffer del id:" + doc["docid"]);
                            }

                            toDeleteIDs.Add(docid);
                        }
                    }

                    if (Random().NextInt(30) == 17)
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": apply " + toDeleteIDs.Count + " deletes");
                        }

                        foreach (string id in toDeleteIDs)
                        {
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": del term=id:" + id);
                            }

                            this.pclass.DeleteDocuments(new Term("docid", id));
                        }

                        int count = this.pclass.delCount.AddAndGet(toDeleteIDs.Count);
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": tot " + count + " deletes");
                        }

                        delIDs.AddAll(toDeleteIDs);
                        toDeleteIDs.Clear();
                        foreach (SubDocs subDocs in toDeleteSubDocs)
                        {
                            if (Asserts.Enabled && !(!subDocs.deleted))
                                throw new InvalidOperationException("!subDocs.deleted");
                            delPackIDs.Add(subDocs.packID);
                            this.pclass.DeleteDocuments(new Term("packID", subDocs.packID));
                            subDocs.deleted = true;
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": del subs: " + subDocs.subIDs + " packID=" + subDocs.packID);
                            }

                            delIDs.AddAll(subDocs.subIDs);
                            this.pclass.delCount.AddAndGet(subDocs.subIDs.Count);
                        }

                        toDeleteSubDocs.Clear();
                    }

                    if (addedField != null)
                    {
                        doc.RemoveField(addedField);
                    }
                }
                catch (Exception t)
                {
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": hit exc");
                    t.PrintStackTrace();
                    this.pclass.failed.Set(true);
                    throw new Exception(nameof(Exception), t);
                }
            }

            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": indexing done");
            }

            this.pclass.DoAfterIndexingThreadDone();
        }

        private readonly ThreadedIndexingAndSearchingTestCase pclass;
        private readonly int maxIterations;
        private readonly LineFileDocs docs;
        private readonly IList<SubDocs> allSubDocs;
        private readonly ICollection<string> delIDs;
        private readonly ICollection<string> delPackIDs;
        public AnonymousThreadWrapper(ThreadedIndexingAndSearchingTestCase pclass, int maxIterations, LineFileDocs docs, IList<SubDocs> allSubDocs, ICollection<string> delIDs, ICollection<string> delPackIDs)
        {
            this.pclass = pclass;
            this.maxIterations = maxIterations;
            this.docs = docs;
            this.allSubDocs = allSubDocs;
            this.delIDs = delIDs;
            this.delPackIDs = delPackIDs;
        }
    }

    protected virtual void RunSearchThreads(int maxIterations)
    {
        int numThreads = TEST_NIGHTLY ? TestUtil.NextInt(Random(), 1, 5) : 2;
        ThreadWrapper[] searchThreads = new ThreadWrapper[numThreads];
        AtomicInt64 totHits = new AtomicInt64();
        // silly starting guess:
        AtomicInt32 totTermCount = new AtomicInt32(100);
        // TODO: we should enrich this to do more interesting searches
        for (int thread = 0; thread < searchThreads.Length; thread++)
        {
            searchThreads[thread] = new AnonymousThreadWrapper1(this, maxIterations, totTermCount, totHits);
            searchThreads[thread].Start();
        }

        foreach (ThreadWrapper thread in searchThreads)
        {
            thread.Join();
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: DONE search: totHits=" + totHits);
        }
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public override void Run()
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": launch search thread");
            }

            int iterations = 0;
            while (++iterations < maxIterations && !this.pclass.failed.Get())
            {
                try
                {
                    IndexSearcher s = this.pclass.GetCurrentSearcher();
                    try
                    {
                        // Verify 1) IW is correctly setting
                        // diagnostics, and 2) segment warming for
                        // merged segments is actually happening:
                        foreach (LeafReaderContext sub in s.GetIndexReader().Leaves())
                        {
                            SegmentReader segReader = (SegmentReader)(sub.Reader());
                            IDictionary<string, string> diagnostics = segReader.GetSegmentInfo().info.GetDiagnostics();
                            AssertNotNull(diagnostics);
                            string source = diagnostics["source"];
                            AssertNotNull(source);
                            if (source.Equals("merge"))
                            {
                                AssertTrue("sub reader " + sub + " wasn't warmed: warmed=" + this.pclass.warmed + " diagnostics=" + diagnostics + " si=" + segReader.GetSegmentInfo(), !this.pclass.assertMergedSegmentsWarmed || this.pclass.warmed.ContainsKey(SEGMENT_READER_ACCESS.GetCore(segReader)));
                            }
                        }

                        if (s.GetIndexReader().NumDocs() > 0)
                        {
                            this.pclass.SmokeTestSearcher(s);
                            Terms terms = MultiTerms.GetTerms(s.GetIndexReader(), "body");
                            if (terms == null)
                            {
                                continue;
                            }

                            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
                            int seenTermCount = 0;
                            int shift;
                            int trigger;
                            if (totTermCount.Get() < 30)
                            {
                                shift = 0;
                                trigger = 1;
                            }
                            else
                            {
                                trigger = totTermCount.Get() / 30;
                                shift = Random().NextInt(trigger);
                            }

                            int iters = 0;
                            while (++iters < maxIterations)
                            {
                                BytesRef term = termsEnum.Next();
                                if (term == null)
                                {
                                    totTermCount.Set(seenTermCount);
                                    break;
                                }

                                seenTermCount++;
                                // search 30 terms
                                if ((seenTermCount + shift) % trigger == 0)
                                {
                                    // if (VERBOSE) {
                                    // System.out.println(Thread.currentThread().getName() + " now search
                                    // body:" + term.utf8ToString());
                                    // }
                                    totHits.AddAndGet(this.pclass.RunQuery(s, new TermQuery(new Term("body", term))));
                                }
                            } // if (VERBOSE) {
                        // System.out.println(Thread.currentThread().getName() + ": search done");
                        // }
                        }
                    }
                    finally
                    {
                        this.pclass.ReleaseSearcher(s);
                    }
                }
                catch (Exception t)
                {
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": hit exc");
                    this.pclass.failed.Set(true);
                    t.PrintStackTrace(DummySystem.@out);
                    throw new Exception(nameof(Exception), t);
                }
            }
        }

        private readonly ThreadedIndexingAndSearchingTestCase pclass;
        private readonly int maxIterations;
        private readonly // silly starting guess:
        AtomicInt32 totTermCount;
        private readonly AtomicInt64 totHits;
        public AnonymousThreadWrapper1(ThreadedIndexingAndSearchingTestCase pclass, int maxIterations, // silly starting guess:
        AtomicInt32 totTermCount, AtomicInt64 totHits)
        {
            this.pclass = pclass;
            this.maxIterations = maxIterations;
            this.totTermCount = totTermCount;
            this.totHits = totHits;
        }
    }

    protected virtual void DoAfterWriter(ExecutorService es)
    {
    }

    protected virtual void DoClose()
    {
    }

    protected bool assertMergedSegmentsWarmed = true;
    private readonly IDictionary<object, bool> warmed = Collections.SynchronizedMap(new WeakHashMap<object, bool>());
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void RunTest(string testName)
    {
        failed.Set(false);
        addCount.Set(0);
        delCount.Set(0);
        packCount.Set(0);
        long t0 = DummySystem.NanoTime();
        Random random = new Random(Random().NextInt());
        LineFileDocs docs = new LineFileDocs(random);
        System.IO.FileSystemInfo tempDir = CreateTempDir(testName);
        // some subclasses rely on this being MDW
        dir = GetDirectory(NewMockFSDirectory(tempDir));
        if (dir is BaseDirectoryWrapper)
        {
            ((BaseDirectoryWrapper)(dir)).SetCheckIndexOnClose(false); // don't double-checkIndex, we do it ourselves.
        }

        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer).SetCommitOnClose(false);
        conf.SetInfoStream(new FailOnNonBulkMergesInfoStream());
        if (conf.GetMergePolicy() is MockRandomMergePolicy)
        {
            ((MockRandomMergePolicy)(conf.GetMergePolicy())).SetDoNonBulkMerges(false);
        }

        EnsureSaneIWCOnNightly(conf);
        conf.SetMergedSegmentWarmer(((LeafReader reader) =>
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: now warm merged reader=" + reader);
            }

            var core = SEGMENT_READER_ACCESS.GetCore((SegmentReader)(reader));
            warmed.Put(core, true);
            int maxDoc = reader.MaxDoc();
            Bits liveDocs = reader.GetLiveDocs();
            long sum = 0;
            int inc = Math.Max(1, maxDoc / 50);
            StoredFields storedFields = reader.StoredFields();
            for (int docID = 0; docID < maxDoc; docID += inc)
            {
                if (liveDocs == null || liveDocs[docID])
                {
                    Lucene.Document.Document doc = storedFields.Document(docID);
                    sum += doc.GetFields().Count;
                }
            }

            IndexSearcher searcher = NewSearcher(reader, false);
            sum += searcher.Search(new TermQuery(new Term("body", "united")), 10).totalHits.value;
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: warm visited " + sum + " fields");
            }
        }));
        if (VERBOSE)
        {
            conf.SetInfoStream(new AnonymousPrintStreamInfoStream(DummySystem.@out));
        }

        writer = new Lucene.Index.IndexWriter(dir, conf);
        TestUtil.ReduceOpenFiles(writer);
        ExecutorService es = Random().NextBoolean() ? null : Executors.NewCachedThreadPool(new NamedThreadFactory(testName));
        DoAfterWriter(es);
        int NUM_INDEX_THREADS = TestUtil.NextInt(Random(), 2, 4);
        int MAX_ITERATIONS = LuceneTestCase.TEST_NIGHTLY ? 200 : 10 * RANDOM_MULTIPLIER;
        ICollection<string> delIDs = Collections.SynchronizedSet(new HashSet<string>());
        ICollection<string> delPackIDs = Collections.SynchronizedSet(new HashSet<string>());
        IList<SubDocs> allSubDocs = Collections.SynchronizedList(new List<SubDocs>());
        ThreadWrapper[] indexThreads = LaunchIndexingThreads(docs, NUM_INDEX_THREADS, MAX_ITERATIONS, delIDs, delPackIDs, allSubDocs);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: DONE start " + NUM_INDEX_THREADS + " indexing threads [" + TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms]");
        }

        // Let index build up a bit
        Thread.Sleep(100);
        DoSearching(es, MAX_ITERATIONS);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: all searching done [" + TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms]");
        }

        foreach (ThreadWrapper thread in indexThreads)
        {
            thread.Join();
        }

        AssertTrue(writer.GetSegmentInfosCounter() >= maxAdvancedSegmentCounter.Get());
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: done join indexing threads [" + TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms]; addCount=" + addCount + " delCount=" + delCount + " segmentCounter=" + writer.GetSegmentInfosCounter());
        }

        IndexSearcher s = GetFinalSearcher();
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: finalSearcher=" + s);
        }

        AssertFalse(failed.Get());
        bool doFail = false;
        // Verify: make sure delIDs are in fact deleted:
        foreach (string id in delIDs)
        {
            TopDocs hits = s.Search(new TermQuery(new Term("docid", id)), 1);
            if (hits.totalHits.value != 0)
            {
                DummySystem.@out.Println("doc id=" + id + " is supposed to be deleted, but got " + hits.totalHits.value + " hits; first docID=" + hits.scoreDocs[0].doc);
                doFail = true;
            }
        }

        // Verify: make sure delPackIDs are in fact deleted:
        foreach (string id in delPackIDs)
        {
            TopDocs hits = s.Search(new TermQuery(new Term("packID", id)), 1);
            if (hits.totalHits.value != 0)
            {
                DummySystem.@out.Println("packID=" + id + " is supposed to be deleted, but got " + hits.totalHits.value + " matches");
                doFail = true;
            }
        }

        // Verify: make sure each group of sub-docs are still in docID order:
        foreach (SubDocs subDocs in allSubDocs)
        {
            TopDocs hits = s.Search(new TermQuery(new Term("packID", subDocs.packID)), 20);
            StoredFields storedFields = s.StoredFields();
            if (!subDocs.deleted)
            {
                // We sort by relevance but the scores should be identical so sort falls back to by docID:
                if (hits.totalHits.value != subDocs.subIDs.Count)
                {
                    DummySystem.@out.Println("packID=" + subDocs.packID + ": expected " + subDocs.subIDs.Count + " hits but got " + hits.totalHits.value);
                    doFail = true;
                }
                else
                {
                    int lastDocID = -1;
                    int startDocID = -1;
                    foreach (ScoreDoc scoreDoc in hits.scoreDocs)
                    {
                        int docID = scoreDoc.doc;
                        if (lastDocID != -1)
                        {
                            AssertEquals(1 + lastDocID, docID);
                        }
                        else
                        {
                            startDocID = docID;
                        }

                        lastDocID = docID;
                        Lucene.Document.Document doc = storedFields.Document(docID);
                        AssertEquals(subDocs.packID, doc["packID"]);
                    }

                    lastDocID = startDocID - 1;
                    foreach (string subID in subDocs.subIDs)
                    {
                        hits = s.Search(new TermQuery(new Term("docid", subID)), 1);
                        AssertEquals(1, hits.totalHits.value);
                        int docID = hits.scoreDocs[0].doc;
                        if (lastDocID != -1)
                        {
                            AssertEquals(1 + lastDocID, docID);
                        }

                        lastDocID = docID;
                    }
                }
            }
            else
            {
                // Pack was deleted -- make sure its docs are
                // deleted.  We can't verify packID is deleted
                // because we can re-use packID for update:
                foreach (string subID in subDocs.subIDs)
                {
                    AssertEquals(0, s.Search(new TermQuery(new Term("docid", subID)), 1).totalHits.value);
                }
            }
        }

        // Verify: make sure all not-deleted docs are in fact
        // not deleted:
        int endID = int.Parse(docs.NextDoc()["docid"]);
        docs.Dispose();
        for (int id = 0; id < endID; id++)
        {
            string stringID = "" + id;
            if (!delIDs.Contains(stringID))
            {
                TopDocs hits = s.Search(new TermQuery(new Term("docid", stringID)), 1);
                if (hits.totalHits.value != 1)
                {
                    DummySystem.@out.Println("doc id=" + stringID + " is not supposed to be deleted, but got hitCount=" + hits.totalHits.value + "; delIDs=" + delIDs);
                    doFail = true;
                }
            }
        }

        AssertFalse(doFail);
        AssertEquals("index=" + INDEX_WRITER_ACCESS.SegString(writer) + " addCount=" + addCount + " delCount=" + delCount, addCount.Get() - delCount.Get(), s.GetIndexReader().NumDocs());
        ReleaseSearcher(s);
        writer.Commit();
        AssertEquals("index=" + INDEX_WRITER_ACCESS.SegString(writer) + " addCount=" + addCount + " delCount=" + delCount, addCount.Get() - delCount.Get(), writer.GetDocStats().numDocs);
        DoClose();
        try
        {
            writer.Commit();
        }
        finally
        {
            writer.Dispose();
        }

        // Cannot close until after writer is closed because
        // writer has merged segment warmer that uses IS to run
        // searches, and that IS may be using this es!
        if (es != null)
        {
            es.Shutdown();
            es.AwaitTermination(1, TimeUnit.SECONDS);
        }

        TestUtil.CheckIndex(dir);
        dir.Dispose();
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: done [" + TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms]");
        }
    }

    private sealed class AnonymousPrintStreamInfoStream : PrintStreamInfoStream
    {
        public AnonymousPrintStreamInfoStream(TextWriter stream) : base(stream)
        {
        }

        public override void Message(string component, string message)
        {
            if ("TP".Equals(component))
            {
                // ignore test points!
                return;
            }

            base.Message(component, message);
        }
    }

    private long RunQuery(IndexSearcher s, Query q)
    {
        s.Search(q, 10);
        long hitCount = s.Search(q, 10, new Sort(new SortField("titleDV", SortField.Type.STRING))).totalHits.value;
        Sort dvSort = new Sort(new SortField("titleDV", SortField.Type.STRING));
        long hitCount2 = s.Search(q, 10, dvSort).totalHits.value;
        AssertEquals(hitCount, hitCount2);
        return hitCount;
    }

    protected virtual void SmokeTestSearcher(IndexSearcher s)
    {
        RunQuery(s, new TermQuery(new Term("body", "united")));
        RunQuery(s, new TermQuery(new Term("titleTokenized", "states")));
        PhraseQuery pq = new PhraseQuery("body", "united", "states");
        RunQuery(s, pq);
    }
}