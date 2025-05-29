using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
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

namespace Org.Apache.Lucene.Index;
[SuppressCodecs("SimpleText")]
public class TestIndexWriterDelete : LuceneTestCase
{
    // test the simple case
    public virtual void TestSimpleCase()
    {
        string[] keywords = new[]
        {
            "1",
            "2"
        };
        string[] unindexed = new[]
        {
            "Netherlands",
            "Italy"
        };
        string[] unstored = new[]
        {
            "Amsterdam has lots of bridges",
            "Venice has lots of canals"
        };
        string[] text = new[]
        {
            "Amsterdam",
            "Venice"
        };
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)));
        FieldType custom1 = new FieldType();
        custom1.SetStored(true);
        for (int i = 0; i < keywords.Length; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", keywords[i], Field.Store.YES));
            doc.Add(NewField("country", unindexed[i], custom1));
            doc.Add(NewTextField("contents", unstored[i], Field.Store.NO));
            doc.Add(NewTextField("city", text[i], Field.Store.YES));
            modifier.AddDocument(doc);
        }

        modifier.ForceMerge(1);
        modifier.Commit();
        Term term = new Term("city", "Amsterdam");
        long hitCount = GetHitCount(dir, term);
        AssertEquals(1, hitCount);
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now delete by term=" + term);
        }

        modifier.DeleteDocuments(term);
        modifier.Commit();
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now getHitCount");
        }

        hitCount = GetHitCount(dir, term);
        AssertEquals(0, hitCount);
        modifier.Dispose();
        dir.Dispose();
    }

    // test when delete terms only apply to disk segments
    public virtual void TestNonRAMDelete()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetMaxBufferedDocs(2));
        int id = 0;
        int value = 100;
        for (int i = 0; i < 7; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        modifier.Commit();
        AssertEquals(0, modifier.GetNumBufferedDocuments());
        AssertTrue(0 < modifier.GetSegmentCount());
        modifier.Commit();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs());
        reader.Dispose();
        modifier.DeleteDocuments(new Term("value", String.ValueOf(value)));
        modifier.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs());
        reader.Dispose();
        modifier.Dispose();
        dir.Dispose();
    }

    // test when delete terms only apply to ram segments
    public virtual void TestRAMDeletes()
    {
        for (int t = 0; t < 2; t++)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: t=" + t);
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetMaxBufferedDocs(4));
            int id = 0;
            int value = 100;
            AddDoc(modifier, ++id, value);
            if (0 == t)
                modifier.DeleteDocuments(new Term("value", String.ValueOf(value)));
            else
                modifier.DeleteDocuments(new TermQuery(new Term("value", String.ValueOf(value))));
            AddDoc(modifier, ++id, value);
            if (0 == t)
            {
                modifier.DeleteDocuments(new Term("value", String.ValueOf(value)));
                AssertEquals(1, modifier.GetBufferedDeleteTermsSize());
            }
            else
                modifier.DeleteDocuments(new TermQuery(new Term("value", String.ValueOf(value))));
            AddDoc(modifier, ++id, value);
            AssertEquals(0, modifier.GetSegmentCount());
            modifier.Commit();
            IndexReader reader = DirectoryReader.Open(dir);
            AssertEquals(1, reader.NumDocs());
            long hitCount = GetHitCount(dir, new Term("id", String.ValueOf(id)));
            AssertEquals(1, hitCount);
            reader.Dispose();
            modifier.Dispose();
            dir.Dispose();
        }
    }

    // test when delete terms apply to both disk and ram segments
    public virtual void TestBothDeletes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetMaxBufferedDocs(100));
        int id = 0;
        int value = 100;
        for (int i = 0; i < 5; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        value = 200;
        for (int i = 0; i < 5; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        modifier.Commit();
        for (int i = 0; i < 5; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        modifier.DeleteDocuments(new Term("value", String.ValueOf(value)));
        modifier.Commit();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(5, reader.NumDocs());
        modifier.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    // test that batched delete terms are flushed together
    public virtual void TestBatchDeletes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetMaxBufferedDocs(2));
        int id = 0;
        int value = 100;
        for (int i = 0; i < 7; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        modifier.Commit();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs());
        reader.Dispose();
        id = 0;
        modifier.DeleteDocuments(new Term("id", String.ValueOf(++id)));
        modifier.DeleteDocuments(new Term("id", String.ValueOf(++id)));
        modifier.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(5, reader.NumDocs());
        reader.Dispose();
        Term[] terms = new Term[3];
        for (int i = 0; i < terms.Length; i++)
        {
            terms[i] = new Term("id", String.ValueOf(++id));
        }

        modifier.DeleteDocuments(terms);
        modifier.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(2, reader.NumDocs());
        reader.Dispose();
        modifier.Dispose();
        dir.Dispose();
    }

    // test deleteAll()
    public virtual void TestDeleteAllSimple()
    {
        if (VERBOSE)
        {
            System.@out.Println("TEST: now start");
        }

        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetMaxBufferedDocs(2));
        int id = 0;
        int value = 100;
        for (int i = 0; i < 7; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        if (VERBOSE)
        {
            System.@out.Println("TEST: now commit");
        }

        modifier.Commit();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs());
        reader.Dispose();
        // Add 1 doc (so we will have something buffered)
        AddDoc(modifier, 99, value);
        // Delete all
        if (VERBOSE)
        {
            System.@out.Println("TEST: now delete all");
        }

        modifier.DeleteAll();
        // Delete all shouldn't be on disk yet
        reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs());
        reader.Dispose();
        // Add a doc and update a doc (after the deleteAll, before the commit)
        AddDoc(modifier, 101, value);
        UpdateDoc(modifier, 102, value);
        if (VERBOSE)
        {
            System.@out.Println("TEST: now 2nd commit");
        }

        // commit the delete all
        modifier.Commit();
        // Validate there are no docs left
        reader = DirectoryReader.Open(dir);
        AssertEquals(2, reader.NumDocs());
        reader.Dispose();
        modifier.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeleteAllNoDeadLock()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter modifier = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(new MockRandomMergePolicy(Random())));
        int numThreads = AtLeast(2);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        CountDownLatch latch = new CountDownLatch(1);
        CountDownLatch doneLatch = new CountDownLatch(numThreads);
        for (int i = 0; i < numThreads; i++)
        {
            int offset = i;
            threads[i] = new AnonymousThreadWrapper(offset, latch, modifier, doneLatch);
            threads[i].Start();
        }

        latch.CountDown();
        while (!doneLatch.Await(1, TimeUnit.MILLISECONDS))
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: now deleteAll");
            }

            modifier.DeleteAll();
            if (VERBOSE)
            {
                System.@out.Println("del all");
            }
        }

        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now final deleteAll");
        }

        modifier.DeleteAll();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now close");
        }

        modifier.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: got reader=" + reader);
        }

        AssertEquals(0, reader.MaxDoc());
        AssertEquals(0, reader.NumDocs());
        AssertEquals(0, reader.NumDeletedDocs(), 0);
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            int id = offset * 1000;
            int value = 100;
            try
            {
                latch.Await();
                for (int j = 0; j < 1000; j++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(NewTextField("content", "aaa", Field.Store.NO));
                    doc.Add(NewStringField("id", String.ValueOf(id++), Field.Store.YES));
                    doc.Add(NewStringField("value", String.ValueOf(value), Field.Store.NO));
                    doc.Add(new NumericDocValuesField("dv", value));
                    modifier.AddDocument(doc);
                    if (VERBOSE)
                    {
                        System.@out.Println("\tThread[" + offset + "]: add doc: " + id);
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
            finally
            {
                doneLatch.CountDown();
                if (VERBOSE)
                {
                    System.@out.Println("\tThread[" + offset + "]: done indexing");
                }
            }
        }

        private readonly int offset;
        private readonly CountDownLatch latch;
        private readonly RandomIndexWriter modifier;
        private readonly CountDownLatch doneLatch;
        public AnonymousThreadWrapper(int offset, CountDownLatch latch, RandomIndexWriter modifier, CountDownLatch doneLatch)
        {
            this.offset = offset;
            this.latch = latch;
            this.modifier = modifier;
            this.doneLatch = doneLatch;
        }
    }

    // test rollback of deleteAll()
    public virtual void TestDeleteAllRollback()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetMaxBufferedDocs(2));
        int id = 0;
        int value = 100;
        for (int i = 0; i < 7; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        modifier.Commit();
        AddDoc(modifier, ++id, value);
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs());
        reader.Dispose();
        // Delete all
        modifier.DeleteAll();
        // Roll it back
        modifier.Rollback();
        // Validate that the docs are still there
        reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs());
        reader.Dispose();
        dir.Dispose();
    }

    // test deleteAll() w/ near real-time reader
    public virtual void TestDeleteAllNRT()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetMaxBufferedDocs(2));
        int id = 0;
        int value = 100;
        for (int i = 0; i < 7; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        modifier.Commit();
        IndexReader reader = DirectoryReader.Open(modifier);
        AssertEquals(7, reader.NumDocs());
        reader.Dispose();
        AddDoc(modifier, ++id, value);
        AddDoc(modifier, ++id, value);
        // Delete all
        modifier.DeleteAll();
        reader = DirectoryReader.Open(modifier);
        AssertEquals(0, reader.NumDocs());
        reader.Dispose();
        // Roll it back
        modifier.Rollback();
        // Validate that the docs are still there
        reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs());
        reader.Dispose();
        dir.Dispose();
    }

    // Verify that we can call deleteAll repeatedly without leaking field numbers such that we trigger
    // OOME
    // on creation of FieldInfos. See https://issues.apache.org/jira/browse/LUCENE-9617
    public virtual void TestDeleteAllRepeated()
    {
        int breakingFieldCount = 50000000;
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            // Avoid flushing until the end of the test to save time.
            Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig().SetMaxBufferedDocs(1000).SetRAMBufferSizeMB(1000).SetRAMPerThreadHardLimitMB(1000).SetCheckPendingFlushUpdate(false);
            using (Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, conf))
            {
                Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
                int fieldsPerDoc = 1000;
                for (int i = 0; i < fieldsPerDoc; i++)
                {
                    document.Add(new StoredField("field" + i, ""));
                }

                AtomicInt64 numFields = new AtomicInt64(0);
                IList<ThreadWrapper> threads = new List();
                int nThreads = AtLeast(8);
                for (int i = 0; i < nThreads; i++)
                {
                    ThreadWrapper t = new ThreadWrapper((() =>
                    {
                        try
                        {
                            while (numFields.GetAndAdd(fieldsPerDoc) < breakingFieldCount)
                            {
                                modifier.AddDocument(document);
                                modifier.DeleteAll();
                            }
                        }
                        catch (System.IO.IOException e)
                        {
                            throw new System.IO.IOException(e);
                        }
                    }));
                    t.Start();
                    threads.Add(t);
                }

                foreach (ThreadWrapper t in threads)
                {
                    t.Join();
                }

                // Add one last document and flush to build FieldInfos.
                modifier.AddDocument(document);
                modifier.Flush();
            }
        }
    }

    private void UpdateDoc(Org.Apache.Lucene.Index.IndexWriter modifier, int id, int value)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        doc.Add(NewStringField("id", String.ValueOf(id), Field.Store.YES));
        doc.Add(NewStringField("value", String.ValueOf(value), Field.Store.NO));
        doc.Add(new NumericDocValuesField("dv", value));
        modifier.UpdateDocument(new Term("id", String.ValueOf(id)), doc);
    }

    private void AddDoc(Org.Apache.Lucene.Index.IndexWriter modifier, int id, int value)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        doc.Add(NewStringField("id", String.ValueOf(id), Field.Store.YES));
        doc.Add(NewStringField("value", String.ValueOf(value), Field.Store.NO));
        doc.Add(new NumericDocValuesField("dv", value));
        modifier.AddDocument(doc);
    }

    private long GetHitCount(Org.Apache.Lucene.Store.Directory dir, Term term)
    {
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        long hitCount = searcher.Search(new TermQuery(term), 1000).totalHits.Value();
        reader.Dispose();
        return hitCount;
    }

    // TODO: can we fix MockDirectoryWrapper disk full checking to be more efficient (not recompute on
    // every write)?
    public virtual void TestDeletesOnDiskFull()
    {
        DoTestOperationsOnDiskFull(false);
    }

    // TODO: can we fix MockDirectoryWrapper disk full checking to be more efficient (not recompute on
    // every write)?
    public virtual void TestUpdatesOnDiskFull()
    {
        DoTestOperationsOnDiskFull(true);
    }

    /// <summary>
    /// Make sure if modifier tries to commit but hits disk full that modifier remains consistent and
    /// usable. Similar to TestIndexReader.testDiskFull().
    /// </summary>
    private void DoTestOperationsOnDiskFull(bool updates)
    {
        Term searchTerm = new Term("content", "aaa");
        int START_COUNT = 157;
        int END_COUNT = 144;
        // First build up a starting index:
        MockDirectoryWrapper startDir = NewMockDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(startDir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)));
        for (int i = 0; i < 157; i++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(NewStringField("id", Convert.ToString(i), Field.Store.YES));
            d.Add(NewTextField("content", "aaa " + i, Field.Store.NO));
            d.Add(new NumericDocValuesField("dv", i));
            writer.AddDocument(d);
        }

        writer.Dispose();
        long diskUsage = startDir.SizeInBytes();
        long diskFree = diskUsage + 10;
        System.IO.IOException err = null;
        bool done = false;
        // Iterate w/ ever-increasing free disk space:
        while (!done)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: cycle");
            }

            MockDirectoryWrapper dir = new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(startDir));
            dir.SetAllowRandomFileNotFoundException(false);
            Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetMaxBufferedDocs(1000).SetMergeScheduler(new ConcurrentMergeScheduler()));
            ((ConcurrentMergeScheduler)(modifier.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
            // For each disk size, first try to commit against
            // dir that will hit random IOExceptions & disk
            // full; after, give it infinite disk space & turn
            // off random IOExceptions & retry w/ same reader:
            bool success = false;
            for (int x = 0; x < 2; x++)
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: x=" + x);
                }

                double rate = 0.1;
                double diskRatio = ((double)(diskFree)) / diskUsage;
                long thisDiskFree;
                string testName;
                if (0 == x)
                {
                    thisDiskFree = diskFree;
                    if (diskRatio >= 2.0)
                    {
                        rate /= 2;
                    }

                    if (diskRatio >= 4.0)
                    {
                        rate /= 2;
                    }

                    if (diskRatio >= 6.0)
                    {
                        rate = 0.0;
                    }

                    if (VERBOSE)
                    {
                        System.@out.Println("\ncycle: " + diskFree + " bytes");
                    }

                    testName = "disk full during reader.close() @ " + thisDiskFree + " bytes";
                    dir.SetRandomIOExceptionRateOnOpen(Random().NextDouble() * 0.01);
                }
                else
                {
                    thisDiskFree = 0;
                    rate = 0.0;
                    if (VERBOSE)
                    {
                        System.@out.Println("\ncycle: same writer: unlimited disk space");
                    }

                    testName = "reader re-use after disk full";
                    dir.SetRandomIOExceptionRateOnOpen(0.0);
                }

                dir.SetMaxSizeInBytes(thisDiskFree);
                dir.SetRandomIOExceptionRate(rate);
                try
                {
                    if (0 == x)
                    {
                        int docId = 12;
                        for (int i = 0; i < 13; i++)
                        {
                            if (updates)
                            {
                                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                                d.Add(NewStringField("id", Convert.ToString(i), Field.Store.YES));
                                d.Add(NewTextField("content", "bbb " + i, Field.Store.NO));
                                d.Add(new NumericDocValuesField("dv", i));
                                modifier.UpdateDocument(new Term("id", Convert.ToString(docId)), d);
                            }
                            else
                            {
                                // deletes
                                modifier.DeleteDocuments(new Term("id", Convert.ToString(docId))); // modifier.setNorm(docId, "contents", (float)2.0);
                            }

                            docId += 12;
                        }

                        try
                        {
                            modifier.Dispose();
                        }
                        catch (InvalidOperationException ise)
                        {
                            // ok
                            throw (System.IO.IOException)(ise.GetCause());
                        }
                    }

                    success = true;
                    if (0 == x)
                    {
                        done = true;
                    }
                }
                catch (System.IO.IOException e)
                {
                    if (VERBOSE)
                    {
                        System.@out.Println("  hit IOException: " + e);
                        e.PrintStackTrace(System.@out);
                    }

                    err = e;
                    if (1 == x)
                    {
                        e.PrintStackTrace();
                        Fail(testName + " hit IOException after disk space was freed up");
                    }
                }

                // prevent throwing a random exception here!!
                double randomIOExceptionRate = dir.GetRandomIOExceptionRate();
                long maxSizeInBytes = dir.GetMaxSizeInBytes();
                dir.SetRandomIOExceptionRate(0.0);
                dir.SetRandomIOExceptionRateOnOpen(0.0);
                dir.SetMaxSizeInBytes(0);
                if (!success)
                {
                    // Must force the close else the writer can have
                    // open files which cause exc in MockRAMDir.close
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: now rollback");
                    }

                    modifier.Rollback();
                }

                // If the close() succeeded, make sure index is OK:
                if (success)
                {
                    TestUtil.CheckIndex(dir);
                }

                dir.SetRandomIOExceptionRate(randomIOExceptionRate);
                dir.SetMaxSizeInBytes(maxSizeInBytes);
                // Finally, verify index is not corrupt, and, if
                // we succeeded, we see all docs changed, and if
                // we failed, we see either all docs or no docs
                // changed (transactional semantics):
                IndexReader newReader = null;
                try
                {
                    newReader = DirectoryReader.Open(dir);
                }
                catch (System.IO.IOException e)
                {
                    e.PrintStackTrace();
                    Fail(testName + ":exception when creating IndexReader after disk full during close: " + e);
                }

                IndexSearcher searcher = NewSearcher(newReader);
                ScoreDoc[] hits = null;
                try
                {
                    hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
                }
                catch (System.IO.IOException e)
                {
                    e.PrintStackTrace();
                    Fail(testName + ": exception when searching: " + e);
                }

                int result2 = hits.Length;
                if (success)
                {
                    if (x == 0 && result2 != END_COUNT)
                    {
                        Fail(testName + ": method did not throw exception but hits.length for search on term 'aaa' is " + result2 + " instead of expected " + END_COUNT);
                    }
                    else if (x == 1 && result2 != START_COUNT && result2 != END_COUNT)
                    {
                        // It's possible that the first exception was
                        // "recoverable" wrt pending deletes, in which
                        // case the pending deletes are retained and
                        // then re-flushing (with plenty of disk
                        // space) will succeed in flushing the
                        // deletes:
                        Fail(testName + ": method did not throw exception but hits.length for search on term 'aaa' is " + result2 + " instead of expected " + START_COUNT + " or " + END_COUNT);
                    }
                }
                else
                {
                    // On hitting exception we still may have added
                    // all docs:
                    if (result2 != START_COUNT && result2 != END_COUNT)
                    {
                        err.PrintStackTrace();
                        Fail(testName + ": method did throw exception but hits.length for search on term 'aaa' is " + result2 + " instead of expected " + START_COUNT + " or " + END_COUNT);
                    }
                }

                newReader.Dispose();
                if (result2 == END_COUNT)
                {
                    break;
                }
            }

            dir.Dispose();
            // Try again with more bytes of free space:
            diskFree += Math.Max(10, diskFree >>> 3);
        }

        startDir.Dispose();
    }

    public virtual // an Exception is hit during flush.
 void TestErrorAfterApplyDeletes()
    {
        MockDirectoryWrapper.Failure failure = new AnonymousFailure();
        string[] keywords = new[]
        {
            "1",
            "2"
        };
        string[] unindexed = new[]
        {
            "Netherlands",
            "Italy"
        };
        string[] unstored = new[]
        {
            "Amsterdam has lots of bridges",
            "Venice has lots of canals"
        };
        string[] text = new[]
        {
            "Amsterdam",
            "Venice"
        };
        MockDirectoryWrapper dir = NewMockDirectory();
        Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetReaderPooling(false).SetMergePolicy(NewLogMergePolicy()));
        MergePolicy lmp = modifier.GetConfig().GetMergePolicy();
        lmp.SetNoCFSRatio(1.0);
        dir.FailOn(failure.Reset());
        FieldType custom1 = new FieldType();
        custom1.SetStored(true);
        for (int i = 0; i < keywords.Length; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", keywords[i], Field.Store.YES));
            doc.Add(NewField("country", unindexed[i], custom1));
            doc.Add(NewTextField("contents", unstored[i], Field.Store.NO));
            doc.Add(NewTextField("city", text[i], Field.Store.YES));
            modifier.AddDocument(doc);
        }

        if (VERBOSE)
        {
            System.@out.Println("TEST: now full merge");
        }

        modifier.ForceMerge(1);
        if (VERBOSE)
        {
            System.@out.Println("TEST: now commit");
        }

        modifier.Commit();
        Term term = new Term("city", "Amsterdam");
        long hitCount = GetHitCount(dir, term);
        AssertEquals(1, hitCount);
        if (VERBOSE)
        {
            System.@out.Println("TEST: delete term=" + term);
        }

        modifier.DeleteDocuments(term);
        if (VERBOSE)
        {
            System.@out.Println("TEST: add empty doc");
        }

        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        modifier.AddDocument(doc);
        if (VERBOSE)
        {
            System.@out.Println("TEST: now commit for failure");
        }

        Exception expected = ExpectThrows(typeof(Exception), modifier.Commit());
        if (VERBOSE)
        {
            System.@out.Println("TEST: hit exc:");
            expected.PrintStackTrace(System.@out);
        }

        bool writerClosed;
        try
        {
            modifier.Commit();
            writerClosed = false;
        }
        catch (InvalidOperationException ise)
        {
            // The above exc struck during merge, and closed the writer
            writerClosed = true;
        }

        if (writerClosed == false)
        {
            hitCount = GetHitCount(dir, term);
            // Make sure the delete was successfully flushed:
            AssertEquals(0, hitCount);
            modifier.Dispose();
        }

        dir.Dispose();
    }

    private sealed class AnonymousFailure : MockDirectoryWrapper.Failure
    {
        internal bool sawMaybe = false;
        internal bool failed = false;
        internal ThreadWrapper thread;
        public override MockDirectoryWrapper.Failure Reset()
        {
            thread = Thread.CurrentThread();
            sawMaybe = false;
            failed = false;
            return this;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (Thread.CurrentThread() != thread)
            {
                // don't fail during merging
                return;
            }

            if (VERBOSE)
            {
                System.@out.Println("FAIL EVAL:");
            }

            new Exception().PrintStackTrace(System.@out);
            if (sawMaybe && !failed)
            {
                bool seen = CallStackContainsAnyOf("applyDeletesAndUpdates", "slowFileExists");
                if (!seen)
                {
                    // Only fail once we are no longer in applyDeletes
                    failed = true;
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: mock failure: now fail");
                        new Exception().PrintStackTrace(System.@out);
                    }

                    throw new Exception("fail after applyDeletes");
                }
            }

            if (!failed)
            {
                if (CallStackContainsAnyOf("applyDeletesAndUpdates"))
                {
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: mock failure: saw applyDeletes");
                        new Exception().PrintStackTrace(System.@out);
                    }

                    sawMaybe = true;
                }
            }
        }
    }

    public virtual void TestErrorInDocsWriterAdd()
    {
        MockDirectoryWrapper.Failure failure = new AnonymousFailure1();
        string[] keywords = new[]
        {
            "1",
            "2"
        };
        string[] unindexed = new[]
        {
            "Netherlands",
            "Italy"
        };
        string[] unstored = new[]
        {
            "Amsterdam has lots of bridges",
            "Venice has lots of canals"
        };
        string[] text = new[]
        {
            "Amsterdam",
            "Venice"
        };
        MockDirectoryWrapper dir = NewMockDirectory();
        Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)));
        modifier.Commit();
        dir.FailOn(failure.Reset());
        FieldType custom1 = new FieldType();
        custom1.SetStored(true);
        for (int i = 0; i < keywords.Length; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", keywords[i], Field.Store.YES));
            doc.Add(NewField("country", unindexed[i], custom1));
            doc.Add(NewTextField("contents", unstored[i], Field.Store.NO));
            doc.Add(NewTextField("city", text[i], Field.Store.YES));
            try
            {
                modifier.AddDocument(doc);
            }
            catch (System.IO.IOException io)
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: got expected exc:");
                    io.PrintStackTrace(System.@out);
                }

                break;
            }
        }

        AssertTrue(modifier.IsDeleterClosed());
        TestIndexWriter.AssertNoUnreferencedFiles(dir, "docsWriter.abort() failed to delete unreferenced files");
        dir.Dispose();
    }

    private sealed class AnonymousFailure1 : MockDirectoryWrapper.Failure
    {
        internal bool failed = false;
        public override MockDirectoryWrapper.Failure Reset()
        {
            failed = false;
            return this;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (!failed)
            {
                failed = true;
                throw new System.IO.IOException("fail in add doc");
            }
        }
    }

    public virtual void TestDeleteNullQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter modifier = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)));
        for (int i = 0; i < 5; i++)
        {
            AddDoc(modifier, i, 2 * i);
        }

        modifier.DeleteDocuments(new TermQuery(new Term("nada", "nada")));
        modifier.Commit();
        AssertEquals(5, modifier.GetDocStats().numDocs);
        modifier.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeleteAllSlowly()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int NUM_DOCS = AtLeast(1000);
        IList<int> ids = new List(NUM_DOCS);
        for (int id = 0; id < NUM_DOCS; id++)
        {
            ids.Add(id);
        }

        Collections.Shuffle(ids, Random());
        foreach (int id in ids)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + id, Field.Store.NO));
            w.AddDocument(doc);
        }

        Collections.Shuffle(ids, Random());
        int upto = 0;
        while (upto < ids.Count)
        {
            int left = ids.Count - upto;
            int inc = Math.Min(left, TestUtil.NextInt(Random(), 1, 20));
            int limit = upto + inc;
            while (upto < limit)
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: delete id=" + ids[upto]);
                }

                w.DeleteDocuments(new Term("id", "" + ids[upto++]));
            }

            if (VERBOSE)
            {
                System.@out.Println("\nTEST: now open reader");
            }

            IndexReader r = w.GetReader();
            AssertEquals(NUM_DOCS - upto, r.NumDocs());
            r.Dispose();
        }

        w.Dispose();
        dir.Dispose();
    }

    // TODO: this test can hit pathological cases (IW settings?) where it runs for far too long
    public virtual void TestIndexingThenDeleting()
    {
        // TODO: move this test to its own class and just @SuppressCodecs?
        // TODO: is it enough to just use newFSDirectory?
        string fieldFormat = TestUtil.GetPostingsFormat("field");
        AssumeFalse("This test cannot run with SimpleText codec", fieldFormat.Equals("SimpleText"));
        AssumeFalse("This test cannot run with Direct codec", fieldFormat.Equals("Direct"));
        Random r = Random();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // note this test explicitly disables payloads
        Analyzer analyzer = new AnonymousAnalyzer();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetRAMBufferSizeMB(4.0).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "go 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19 20", Field.Store.NO));
        int num = AtLeast(1);
        for (int iter = 0; iter < num; iter++)
        {
            int count = 0;
            bool doIndexing = r.NextBoolean();
            if (VERBOSE)
            {
                System.@out.Println("TEST: iter doIndexing=" + doIndexing);
            }

            if (doIndexing)
            {
                // Add docs until a flush is triggered
                int startFlushCount = w.GetFlushCount();
                while (w.GetFlushCount() == startFlushCount)
                {
                    w.AddDocument(doc);
                    count++;
                }
            }
            else
            {
                // Delete docs until a flush is triggered
                int startFlushCount = w.GetFlushCount();
                while (w.GetFlushCount() == startFlushCount)
                {
                    w.DeleteDocuments(new Term("foo", "" + count));
                    count++;
                }
            }

            AssertTrue("flush happened too quickly during " + (doIndexing ? "indexing" : "deleting") + " count=" + count, count > 2500);
        }

        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.WHITESPACE, true));
        }
    }

    // LUCENE-3340: make sure deletes that we don't apply
    // during flush (ie are just pushed into the stream) are
    // in fact later flushed due to their RAM usage:
    public virtual void TestFlushPushedDeletesByRAM()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // Cannot use RandomIndexWriter because we don't want to
        // ever call commit() for this test:
        // note: tiny RAM buffer used, as with a 1MB buffer the test is too slow (flush @ 128,999)
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetRAMBufferSizeMB(0.5F).SetMaxBufferedDocs(1000).SetMergePolicy(NoMergePolicy.INSTANCE).SetReaderPooling(false));
        int count = 0;
        while (true)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", count + "", Field.Store.NO));
            Term delTerm;
            if (count == 1010)
            {
                // This is the only delete that applies
                delTerm = new Term("id", "" + 0);
            }
            else
            {
                // These get buffered, taking up RAM, but delete
                // nothing when applied:
                delTerm = new Term("id", "x" + count);
            }

            w.UpdateDocument(delTerm, doc);
            // Eventually segment 0 should get a del docs:
            // TODO: fix this test
            if (SlowFileExists(dir, "_0_1.del") || SlowFileExists(dir, "_0_1.liv"))
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: deletes created @ count=" + count);
                }

                break;
            }

            count++;
            // Today we applyDeletes @ count=21553; even if we make
            // sizable improvements to RAM efficiency of buffered
            // del term we're unlikely to go over 100K:
            if (count > 100000)
            {
                Fail("delete's were not applied");
            }
        }

        w.Dispose();
        dir.Dispose();
    }

    // Make sure buffered (pushed) deletes don't use up so
    // much RAM that it forces long tail of tiny segments:
    public virtual void TestApplyDeletesOnFlush()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // Cannot use RandomIndexWriter because we don't want to
        // ever call commit() for this test:
        AtomicInt32 docsInSegment = new AtomicInt32();
        AtomicBoolean closing = new AtomicBoolean();
        AtomicBoolean sawAfterFlush = new AtomicBoolean();
        Org.Apache.Lucene.Index.IndexWriter w = new AnonymousOrgApacheLuceneIndexIndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetRAMBufferSizeMB(0.5).SetMaxBufferedDocs(-1).SetMergePolicy(NoMergePolicy.INSTANCE).SetReaderPooling(false).SetUseCompoundFile(true), docsInSegment, sawAfterFlush);
        int id = 0;
        while (true)
        {
            StringBuilder sb = new StringBuilder();
            for (int termIDX = 0; termIDX < 100; termIDX++)
            {
                sb.Append(' ').Append(TestUtil.RandomRealisticUnicodeString(Random()));
            }

            if (id == 500)
            {
                w.DeleteDocuments(new Term("id", "0"));
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + id, Field.Store.NO));
            doc.Add(NewTextField("body", sb.ToString(), Field.Store.NO));
            w.UpdateDocument(new Term("id", "" + id), doc);
            docsInSegment.IncrementAndGet();
            // TODO: fix this test
            if (SlowFileExists(dir, "_0_1.del") || SlowFileExists(dir, "_0_1.liv"))
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: deletes created @ id=" + id);
                }

                break;
            }

            id++;
        }

        closing.Set(true);
        AssertTrue(sawAfterFlush.Get());
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneIndexIndexWriter : Org.Apache.Lucene.Index.IndexWriter
    {
        public override void DoAfterFlush()
        {
            AssertTrue("only " + docsInSegment.Get() + " in segment", closing.Get() || docsInSegment.Get() >= 7);
            docsInSegment.Set(0);
            sawAfterFlush.Set(true);
        }

        private readonly Org.Apache.Lucene.Store.Directory dir;
        private readonly Org.Apache.Lucene.Index.IndexWriterConfig conf;
        private readonly // Cannot use RandomIndexWriter because we don't want to
        // ever call commit() for this test:
        AtomicInt32 docsInSegment;
        private readonly AtomicBoolean sawAfterFlush;
        public AnonymousOrgApacheLuceneIndexIndexWriter(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig conf, // Cannot use RandomIndexWriter because we don't want to
        // ever call commit() for this test:
        AtomicInt32 docsInSegment, AtomicBoolean sawAfterFlush) : base(dir, conf)
        {
            this.dir = dir;
            this.docsInSegment = docsInSegment;
            this.sawAfterFlush = sawAfterFlush;
        }
    }

    // LUCENE-4455
    public virtual void TestDeletesCheckIndexOutput()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergePolicy(NoMergePolicy.INSTANCE);
        iwc.SetMaxBufferedDocs(2);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewField("field", "0", StringField.TYPE_NOT_STORED));
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewField("field", "1", StringField.TYPE_NOT_STORED));
        w.AddDocument(doc);
        w.Commit();
        AssertEquals(1, w.GetSegmentCount());
        w.DeleteDocuments(new Term("field", "0"));
        w.Commit();
        AssertEquals(1, w.GetSegmentCount());
        w.Dispose();
        System.IO.MemoryStream bos = new System.IO.MemoryStream(1024);
        CheckIndex checker = new CheckIndex(dir);
        checker.SetInfoStream(new System.IO.Stream(bos, false, UTF_8), false);
        CheckIndex.Status indexStatus = checker.CheckIndex(null);
        AssertTrue(indexStatus.clean);
        checker.Dispose();
        string s = bos.ToString(UTF_8);
        // Segment should have deletions:
        AssertTrue(s.Contains("has deletions"));
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        w.ForceMerge(1);
        w.Dispose();
        bos = new System.IO.MemoryStream(1024);
        checker = new CheckIndex(dir);
        checker.SetInfoStream(new System.IO.Stream(bos, false, UTF_8), false);
        indexStatus = checker.CheckIndex(null);
        AssertTrue(indexStatus.clean);
        checker.Dispose();
        s = bos.ToString(UTF_8);
        AssertFalse(s.Contains("has deletions"));
        dir.Dispose();
    }

    public virtual void TestTryDeleteDocument()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        w.AddDocument(doc);
        w.AddDocument(doc);
        w.AddDocument(doc);
        w.Dispose();
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        iwc.SetOpenMode(IndexWriterConfig.OpenMode.APPEND);
        w = new Org.Apache.Lucene.Index.IndexWriter(d, iwc);
        IndexReader r = DirectoryReader.Open(w, false, false);
        AssertTrue(w.TryDeleteDocument(r, 1) != -1);
        AssertFalse(((StandardDirectoryReader)(r)).IsCurrent());
        AssertTrue(w.TryDeleteDocument(r.Leaves()[0].Reader(), 0) != -1);
        AssertFalse(((StandardDirectoryReader)(r)).IsCurrent());
        r.Dispose();
        w.Dispose();
        r = DirectoryReader.Open(d);
        AssertEquals(2, r.NumDeletedDocs());
        AssertNotNull(MultiBits.GetLiveDocs(r));
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestNRTIsCurrentAfterDelete()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        w.AddDocument(doc);
        w.AddDocument(doc);
        w.AddDocument(doc);
        w.AddDocument(doc);
        w.AddDocument(doc);
        doc.Add(new StringField("id", "1", Field.Store.YES));
        w.AddDocument(doc);
        w.Dispose();
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetOpenMode(IndexWriterConfig.OpenMode.APPEND);
        w = new Org.Apache.Lucene.Index.IndexWriter(d, iwc);
        IndexReader r = DirectoryReader.Open(w, false, false);
        w.DeleteDocuments(new Term("id", "1"));
        IndexReader r2 = DirectoryReader.Open(w, true, true);
        AssertFalse(((StandardDirectoryReader)(r)).IsCurrent());
        AssertTrue(((StandardDirectoryReader)(r2)).IsCurrent());
        IOUtils.Dispose(r, r2, w, d);
    }

    public virtual void TestOnlyDeletesTriggersMergeOnClose()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(2);
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.SetMinMergeDocs(1);
        iwc.SetMergePolicy(mp);
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 38; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.Commit();
        for (int i = 0; i < 18; i++)
        {
            w.DeleteDocuments(new Term("id", "" + i));
        }

        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.Leaves().Count);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestOnlyDeletesTriggersMergeOnGetReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(2);
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.SetMinMergeDocs(1);
        iwc.SetMergePolicy(mp);
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 38; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.Commit();
        for (int i = 0; i < 18; i++)
        {
            w.DeleteDocuments(new Term("id", "" + i));
        }

        // First one triggers, but does not reflect, the merge:
        if (VERBOSE)
        {
            System.@out.Println("TEST: now get reader");
        }

        DirectoryReader.Open(w).Dispose();
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.Leaves().Count);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestOnlyDeletesTriggersMergeOnFlush()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(2);
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.SetMinMergeDocs(1);
        iwc.SetMergePolicy(mp);
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 38; i++)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: add doc " + i);
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        if (VERBOSE)
        {
            System.@out.Println("TEST: commit1");
        }

        w.Commit();
        // Deleting 18 out of the 20 docs in the first segment make it the same "level" as the other 9
        // which should cause a merge to kick off:
        for (int i = 0; i < 18; i++)
        {
            w.DeleteDocuments(new Term("id", "" + i));
        }

        if (VERBOSE)
        {
            System.@out.Println("TEST: commit2");
        }

        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.Leaves().Count);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestOnlyDeletesDeleteAllDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(2);
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.SetMinMergeDocs(1);
        iwc.SetMergePolicy(mp);
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 38; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.Commit();
        for (int i = 0; i < 38; i++)
        {
            w.DeleteDocuments(new Term("id", "" + i));
        }

        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(0, r.Leaves().Count);
        AssertEquals(0, r.MaxDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // Make sure merges still kick off after IW.deleteAll!
    public virtual void TestMergingAfterDeleteAll()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(2);
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.SetMinMergeDocs(1);
        iwc.SetMergePolicy(mp);
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 10; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.Commit();
        w.DeleteAll();
        for (int i = 0; i < 100; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.Leaves().Count);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}