using System.Text;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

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
        Directory dir = NewDirectory();
        IndexWriter modifier = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        FieldType custom1 = new FieldType();
        custom1.IsStored = true;
        for (int i = 0; i < keywords.Length; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", keywords[i], Field.Store.Yes));
            doc.Add(NewField("country", unindexed[i], custom1));
            doc.Add(NewTextField("contents", unstored[i], Field.Store.No));
            doc.Add(NewTextField("city", text[i], Field.Store.Yes));
            modifier.AddDocument(doc);
        }

        modifier.ForceMerge(1);
        modifier.Commit();
        Term term = new Term("city", "Amsterdam");
        long hitCount = GetHitCount(dir, term);
        AssertEquals(1, hitCount);
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now delete by term=" + term);
        }

        modifier.DeleteDocuments(term);
        modifier.Commit();
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now getHitCount");
        }

        hitCount = GetHitCount(dir, term);
        AssertEquals(0, hitCount);
        modifier.Dispose();
        dir.Dispose();
    }

    // test when delete terms only apply to disk segments
    public virtual void TestNonRAMDelete()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        iwc.MaxBufferedDocs = 2;
        IndexWriter modifier = new IndexWriter(dir, iwc);
        int id = 0;
        int value = 100;
        for (int i = 0; i < 7; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        modifier.Commit();
        AssertEquals(0, modifier.NumBufferedDocuments);
        AssertTrue(0 < modifier.SegmentCount);
        modifier.Commit();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs);
        reader.Dispose();
        modifier.DeleteDocuments(new Term("value", Convert.ToString(value)));
        modifier.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs);
        reader.Dispose();
        modifier.Dispose();
        dir.Dispose();
    }

    // test when delete terms only apply to ram segments
    public virtual void TestRAMDeletes()
    {
        for (int t = 0; t < 2; t++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: t=" + t);
            }

            Directory dir = NewDirectory();
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
            iwc.MaxBufferedDocs = 4;
            IndexWriter modifier = new IndexWriter(dir, iwc);
            int id = 0;
            int value = 100;
            AddDoc(modifier, ++id, value);
            if (0 == t)
                modifier.DeleteDocuments(new Term("value", Convert.ToString(value)));
            else
                modifier.DeleteDocuments(new TermQuery(new Term("value", Convert.ToString(value))));
            AddDoc(modifier, ++id, value);
            if (0 == t)
            {
                modifier.DeleteDocuments(new Term("value", Convert.ToString(value)));
                AssertEquals(1, modifier.BufferedDeleteTermsSize);
            }
            else
                modifier.DeleteDocuments(new TermQuery(new Term("value", Convert.ToString(value))));
            AddDoc(modifier, ++id, value);
            AssertEquals(0, modifier.SegmentCount);
            modifier.Commit();
            IndexReader reader = DirectoryReader.Open(dir);
            AssertEquals(1, reader.NumDocs);
            long hitCount = GetHitCount(dir, new Term("id", Convert.ToString(id)));
            AssertEquals(1, hitCount);
            reader.Dispose();
            modifier.Dispose();
            dir.Dispose();
        }
    }

    // test when delete terms apply to both disk and ram segments
    public virtual void TestBothDeletes()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        iwc.MaxBufferedDocs = 100;
        IndexWriter modifier = new IndexWriter(dir, iwc);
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

        modifier.DeleteDocuments(new Term("value", Convert.ToString(value)));
        modifier.Commit();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(5, reader.NumDocs);
        modifier.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    // test that batched delete terms are flushed together
    public virtual void TestBatchDeletes()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        iwc.MaxBufferedDocs = 2;
        IndexWriter modifier = new IndexWriter(dir, iwc);
        int id = 0;
        int value = 100;
        for (int i = 0; i < 7; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        modifier.Commit();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs);
        reader.Dispose();
        id = 0;
        modifier.DeleteDocuments(new Term("id", Convert.ToString(++id)));
        modifier.DeleteDocuments(new Term("id", Convert.ToString(++id)));
        modifier.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(5, reader.NumDocs);
        reader.Dispose();
        Term[] terms = new Term[3];
        for (int i = 0; i < terms.Length; i++)
        {
            terms[i] = new Term("id", Convert.ToString(++id));
        }

        modifier.DeleteDocuments(terms);
        modifier.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(2, reader.NumDocs);
        reader.Dispose();
        modifier.Dispose();
        dir.Dispose();
    }

    // test deleteAll()
    public virtual void TestDeleteAllSimple()
    {
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now start");
        }

        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        iwc.MaxBufferedDocs = 2;
        IndexWriter modifier = new IndexWriter(dir, iwc);
        int id = 0;
        int value = 100;
        for (int i = 0; i < 7; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now commit");
        }

        modifier.Commit();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs);
        reader.Dispose();
        // Add 1 doc (so we will have something buffered)
        AddDoc(modifier, 99, value);
        // Delete all
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now delete all");
        }

        modifier.DeleteAll();
        // Delete all shouldn't be on disk yet
        reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs);
        reader.Dispose();
        // Add a doc and update a doc (after the deleteAll, before the commit)
        AddDoc(modifier, 101, value);
        UpdateDoc(modifier, 102, value);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now 2nd commit");
        }

        // commit the delete all
        modifier.Commit();
        // Validate there are no docs left
        reader = DirectoryReader.Open(dir);
        AssertEquals(2, reader.NumDocs);
        reader.Dispose();
        modifier.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeleteAllNoDeadLock()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = new MockRandomMergePolicy(Random());
        RandomIndexWriter modifier = new RandomIndexWriter(Random(), dir, iwc);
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
        while (!doneLatch.Await(1, TimeUnit.Milliseconds))
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: now deleteAll");
            }

            modifier.DeleteAll();
            if (Verbose)
            {
                JavaSystem.Out.Println("del all");
            }
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now final deleteAll");
        }

        modifier.DeleteAll();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now close");
        }

        modifier.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: got reader=" + reader);
        }

        AssertEquals(0, reader.MaxDoc);
        AssertEquals(0, reader.NumDocs);
        AssertEquals(0, reader.NumDeletedDocs, 0);
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            int id = offset * 1000;
            int value = 100;
            try
            {
                latch.Await();
                for (int j = 0; j < 1000; j++)
                {
                    Document doc = new Document();
                    doc.Add(NewTextField("content", "aaa", Field.Store.No));
                    doc.Add(NewStringField("id", Convert.ToString(id++), Field.Store.Yes));
                    doc.Add(NewStringField("value", Convert.ToString(value), Field.Store.No));
                    doc.Add(new NumericDocValuesField("dv", value));
                    modifier.AddDocument(doc);
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("\tThread[" + offset + "]: add doc: " + id);
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
            finally
            {
                doneLatch.CountDown();
                if (Verbose)
                {
                    JavaSystem.Out.Println("\tThread[" + offset + "]: done indexing");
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        iwc.MaxBufferedDocs = 2;
        IndexWriter modifier = new IndexWriter(dir, iwc);
        int id = 0;
        int value = 100;
        for (int i = 0; i < 7; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        modifier.Commit();
        AddDoc(modifier, ++id, value);
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs);
        reader.Dispose();
        // Delete all
        modifier.DeleteAll();
        // Roll it back
        modifier.Rollback();
        // Validate that the docs are still there
        reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs);
        reader.Dispose();
        dir.Dispose();
    }

    // test deleteAll() w/ near real-time reader
    public virtual void TestDeleteAllNRT()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        iwc.MaxBufferedDocs = 2;
        IndexWriter modifier = new IndexWriter(dir, iwc);
        int id = 0;
        int value = 100;
        for (int i = 0; i < 7; i++)
        {
            AddDoc(modifier, ++id, value);
        }

        modifier.Commit();
        IndexReader reader = DirectoryReader.Open(modifier);
        AssertEquals(7, reader.NumDocs);
        reader.Dispose();
        AddDoc(modifier, ++id, value);
        AddDoc(modifier, ++id, value);
        // Delete all
        modifier.DeleteAll();
        reader = DirectoryReader.Open(modifier);
        AssertEquals(0, reader.NumDocs);
        reader.Dispose();
        // Roll it back
        modifier.Rollback();
        // Validate that the docs are still there
        reader = DirectoryReader.Open(dir);
        AssertEquals(7, reader.NumDocs);
        reader.Dispose();
        dir.Dispose();
    }

    // Verify that we can call deleteAll repeatedly without leaking field numbers such that we trigger
    // OOME
    // on creation of FieldInfos. See https://issues.apache.org/jira/browse/LUCENE-9617
    [Monster("Takes 1-2 minutes but writes tons of files to disk.")]
    public virtual void TestDeleteAllRepeated()
    {
        int breakingFieldCount = 50000000;
        using (Directory dir = FSDirectory.Open(CreateTempDir()))
        {
            // Avoid flushing until the end of the test to save time.
            IndexWriterConfig conf = NewIndexWriterConfig();
            conf.MaxBufferedDocs = 1000;
            conf.RAMBufferSizeMB = 1000;
            conf.RAMPerThreadHardLimitMB = 1000;
            conf.IsCheckPendingFlushOnUpdate = false;
            using (IndexWriter modifier = new IndexWriter(dir, conf))
            {
                Document document = new Document();
                int fieldsPerDoc = 1000;
                for (int i = 0; i < fieldsPerDoc; i++)
                {
                    document.Add(new StoredField("field" + i, ""));
                }

                AtomicInt64 numFields = new AtomicInt64(0);
                IList<ThreadWrapper> threads = new List<ThreadWrapper>();
                int nThreads = AtLeast(8);
                for (int i = 0; i < nThreads; i++)
                {
                    ThreadWrapper t = new ThreadWrapper(() =>
                    {
                        try
                        {
                            while (numFields.GetAndAdd(fieldsPerDoc) < breakingFieldCount)
                            {
                                modifier.AddDocument(document);
                                modifier.DeleteAll();
                            }
                        }
                        catch (IOException e)
                        {
                            throw new IOException(nameof(IOException), e);
                        }
                    });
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

    private void UpdateDoc(IndexWriter modifier, int id, int value)
    {
        Document doc = new Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.No));
        doc.Add(NewStringField("id", Convert.ToString(id), Field.Store.Yes));
        doc.Add(NewStringField("value", Convert.ToString(value), Field.Store.No));
        doc.Add(new NumericDocValuesField("dv", value));
        modifier.UpdateDocument(new Term("id", Convert.ToString(id)), doc);
    }

    private void AddDoc(IndexWriter modifier, int id, int value)
    {
        Document doc = new Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.No));
        doc.Add(NewStringField("id", Convert.ToString(id), Field.Store.Yes));
        doc.Add(NewStringField("value", Convert.ToString(value), Field.Store.No));
        doc.Add(new NumericDocValuesField("dv", value));
        modifier.AddDocument(doc);
    }

    private long GetHitCount(Directory dir, Term term)
    {
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        long hitCount = searcher.Search(new TermQuery(term), 1000).TotalHits.Value;
        reader.Dispose();
        return hitCount;
    }

    // TODO: can we fix MockDirectoryWrapper disk full checking to be more efficient (not recompute on
    // every write)?
    [Nightly]
    public virtual void TestDeletesOnDiskFull()
    {
        DoTestOperationsOnDiskFull(false);
    }

    // TODO: can we fix MockDirectoryWrapper disk full checking to be more efficient (not recompute on
    // every write)?
    [Nightly]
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
        IndexWriter writer = new IndexWriter(startDir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        for (int i = 0; i < 157; i++)
        {
            Document d = new Document();
            d.Add(NewStringField("id", Convert.ToString(i), Field.Store.Yes));
            d.Add(NewTextField("content", "aaa " + i, Field.Store.No));
            d.Add(new NumericDocValuesField("dv", i));
            writer.AddDocument(d);
        }

        writer.Dispose();
        long diskUsage = startDir.SizeInBytes();
        long diskFree = diskUsage + 10;
        IOException err = null;
        bool done = false;
        // Iterate w/ ever-increasing free disk space:
        while (!done)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: cycle");
            }

            MockDirectoryWrapper dir = new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(startDir));
            dir.SetAllowRandomFileNotFoundException(false);
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
            iwc.MaxBufferedDocs = 1000;
            iwc.MergeScheduler = new ConcurrentMergeScheduler();
            IndexWriter modifier = new IndexWriter(dir, iwc);
            ((ConcurrentMergeScheduler)modifier.Config.MergeScheduler).SetSuppressExceptions();
            // For each disk size, first try to commit against
            // dir that will hit random IOExceptions & disk
            // full; after, give it infinite disk space & turn
            // off random IOExceptions & retry w/ same reader:
            bool success = false;
            for (int x = 0; x < 2; x++)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: x=" + x);
                }

                double rate = 0.1;
                double diskRatio = ((double)diskFree) / diskUsage;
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

                    if (Verbose)
                    {
                        JavaSystem.Out.Println("\ncycle: " + diskFree + " bytes");
                    }

                    testName = "disk full during reader.close() @ " + thisDiskFree + " bytes";
                    dir.SetRandomIOExceptionRateOnOpen(Random().NextDouble() * 0.01);
                }
                else
                {
                    thisDiskFree = 0;
                    rate = 0.0;
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("\ncycle: same writer: unlimited disk space");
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
                                Document d = new Document();
                                d.Add(NewStringField("id", Convert.ToString(i), Field.Store.Yes));
                                d.Add(NewTextField("content", "bbb " + i, Field.Store.No));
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
                            throw (IOException)ise.GetCause();
                        }
                    }

                    success = true;
                    if (0 == x)
                    {
                        done = true;
                    }
                }
                catch (IOException e)
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  hit IOException: " + e);
                        e.PrintStackTrace(JavaSystem.Out);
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
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: now rollback");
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
                catch (IOException e)
                {
                    e.PrintStackTrace();
                    Fail(testName + ":exception when creating IndexReader after disk full during close: " + e);
                }

                IndexSearcher searcher = NewSearcher(newReader);
                ScoreDoc[] hits = null;
                try
                {
                    hits = searcher.Search(new TermQuery(searchTerm), 1000).ScoreDocs;
                }
                catch (IOException e)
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

    [Fact(Skip = "Disabled by java lucene maintainers")]
    // This test tests that buffered deletes are cleared when
    // an Exception is hit during flush.
    public virtual void TestErrorAfterApplyDeletes()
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
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        iwc.ReaderPooling = false;
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter modifier = new IndexWriter(dir, iwc);
        dir.FailOn(failure.Reset());
        FieldType custom1 = new FieldType();
        custom1.IsStored = true;
        for (int i = 0; i < keywords.Length; i++)
        {
            Document subdoc = new Document();
            subdoc.Add(NewStringField("id", keywords[i], Field.Store.Yes));
            subdoc.Add(NewField("country", unindexed[i], custom1));
            subdoc.Add(NewTextField("contents", unstored[i], Field.Store.No));
            subdoc.Add(NewTextField("city", text[i], Field.Store.Yes));
            modifier.AddDocument(subdoc);
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now full merge");
        }

        modifier.ForceMerge(1);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now commit");
        }

        modifier.Commit();
        Term term = new Term("city", "Amsterdam");
        long hitCount = GetHitCount(dir, term);
        AssertEquals(1, hitCount);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: delete term=" + term);
        }

        modifier.DeleteDocuments(term);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: add empty doc");
        }

        Document doc = new Document();
        modifier.AddDocument(doc);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now commit for failure");
        }

        Exception expected = ExpectThrows<Exception>(typeof(Exception), () => modifier.Commit());
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: hit exc:");
            expected.PrintStackTrace(JavaSystem.Out);
        }

        bool writerClosed;
        try
        {
            modifier.Commit();
            writerClosed = false;
        }
        catch (InvalidOperationException)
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
            thread = Thread.CurrentThread;
            sawMaybe = false;
            failed = false;
            return this;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (Thread.CurrentThread != thread)
            {
                // don't fail during merging
                return;
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("FAIL EVAL:");
            }

            new Exception().PrintStackTrace(JavaSystem.Out);
            if (sawMaybe && !failed)
            {
                bool seen = CallStackContainsAnyOf("ApplyDeletesAndUpdates", "SlowFileExists");
                if (!seen)
                {
                    // Only fail once we are no longer in applyDeletes
                    failed = true;
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: mock failure: now fail");
                        new Exception().PrintStackTrace(JavaSystem.Out);
                    }

                    throw new Exception("fail after applyDeletes");
                }
            }

            if (!failed)
            {
                if (CallStackContainsAnyOf("ApplyDeletesAndUpdates"))
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: mock failure: saw applyDeletes");
                        new Exception().PrintStackTrace(JavaSystem.Out);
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
        IndexWriter modifier = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        modifier.Commit();
        dir.FailOn(failure.Reset());
        FieldType custom1 = new FieldType();
        custom1.IsStored = true;
        for (int i = 0; i < keywords.Length; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", keywords[i], Field.Store.Yes));
            doc.Add(NewField("country", unindexed[i], custom1));
            doc.Add(NewTextField("contents", unstored[i], Field.Store.No));
            doc.Add(NewTextField("city", text[i], Field.Store.Yes));
            try
            {
                modifier.AddDocument(doc);
            }
            catch (IOException io)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: got expected exc:");
                    io.PrintStackTrace(JavaSystem.Out);
                }

                break;
            }
        }

        AssertTrue(modifier.IsDeleterClosed);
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
                throw new IOException("fail in add doc");
            }
        }
    }

    public virtual void TestDeleteNullQuery()
    {
        Directory dir = NewDirectory();
        IndexWriter modifier = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        for (int i = 0; i < 5; i++)
        {
            AddDoc(modifier, i, 2 * i);
        }

        modifier.DeleteDocuments(new TermQuery(new Term("nada", "nada")));
        modifier.Commit();
        AssertEquals(5, modifier.GetDocStats().NumDocs);
        modifier.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeleteAllSlowly()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int NUM_DOCS = AtLeast(1000);
        IList<int> ids = new List<int>(NUM_DOCS);
        for (int id = 0; id < NUM_DOCS; id++)
        {
            ids.Add(id);
        }

        Collections.Shuffle(ids, Random());
        foreach (int id in ids)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + id, Field.Store.No));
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
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: delete id=" + ids[upto]);
                }

                w.DeleteDocuments(new Term("id", "" + ids[upto++]));
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: now open reader");
            }

            IndexReader r = w.GetReader();
            AssertEquals(NUM_DOCS - upto, r.NumDocs);
            r.Dispose();
        }

        w.Dispose();
        dir.Dispose();
    }

    // TODO: this test can hit pathological cases (IW settings?) where it runs for far too long
    [Nightly]
    public virtual void TestIndexingThenDeleting()
    {
        // TODO: move this test to its own class and just @SuppressCodecs?
        // TODO: is it enough to just use newFSDirectory?
        string fieldFormat = TestUtil.GetPostingsFormat("field");
        AssumeFalse("This test cannot run with SimpleText codec", fieldFormat.Equals("SimpleText"));
        AssumeFalse("This test cannot run with Direct codec", fieldFormat.Equals("Direct"));
        Random r = Random();
        Directory dir = NewDirectory();
        // note this test explicitly disables payloads
        Analyzer analyzer = new AnonymousAnalyzer();
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.RAMBufferSizeMB = 4.0;
        iwc.MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush;
        IndexWriter w = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(NewTextField("field", "go 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19 20", Field.Store.No));
        int num = AtLeast(1);
        for (int iter = 0; iter < num; iter++)
        {
            int count = 0;
            bool doIndexing = r.NextBoolean();
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: iter doIndexing=" + doIndexing);
            }

            if (doIndexing)
            {
                // Add docs until a flush is triggered
                int startFlushCount = w.FlushCount;
                while (w.FlushCount == startFlushCount)
                {
                    w.AddDocument(doc);
                    count++;
                }
            }
            else
            {
                // Delete docs until a flush is triggered
                int startFlushCount = w.FlushCount;
                while (w.FlushCount == startFlushCount)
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
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.Whitespace, true));
        }
    }

    // LUCENE-3340: make sure deletes that we don't apply
    // during flush (ie are just pushed into the stream) are
    // in fact later flushed due to their RAM usage:
    public virtual void TestFlushPushedDeletesByRAM()
    {
        Directory dir = NewDirectory();
        // Cannot use RandomIndexWriter because we don't want to
        // ever call commit() for this test:
        // note: tiny RAM buffer used, as with a 1MB buffer the test is too slow (flush @ 128,999)
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance);
        iwc.RAMBufferSizeMB = 0.5F;
        iwc.MaxBufferedDocs = 1000;
        iwc.ReaderPooling = false;
        IndexWriter w = new IndexWriter(dir, iwc);
        int count = 0;
        while (true)
        {
            Document doc = new Document();
            doc.Add(new StringField("id", count + "", Field.Store.No));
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
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: deletes created @ count=" + count);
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
    [Nightly]
    public virtual void TestApplyDeletesOnFlush()
    {
        Directory dir = NewDirectory();
        // Cannot use RandomIndexWriter because we don't want to
        // ever call commit() for this test:
        AtomicInt32 docsInSegment = new AtomicInt32();
        AtomicBoolean closing = new AtomicBoolean();
        AtomicBoolean sawAfterFlush = new AtomicBoolean();
        // always use CFS so we don't use tons of file handles in the test
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance);
        iwc.RAMBufferSizeMB = 0.5;
        iwc.MaxBufferedDocs = -1;
        iwc.ReaderPooling = false;
        iwc.UseCompoundFile = true;
        IndexWriter w = new AnonymousIndexWriter(dir, iwc, docsInSegment, sawAfterFlush, closing);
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

            Document doc = new Document();
            doc.Add(NewStringField("id", "" + id, Field.Store.No));
            doc.Add(NewTextField("body", sb.ToString(), Field.Store.No));
            w.UpdateDocument(new Term("id", "" + id), doc);
            docsInSegment.IncrementAndGet();
            // TODO: fix this test
            if (SlowFileExists(dir, "_0_1.del") || SlowFileExists(dir, "_0_1.liv"))
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: deletes created @ id=" + id);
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

    private sealed class AnonymousIndexWriter : IndexWriter
    {
        protected override void DoAfterFlush()
        {
            AssertTrue("only " + docsInSegment.Get() + " in segment", closing.Get() || docsInSegment.Get() >= 7);
            docsInSegment.Set(0);
            sawAfterFlush.Set(true);
        }

        private readonly // Cannot use RandomIndexWriter because we don't want to
        // ever call commit() for this test:
        AtomicInt32 docsInSegment;
        private readonly AtomicBoolean sawAfterFlush;
        private readonly AtomicBoolean closing;

        public AnonymousIndexWriter(Directory dir, IndexWriterConfig conf, // ever call commit() for this test:
        AtomicInt32 docsInSegment, AtomicBoolean sawAfterFlush, AtomicBoolean closing) : base(dir, conf)
        {
            this.docsInSegment = docsInSegment;
            this.sawAfterFlush = sawAfterFlush;
            this.closing = closing;
        }
    }

    // LUCENE-4455
    public virtual void TestDeletesCheckIndexOutput()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NoMergePolicy.Instance;
        iwc.MaxBufferedDocs = 2;
        IndexWriter w = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(NewField("field", "0", StringField.TypeNotStored));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(NewField("field", "1", StringField.TypeNotStored));
        w.AddDocument(doc);
        w.Commit();
        AssertEquals(1, w.SegmentCount);
        w.DeleteDocuments(new Term("field", "0"));
        w.Commit();
        AssertEquals(1, w.SegmentCount);
        w.Dispose();
        MemoryStream bos = new MemoryStream(1024);
        CheckIndex checker = new CheckIndex(dir);
        checker.SetInfoStream(new StreamWriter(bos, Encoding.UTF8).WithFlush(), false);
        CheckIndex.Status indexStatus = checker.DoCheckIndex(null);
        AssertTrue(indexStatus.Clean);
        checker.Dispose();
        string s = bos.ToString(Encoding.UTF8);
        // Segment should have deletions:
        AssertTrue(s.Contains("has deletions"));
        iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        w = new IndexWriter(dir, iwc);
        w.ForceMerge(1);
        w.Dispose();
        bos = new MemoryStream(1024);
        checker = new CheckIndex(dir);
        checker.SetInfoStream(new StreamWriter(bos, Encoding.UTF8), false);
        indexStatus = checker.DoCheckIndex(null);
        AssertTrue(indexStatus.Clean);
        checker.Dispose();
        s = bos.ToString(Encoding.UTF8);
        AssertFalse(s.Contains("has deletions"));
        dir.Dispose();
    }

    public virtual void TestTryDeleteDocument()
    {
        Directory d = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter w = new IndexWriter(d, iwc);
        Document doc = new Document();
        w.AddDocument(doc);
        w.AddDocument(doc);
        w.AddDocument(doc);
        w.Dispose();
        iwc = new IndexWriterConfig(new MockAnalyzer(Random())) { MergePolicy = NoMergePolicy.Instance };
        iwc.OpenMode = OpenMode.Append;
        w = new IndexWriter(d, iwc);
        IndexReader r = DirectoryReader.Open(w, false, false);
        AssertTrue(w.TryDeleteDocument(r, 1) != -1);
        AssertFalse(((StandardDirectoryReader)r).IsCurrent());
        AssertTrue(w.TryDeleteDocument(r.Leaves[0].Reader, 0) != -1);
        AssertFalse(((StandardDirectoryReader)r).IsCurrent());
        r.Dispose();
        w.Dispose();
        r = DirectoryReader.Open(d);
        AssertEquals(2, r.NumDeletedDocs);
        AssertNotNull(MultiBits.GetLiveDocs(r));
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestNRTIsCurrentAfterDelete()
    {
        Directory d = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter w = new IndexWriter(d, iwc);
        Document doc = new Document();
        w.AddDocument(doc);
        w.AddDocument(doc);
        w.AddDocument(doc);
        w.AddDocument(doc);
        w.AddDocument(doc);
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        w.AddDocument(doc);
        w.Dispose();
        iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Append;
        w = new IndexWriter(d, iwc);
        IndexReader r = DirectoryReader.Open(w, false, false);
        w.DeleteDocuments(new Term("id", "1"));
        IndexReader r2 = DirectoryReader.Open(w, true, true);
        AssertFalse(((StandardDirectoryReader)r).IsCurrent());
        AssertTrue(((StandardDirectoryReader)r2).IsCurrent());
        IOUtils.Dispose(r, r2, w, d);
    }

    public virtual void TestOnlyDeletesTriggersMergeOnClose()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.MinMergeDocs = 1;
        iwc.MergePolicy = mp;
        iwc.MergeScheduler = new SerialMergeScheduler();
        IndexWriter w = new IndexWriter(dir, iwc);
        for (int i = 0; i < 38; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.No));
            w.AddDocument(doc);
        }

        w.Commit();
        for (int i = 0; i < 18; i++)
        {
            w.DeleteDocuments(new Term("id", "" + i));
        }

        w.Dispose();
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.Leaves.Count);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestOnlyDeletesTriggersMergeOnGetReader()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.MinMergeDocs = 1;
        iwc.MergePolicy = mp;
        iwc.MergeScheduler = new SerialMergeScheduler();
        IndexWriter w = new IndexWriter(dir, iwc);
        for (int i = 0; i < 38; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.No));
            w.AddDocument(doc);
        }

        w.Commit();
        for (int i = 0; i < 18; i++)
        {
            w.DeleteDocuments(new Term("id", "" + i));
        }

        // First one triggers, but does not reflect, the merge:
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now get reader");
        }

        DirectoryReader.Open(w).Dispose();
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.Leaves.Count);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestOnlyDeletesTriggersMergeOnFlush()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.MinMergeDocs = 1;
        iwc.MergePolicy = mp;
        iwc.MergeScheduler = new SerialMergeScheduler();
        IndexWriter w = new IndexWriter(dir, iwc);
        for (int i = 0; i < 38; i++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: add doc " + i);
            }

            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.No));
            w.AddDocument(doc);
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: commit1");
        }

        w.Commit();
        // Deleting 18 out of the 20 docs in the first segment make it the same "level" as the other 9
        // which should cause a merge to kick off:
        for (int i = 0; i < 18; i++)
        {
            w.DeleteDocuments(new Term("id", "" + i));
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: commit2");
        }

        w.Dispose();
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.Leaves.Count);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestOnlyDeletesDeleteAllDocs()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.MinMergeDocs = 1;
        iwc.MergePolicy = mp;
        iwc.MergeScheduler = new SerialMergeScheduler();
        IndexWriter w = new IndexWriter(dir, iwc);
        for (int i = 0; i < 38; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.No));
            w.AddDocument(doc);
        }

        w.Commit();
        for (int i = 0; i < 38; i++)
        {
            w.DeleteDocuments(new Term("id", "" + i));
        }

        DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(0, r.Leaves.Count);
        AssertEquals(0, r.MaxDoc);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // Make sure merges still kick off after IW.deleteAll!
    public virtual void TestMergingAfterDeleteAll()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.MinMergeDocs = 1;
        iwc.MergePolicy = mp;
        iwc.MergeScheduler = new SerialMergeScheduler();
        IndexWriter w = new IndexWriter(dir, iwc);
        for (int i = 0; i < 10; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.No));
            w.AddDocument(doc);
        }

        w.Commit();
        w.DeleteAll();
        for (int i = 0; i < 100; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.No));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.Leaves.Count);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private static Document SoftUpdateDoc(Term term)
    {
        Document doc = new Document();
        doc.Add(new StringField("id", term.Bytes, Field.Store.No));
        return doc;
    }

    private static Term BigTerm(int len)
    {
        byte[] bytes = new byte[len];
        Arrays.Fill(bytes, (byte)'x');
        return new Term("id", new BytesRef(bytes));
    }

    /// <summary>
    /// Buffered soft updates must be applied at a hard limit even with a huge RAM buffer.
    /// </summary>
    public virtual void TestSoftUpdateBufferHardLimit()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = new IndexWriterConfig()
            {
                RAMBufferSizeMB = 1000,
                MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush,
                SoftDeletesField = "soft",
                MergePolicy = NoMergePolicy.Instance
            };
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                long limit = 256 * 1024;
                Volatile.Write(ref w.docWriter.flushControl.maxDeleteBytes, limit);
                Term term = BigTerm(1024);
                Document doc = SoftUpdateDoc(term);
                long max = 0;
                for (int i = 0; i < 2000; i++)
                {
                    w.SoftUpdateDocument(term, doc, new NumericDocValuesField("soft", 1));
                    max = Math.Max(max, w.docWriter.flushControl.DeleteBytesUsed);
                }
                // allow slack for the update that crosses the limit and for block granularity
                AssertTrue("max delete bytes " + max, max < limit + 128 * 1024);
            }
        }
    }

    /// <summary>
    /// Indexing must stall, not overflow, if deletes hit the hard limit during a full flush.
    /// </summary>
    public virtual void TestSoftUpdateBufferHardLimitDuringFullFlush()
    {
        CountDownLatch entered = new CountDownLatch(1);
        CountDownLatch release = new CountDownLatch(1);
        AtomicBoolean hold = new AtomicBoolean();
        CountDownLatch stalled = new CountDownLatch(1);
        InfoStream stallListener = new AnonymousInfoStream(stalled);
        using (Directory dir = new AnonymousFilterDirectory(hold, entered, release))
        {
            IndexWriterConfig iwc = new IndexWriterConfig()
            {
                RAMBufferSizeMB = 1000,
                InfoStream = stallListener,
                SoftDeletesField = "soft",
                MergePolicy = NoMergePolicy.Instance
            };
            IndexWriter w = new IndexWriter(dir, iwc);
            Term term = BigTerm(1024);
            Document doc = SoftUpdateDoc(term);
            w.AddDocument(doc);
            Volatile.Write(ref w.docWriter.flushControl.maxDeleteBytes, 256 * 1024);
            hold.Set(true);
            ThreadWrapper flusher = new ThreadWrapper(() =>
            {
                w.Flush();
            }, "held-full-flush");
            flusher.Start();
            AssertTrue(entered.Await(30, TimeUnit.Seconds));
            AtomicInt32 done = new AtomicInt32();
            ThreadWrapper indexer = new ThreadWrapper(() =>
            {
                for (int i = 0; i < 2000; i++)
                {
                    w.SoftUpdateDocument(term, doc, new NumericDocValuesField("soft", 1));
                    done.IncrementAndGet();
                }
            });
            indexer.Start();
            AssertTrue("indexing never stalled", stalled.Await(30, TimeUnit.Seconds));
            AssertTrue(done.Get() < 2000);
            AssertTrue(w.docWriter.flushControl.DeleteBytesUsed < 512 * 1024);
            release.CountDown();
            flusher.Join();
            indexer.Join();
            AssertEquals(2000, done.Get());
            w.Rollback();
        }
    }

    private sealed class AnonymousInfoStream(CountDownLatch stalled) : InfoStream
    {
        public override void Message(string component, string message)
        {
            if (message.Contains("now stalling flushes"))
            {
                stalled.CountDown();
            }
        }

        public override bool IsEnabled(string component)
        {
            return "DWFC".Equals(component);
        }

        public override void Dispose()
        {
        }
    }

    private sealed class AnonymousFilterDirectory(AtomicBoolean hold, CountDownLatch entered, CountDownLatch release) : FilterDirectory(NewDirectory())
    {
        public override IndexOutput CreateOutput(string name, IOContext context)
        {
            if (Thread.CurrentThread.GetName().Equals("held-full-flush") && hold.CompareAndSet(true, false))
            {
                entered.CountDown();
                try
                {
                    release.Await();
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    throw new Exception(e.Message, e);
                }
            }

            return base.CreateOutput(name, context);
        }
    }
}
