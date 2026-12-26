using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Tests.Store.MockDirectoryWrapper;

namespace Lucene.Index;

[SuppressCodecs("SimpleText")]
public class TestIndexWriterReader : LuceneTestCase
{
    private readonly int numThreads = TestNightly ? 5 : 2;
    public static int Count(Term t, IndexReader r)
    {
        int count = 0;
        PostingsEnum td = TestUtil.Docs(Random(), r, t.Field, new BytesRef(t.Text), null, 0);
        if (td != null)
        {
            IBits liveDocs = MultiBits.GetLiveDocs(r);
            while (td.NextDoc() != DocIdSetIterator.NoMoreDocs)
            {
                _ = td.DocID;
                if (liveDocs == null || liveDocs[td.DocID])
                {
                    count++;
                }
            }
        }

        return count;
    }

    public virtual void TestAddCloseOpen()
    {
        // Can't use assertNoDeletes: this test pulls a non-NRT
        // reader in the end:
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir1, iwc);
        for (int i = 0; i < 97; i++)
        {
            DirectoryReader subreader = DirectoryReader.Open(writer);
            if (i == 0)
            {
                writer.AddDocument(DocHelper.CreateDocument(i, "x", 1 + Random().NextInt(5)));
            }
            else
            {
                int previous = Random().NextInt(i);
                // a check if the reader is current here could fail since there might be
                // merges going on.
                switch (Random().NextInt(5))
                {
                    case 0:
                    case 1:
                    case 2:
                        writer.AddDocument(DocHelper.CreateDocument(i, "x", 1 + Random().NextInt(5)));
                        break;
                    case 3:
                        writer.UpdateDocument(new Term("id", "" + previous), DocHelper.CreateDocument(previous, "x", 1 + Random().NextInt(5)));
                        break;
                    case 4:
                        writer.DeleteDocuments(new Term("id", "" + previous));
                        break;
                }
            }

            AssertFalse(subreader.IsCurrent());
            subreader.Dispose();
        }

        // make sure all merging is done etc.
        writer.ForceMerge(1);
        DirectoryReader reader = DirectoryReader.Open(writer);
        // no changes that are not visible to the reader
        writer.Commit();
        // A commit is now seen as a change to an NRT reader:
        AssertFalse(reader.IsCurrent());
        reader.Dispose();
        reader = DirectoryReader.Open(writer);
        AssertTrue(reader.IsCurrent());
        writer.Dispose();
        AssertTrue(reader.IsCurrent());
        iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        writer = new IndexWriter(dir1, iwc);
        AssertTrue(reader.IsCurrent());
        writer.AddDocument(DocHelper.CreateDocument(1, "x", 1 + Random().NextInt(5)));
        // segments in ram but IW is different to the readers one
        AssertTrue(reader.IsCurrent());
        writer.Dispose();
        // segments written
        AssertFalse(reader.IsCurrent());
        reader.Dispose();
        dir1.Dispose();
    }

    public virtual void TestUpdateDocument()
    {
        bool doFullMerge = true;
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance);
        if (iwc.MaxBufferedDocs < 20)
        {
            iwc.MaxBufferedDocs = 20;
        }

        // no merging
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: make index");
        }

        IndexWriter writer = new IndexWriter(dir1, iwc);
        // create the index
        CreateIndexNoClose(!doFullMerge, "index1", writer);
        // writer.flush(false, true, true);
        // get a reader
        DirectoryReader r1 = DirectoryReader.Open(writer);
        AssertTrue(r1.IsCurrent());
        string id10 = r1.GetStoredFields().GetDocument(10).GetField("id").StringValue;
        Document newDoc = r1.GetStoredFields().GetDocument(10);
        newDoc.RemoveField("id");
        newDoc.Add(new Field("id", Convert.ToString(8000), DocHelper.StringTypeStoredWithTvs));
        writer.UpdateDocument(new Term("id", id10), newDoc);
        AssertFalse(r1.IsCurrent());
        JavaSystem.Out.Println("TEST: now get reader");
        DirectoryReader r2 = DirectoryReader.Open(writer);
        AssertTrue(r2.IsCurrent());
        AssertEquals(0, Count(new Term("id", id10), r2));
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: verify id");
        }

        AssertEquals(1, Count(new Term("id", Convert.ToString(8000)), r2));
        r1.Dispose();
        AssertTrue(r2.IsCurrent());
        writer.Dispose();
        // writer.close wrote a new commit
        AssertFalse(r2.IsCurrent());
        DirectoryReader r3 = DirectoryReader.Open(dir1);
        AssertTrue(r3.IsCurrent());
        AssertFalse(r2.IsCurrent());
        AssertEquals(0, Count(new Term("id", id10), r3));
        AssertEquals(1, Count(new Term("id", Convert.ToString(8000)), r3));
        writer = new IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(NewTextField("field", "a b c", Field.Store.No));
        writer.AddDocument(doc);
        AssertFalse(r2.IsCurrent());
        AssertTrue(r3.IsCurrent());
        writer.Dispose();
        AssertFalse(r2.IsCurrent());
        AssertTrue(!r3.IsCurrent());
        r2.Dispose();
        r3.Dispose();
        dir1.Dispose();
    }

    public virtual void TestIsCurrent()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(NewTextField("field", "a b c", Field.Store.No));
        writer.AddDocument(doc);
        writer.Dispose();
        iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        writer = new IndexWriter(dir, iwc);
        doc = new Document();
        doc.Add(NewTextField("field", "a b c", Field.Store.No));
        DirectoryReader nrtReader = DirectoryReader.Open(writer);
        AssertTrue(nrtReader.IsCurrent());
        writer.AddDocument(doc);
        // should see the changes
        AssertFalse(nrtReader.IsCurrent());
        // make sure we don't have a merge going on
        writer.ForceMerge(1);
        AssertFalse(nrtReader.IsCurrent());
        nrtReader.Dispose();
        DirectoryReader dirReader = DirectoryReader.Open(dir);
        nrtReader = DirectoryReader.Open(writer);
        AssertTrue(dirReader.IsCurrent());
        // nothing was committed yet so we are still current
        AssertTrue(nrtReader.IsCurrent());
        // sees the actual document added
        AssertEquals(2, nrtReader.MaxDoc);
        AssertEquals(1, dirReader.MaxDoc);
        // close is actually a commit both should see the changes
        writer.Dispose();
        AssertFalse(nrtReader.IsCurrent());
        AssertFalse(dirReader.IsCurrent()); // this reader has been opened before the writer was closed / committed
        dirReader.Dispose();
        nrtReader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test using IW.addIndexes
    /// </summary>
    public virtual void TestAddIndexes()
    {
        bool doFullMerge = false;
        Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance);
        iwc.MaxFullFlushMergeWaitMillis = 0;
        if (iwc.MaxBufferedDocs < 20)
        {
            iwc.MaxBufferedDocs = 20;
        }

        IndexWriter writer = new IndexWriter(dir1, iwc);
        // create the index
        CreateIndexNoClose(!doFullMerge, "index1", writer);
        writer.Flush(false, true);
        // create a 2nd index
        Directory dir2 = NewDirectory();
        IndexWriter writer2 = new IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random())));
        CreateIndexNoClose(!doFullMerge, "index2", writer2);
        writer2.Dispose();
        DirectoryReader r0 = DirectoryReader.Open(writer);
        AssertTrue(r0.IsCurrent());
        writer.AddIndexes(dir2);
        AssertFalse(r0.IsCurrent());
        r0.Dispose();
        DirectoryReader r1 = DirectoryReader.Open(writer);
        AssertTrue(r1.IsCurrent());
        writer.Commit();
        // A commit is seen as a change to NRT reader:
        AssertFalse(r1.IsCurrent());
        AssertEquals(200, r1.MaxDoc);
        int index2df = r1.GetDocFreq(new Term("indexname", "index2"));
        AssertEquals(100, index2df);
        // verify the docs are from different indexes
        Document doc5 = r1.GetStoredFields().GetDocument(5);
        AssertEquals("index1", doc5["indexname"]);
        Document doc150 = r1.GetStoredFields().GetDocument(150);
        AssertEquals("index2", doc150["indexname"]);
        r1.Dispose();
        writer.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestAddIndexes2()
    {
        bool doFullMerge = false;
        Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxFullFlushMergeWaitMillis = 0;
        IndexWriter writer = new IndexWriter(dir1, iwc);
        // create a 2nd index
        Directory dir2 = NewDirectory();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.MaxFullFlushMergeWaitMillis = 0;
        IndexWriter writer2 = new IndexWriter(dir2, iwc1);
        CreateIndexNoClose(!doFullMerge, "index2", writer2);
        writer2.Dispose();
        writer.AddIndexes(dir2);
        writer.AddIndexes(dir2);
        writer.AddIndexes(dir2);
        writer.AddIndexes(dir2);
        writer.AddIndexes(dir2);
        IndexReader r1 = DirectoryReader.Open(writer);
        AssertEquals(500, r1.MaxDoc);
        r1.Dispose();
        writer.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    /// <summary>
    /// Deletes using IW.deleteDocuments
    /// </summary>
    public virtual void TestDeleteFromIndexWriter()
    {
        bool doFullMerge = true;
        Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxFullFlushMergeWaitMillis = 0;
        IndexWriter writer = new IndexWriter(dir1, iwc);
        // create the index
        CreateIndexNoClose(!doFullMerge, "index1", writer);
        writer.Flush(false, true);
        // get a reader
        IndexReader r1 = DirectoryReader.Open(writer);
        string id10 = r1.GetStoredFields().GetDocument(10).GetField("id").StringValue;
        // deleted IW docs should not show up in the next getReader
        writer.DeleteDocuments(new Term("id", id10));
        IndexReader r2 = DirectoryReader.Open(writer);
        AssertEquals(1, Count(new Term("id", id10), r1));
        AssertEquals(0, Count(new Term("id", id10), r2));
        string id50 = r1.GetStoredFields().GetDocument(50).GetField("id").StringValue;
        AssertEquals(1, Count(new Term("id", id50), r1));
        writer.DeleteDocuments(new Term("id", id50));
        IndexReader r3 = DirectoryReader.Open(writer);
        AssertEquals(0, Count(new Term("id", id10), r3));
        AssertEquals(0, Count(new Term("id", id50), r3));
        string id75 = r1.GetStoredFields().GetDocument(75).GetField("id").StringValue;
        writer.DeleteDocuments(new TermQuery(new Term("id", id75)));
        IndexReader r4 = DirectoryReader.Open(writer);
        AssertEquals(1, Count(new Term("id", id75), r3));
        AssertEquals(0, Count(new Term("id", id75), r4));
        r1.Dispose();
        r2.Dispose();
        r3.Dispose();
        r4.Dispose();
        writer.Dispose();
        // reopen the writer to verify the delete made it to the directory
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.MaxFullFlushMergeWaitMillis = 0;
        writer = new IndexWriter(dir1, iwc1);
        IndexReader w2r1 = DirectoryReader.Open(writer);
        AssertEquals(0, Count(new Term("id", id10), w2r1));
        w2r1.Dispose();
        writer.Dispose();
        dir1.Dispose();
    }

    public virtual void TestAddIndexesAndDoDeletesThreads()
    {
        int numIter = TestNightly ? 2 : 1;
        int numDirs = TestNightly ? 3 : 2;
        Directory mainDir = GetAssertNoDeletesDirectory(NewDirectory());
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        iwc.MaxFullFlushMergeWaitMillis = 0;
        IndexWriter mainWriter = new IndexWriter(mainDir, iwc);
        TestUtil.ReduceOpenFiles(mainWriter);
        AddDirectoriesThreads addDirThreads = new AddDirectoriesThreads(this, numIter, mainWriter);
        addDirThreads.LaunchThreads(numDirs);
        addDirThreads.JoinThreads();
        // assertEquals(100 + numDirs * (3 * numIter / 4) * addDirThreads.numThreads
        //    * addDirThreads.NumInitDocs, addDirThreads.mainwriter.getDocStats().numDocs);
        AssertEquals(addDirThreads.count.IntValue, addDirThreads.mainWriter.GetDocStats().NumDocs);
        addDirThreads.Dispose(true);
        AssertTrue(addDirThreads.failures.IsEmpty());
        TestUtil.CheckIndex(mainDir);
        IndexReader reader = DirectoryReader.Open(mainDir);
        AssertEquals(addDirThreads.count.IntValue, reader.NumDocs);
        // assertEquals(100 + numDirs * (3 * numIter / 4) * addDirThreads.numThreads
        //    * addDirThreads.NumInitDocs, reader.numDocs());
        reader.Dispose();
        addDirThreads.CloseDir();
        mainDir.Dispose();
    }

    private class AddDirectoriesThreads
    {
        internal Directory addDir;
        internal static readonly int NumInitDocs = 100;
        internal int numDirs;
        internal readonly ThreadWrapper[] threads;
        internal IndexWriter mainWriter;
        internal readonly IList<Exception> failures = new List<Exception>();
        internal DirectoryReader[] readers;
        internal AtomicInt32 count = new AtomicInt32(0);
        internal AtomicInt32 numaddIndexes = new AtomicInt32(0);
        public AddDirectoriesThreads(TestIndexWriterReader pclass, int numDirs, IndexWriter mainWriter)
        {
            this.pclass = pclass;
            this.threads = new ThreadWrapper[this.pclass.numThreads];
            this.numDirs = numDirs;
            this.mainWriter = mainWriter;
            addDir = NewDirectory();
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MaxFullFlushMergeWaitMillis = 0;
            iwc.MaxBufferedDocs = 2;
            IndexWriter writer = new IndexWriter(addDir, iwc);
            TestUtil.ReduceOpenFiles(writer);
            for (int i = 0; i < NumInitDocs; i++)
            {
                Document doc = DocHelper.CreateDocument(i, "addindex", 4);
                writer.AddDocument(doc);
            }

            writer.Dispose();
            readers = new DirectoryReader[numDirs];
            for (int i = 0; i < numDirs; i++)
                readers[i] = DirectoryReader.Open(addDir);
        }

        internal virtual void JoinThreads()
        {
            for (int i = 0; i < this.pclass.numThreads; i++)
                try
                {
                    threads[i].Join();
                }
                catch (System.Threading.ThreadInterruptedException ie)
                {
                    throw new Util.ThreadInterruptedException(ie);
                }
        }

        internal virtual void Dispose(bool doWait)
        {
            if (doWait)
            {
                mainWriter.Dispose();
            }
            else
            {
                mainWriter.Rollback();
            }
        }

        internal virtual void CloseDir()
        {
            for (int i = 0; i < numDirs; i++)
            {
                readers[i].Dispose();
            }

            addDir.Dispose();
        }

        internal virtual void Handle(Exception t)
        {
            t.PrintStackTrace(JavaSystem.Out);
            lock (failures)
            {
                failures.Add(t);
            }
        }

        internal virtual void LaunchThreads(int numIter)
        {
            for (int i = 0; i < this.pclass.numThreads; i++)
            {
                threads[i] = new AnonymousThreadWrapper(this, numIter);
            }

            for (int i = 0; i < this.pclass.numThreads; i++)
                threads[i].Start();
        }

        private sealed class AnonymousThreadWrapper : ThreadWrapper
        {
            public override void Run()
            {
                try
                {
                    Directory[] dirs = new Directory[this.pclass.numDirs];
                    for (int k = 0; k < this.pclass.numDirs; k++)
                        dirs[k] = new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(this.pclass.addDir));
                    // int j = 0;
                    // while (true) {
                    // System.out.println(Thread.currentThread().getName() + ": iter
                    // j=" + j);
                    for (int x = 0; x < numIter; x++)
                    {
                        this.pclass.// only do addIndexes
                        DoBody(x, dirs);
                    } // if (numIter > 0 && j == numIter)
                      //  break;
                      // doBody(j++, dirs);
                      // doBody(5, dirs);
                      // }
                }
                catch (Exception t)
                {
                    this.pclass.Handle(t);
                }
            }

            private readonly AddDirectoriesThreads pclass;
            private readonly int numIter;
            public AnonymousThreadWrapper(AddDirectoriesThreads pclass, int numIter)
            {
                this.pclass = pclass;
                this.numIter = numIter;
            }
        }

        internal virtual void DoBody(int j, Directory[] dirs)
        {
            switch (j % 4)
            {
                case 0:
                    mainWriter.AddIndexes(dirs);
                    mainWriter.ForceMerge(1);
                    break;
                case 1:
                    mainWriter.AddIndexes(dirs);
                    numaddIndexes.IncrementAndGet();
                    break;
                case 2:
                    TestUtil.AddIndexesSlowly(mainWriter, readers);
                    break;
                case 3:
                    mainWriter.Commit();
                    break;
            }

            count.AddAndGet(dirs.Length * NumInitDocs);
        }

        private readonly TestIndexWriterReader pclass;
    }

    public virtual void TestIndexWriterReopenSegmentFullMerge()
    {
        DoTestIndexWriterReopenSegment(true);
    }

    public virtual void TestIndexWriterReopenSegment()
    {
        DoTestIndexWriterReopenSegment(false);
    }

    /// <summary>
    /// Tests creating a segment, then check to insure the segment can be seen via IW.getReader
    /// </summary>
    public virtual void DoTestIndexWriterReopenSegment(bool doFullMerge)
    {
        Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxFullFlushMergeWaitMillis = 0;
        IndexWriter writer = new IndexWriter(dir1, iwc);
        IndexReader r1 = DirectoryReader.Open(writer);
        AssertEquals(0, r1.MaxDoc);
        CreateIndexNoClose(false, "index1", writer);
        writer.Flush(!doFullMerge, true);
        IndexReader iwr1 = DirectoryReader.Open(writer);
        AssertEquals(100, iwr1.MaxDoc);
        IndexReader r2 = DirectoryReader.Open(writer);
        AssertEquals(r2.MaxDoc, 100);
        // add 100 documents
        for (int x = 10000; x < 10000 + 100; x++)
        {
            Document d = DocHelper.CreateDocument(x, "index1", 5);
            writer.AddDocument(d);
        }

        writer.Flush(false, true);
        // verify the reader was reopened internally
        IndexReader iwr2 = DirectoryReader.Open(writer);
        AssertTrue(iwr2 != r1);
        AssertEquals(200, iwr2.MaxDoc);
        // should have flushed out a segment
        IndexReader r3 = DirectoryReader.Open(writer);
        AssertTrue(r2 != r3);
        AssertEquals(200, r3.MaxDoc);
        // dec ref the readers rather than close them because
        // closing flushes changes to the writer
        r1.Dispose();
        iwr1.Dispose();
        r2.Dispose();
        r3.Dispose();
        iwr2.Dispose();
        writer.Dispose();
        // test whether the changes made it to the directory
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.MaxFullFlushMergeWaitMillis = 0;
        writer = new IndexWriter(dir1, iwc1);
        IndexReader w2r1 = DirectoryReader.Open(writer);
        // insure the deletes were actually flushed to the directory
        AssertEquals(200, w2r1.MaxDoc);
        w2r1.Dispose();
        writer.Dispose();
        dir1.Dispose();
    }

    public static void CreateIndex(Random random, Directory dir1, string indexName, bool multiSegment)
    {
        IndexWriterConfig iwc = LuceneTestCase.NewIndexWriterConfig(random, new MockAnalyzer(random));
        iwc.MergePolicy = new LogDocMergePolicy();
        IndexWriter w = new IndexWriter(dir1, iwc);
        for (int i = 0; i < 100; i++)
        {
            w.AddDocument(DocHelper.CreateDocument(i, indexName, 4));
        }

        if (!multiSegment)
        {
            w.ForceMerge(1);
        }

        w.Dispose();
    }

    public static void CreateIndexNoClose(bool multiSegment, string indexName, IndexWriter w)
    {
        for (int i = 0; i < 100; i++)
        {
            w.AddDocument(DocHelper.CreateDocument(i, indexName, 4));
        }

        if (!multiSegment)
        {
            w.ForceMerge(1);
        }
    }

    public virtual void TestMergeWarmer()
    {
        Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        // Enroll warmer
        AtomicInt32 warmCount = new AtomicInt32();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        iwc.MaxFullFlushMergeWaitMillis = 0;
        iwc.MergedSegmentWarmer = (_) => warmCount.IncrementAndGet();
        iwc.MergeScheduler = new ConcurrentMergeScheduler();
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(dir1, iwc);
        // create the index
        CreateIndexNoClose(false, "test", writer);
        // get a reader to put writer into near real-time mode
        IndexReader r1 = DirectoryReader.Open(writer);
        ((LogMergePolicy)writer.Config.MergePolicy).MergeFactor = 2;
        int num = TestNightly ? AtLeast(100) : AtLeast(10);
        for (int i = 0; i < num; i++)
        {
            writer.AddDocument(DocHelper.CreateDocument(i, "test", 4));
        }

        ((ConcurrentMergeScheduler)writer.Config.MergeScheduler).Sync();
        AssertTrue(warmCount.Get() > 0);
        int count = warmCount.Get();
        writer.AddDocument(DocHelper.CreateDocument(17, "test", 4));
        writer.ForceMerge(1);
        AssertTrue(warmCount.Get() > count);
        writer.Dispose();
        r1.Dispose();
        dir1.Dispose();
    }

    public virtual void TestAfterCommit()
    {
        Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergeScheduler = new ConcurrentMergeScheduler();
        iwc.MaxFullFlushMergeWaitMillis = 0;
        IndexWriter writer = new IndexWriter(dir1, iwc);
        writer.Commit();
        // create the index
        CreateIndexNoClose(false, "test", writer);
        // get a reader to put writer into near real-time mode
        DirectoryReader r1 = DirectoryReader.Open(writer);
        TestUtil.CheckIndex(dir1);
        writer.Commit();
        TestUtil.CheckIndex(dir1);
        AssertEquals(100, r1.NumDocs);
        for (int i = 0; i < 10; i++)
        {
            writer.AddDocument(DocHelper.CreateDocument(i, "test", 4));
        }

        ((ConcurrentMergeScheduler)writer.Config.MergeScheduler).Sync();
        DirectoryReader r2 = DirectoryReader.OpenIfChanged(r1);
        if (r2 != null)
        {
            r1.Dispose();
            r1 = r2;
        }

        AssertEquals(110, r1.NumDocs);
        writer.Dispose();
        r1.Dispose();
        dir1.Dispose();
    }

    // Make sure reader remains usable even if IndexWriter closes
    public virtual void TestAfterClose()
    {
        Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxFullFlushMergeWaitMillis = 0;
        IndexWriter writer = new IndexWriter(dir1, iwc);
        // create the index
        CreateIndexNoClose(false, "test", writer);
        DirectoryReader r = DirectoryReader.Open(writer);
        writer.Dispose();
        TestUtil.CheckIndex(dir1);
        // reader should remain usable even after IndexWriter is closed:
        AssertEquals(100, r.NumDocs);
        Query q = new TermQuery(new Term("indexname", "test"));
        IndexSearcher searcher = NewSearcher(r);
        AssertEquals(100, searcher.Count(q));
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () => DirectoryReader.OpenIfChanged(r));
        r.Dispose();
        dir1.Dispose();
    }

    // Stress test reopen during addIndexes
    [Nightly]
    public virtual void TestDuringAddIndexes()
    {
        Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxFullFlushMergeWaitMillis = 0;
        iwc.MergePolicy = NewLogMergePolicy(2);
        IndexWriter writer = new IndexWriter(dir1, iwc);
        // create the index
        CreateIndexNoClose(false, "test", writer);
        writer.Commit();
        Directory[] dirs = new Directory[10];
        for (int i = 0; i < 10; i++)
        {
            dirs[i] = new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(dir1));
        }

        DirectoryReader r = DirectoryReader.Open(writer);
        int numIterations = 10;
        IList<Exception> excs = Collections.SynchronizedList(new List<Exception>());
        // Only one thread can addIndexes at a time, because
        // IndexWriter acquires a write lock in each directory:
        ThreadWrapper[] threads = new ThreadWrapper[1];
        AtomicBoolean threadDone = new AtomicBoolean(false);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper1(numIterations, writer, dirs, excs, threadDone);
            threads[i].SetDaemon(true);
            threads[i].Start();
        }

        long lastCount = 0;
        while (threadDone.Get() == false)
        {
            DirectoryReader subr2 = DirectoryReader.OpenIfChanged(r);
            if (subr2 != null)
            {
                r.Dispose();
                r = subr2;
                Query subq = new TermQuery(new Term("indexname", "test"));
                IndexSearcher subsearcher = NewSearcher(r);
                long subcount = subsearcher.Count(subq);
                AssertTrue(subcount >= lastCount);
                lastCount = subcount;
            }
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        // final check
        DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        if (r2 != null)
        {
            r.Dispose();
            r = r2;
        }

        Query q = new TermQuery(new Term("indexname", "test"));
        IndexSearcher searcher = NewSearcher(r);
        long count = searcher.Count(q);
        AssertTrue(count >= lastCount);
        AssertEquals(0, excs.Count);
        r.Dispose();
        if (dir1 is MockDirectoryWrapper)
        {
            ICollection<string> openDeletedFiles = ((MockDirectoryWrapper)dir1).GetOpenDeletedFiles();
            AssertEquals("openDeleted=" + JavaText.Format(openDeletedFiles), 0, openDeletedFiles.Count);
        }

        writer.Dispose();
        dir1.Dispose();
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public override void Run()
        {
            int count = 0;
            do
            {
                count++;
                try
                {
                    writer.AddIndexes(dirs);
                    writer.MaybeMerge();
                }
                catch (Exception t)
                {
                    excs.Add(t);
                    throw new Exception(nameof(Exception), t);
                }
            }
            while (count < numIterations);
            threadDone.Set(true);
        }

        private readonly int numIterations;
        private readonly IndexWriter writer;
        private readonly Directory[] dirs;
        private readonly IList<Exception> excs;
        private readonly AtomicBoolean threadDone;
        public AnonymousThreadWrapper1(int numIterations, IndexWriter writer, Directory[] dirs, IList<Exception> excs, AtomicBoolean threadDone)
        {
            this.numIterations = numIterations;
            this.writer = writer;
            this.dirs = dirs;
            this.excs = excs;
            this.threadDone = threadDone;
        }
    }

    private Directory GetAssertNoDeletesDirectory(Directory directory)
    {
        if (directory is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)directory).SetAssertNoDeleteOpenFile(true);
        }

        return directory;
    }

    // Stress test reopen during add/delete
    public virtual void TestDuringAddDelete()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy(2);
        if (TestNightly)
        {
            // if we have a ton of iterations we need to make sure we don't do unnecessary
            // extra flushing otherwise we will time out on nightly
            iwc.RAMBufferSizeMB = IndexWriterConfig.DefaultRamBufferSizeMb;
            iwc.MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush;
        }

        IndexWriter writer = new IndexWriter(dir1, iwc);
        // create the index
        CreateIndexNoClose(false, "test", writer);
        writer.Commit();
        DirectoryReader r = DirectoryReader.Open(writer);
        int iters = TestNightly ? 1000 : 10;
        IList<Exception> excs = Collections.SynchronizedList(new List<Exception>());
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        AtomicInt32 remainingThreads = new AtomicInt32(numThreads);
        for (int i = 0; i < numThreads; i++)
        {
            threads[i] = new AnonymousThreadWrapper2(iters, writer, excs, remainingThreads);
            threads[i].SetDaemon(true);
            threads[i].Start();
        }

        int sum = 0;
        while (remainingThreads.Get() > 0)
        {
            DirectoryReader subr2 = DirectoryReader.OpenIfChanged(r);
            if (subr2 != null)
            {
                r.Dispose();
                r = subr2;
                Query subq = new TermQuery(new Term("indexname", "test"));
                IndexSearcher subsearcher = NewSearcher(r);
                sum += subsearcher.Count(subq);
            }
        }

        for (int i = 0; i < numThreads; i++)
        {
            threads[i].Join();
        }

        // at least search once
        DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        if (r2 != null)
        {
            r.Dispose();
            r = r2;
        }

        Query q = new TermQuery(new Term("indexname", "test"));
        IndexSearcher searcher = NewSearcher(r);
        sum += searcher.Count(q);
        AssertTrue("no documents found at all", sum > 0);
        AssertEquals(0, excs.Count);
        writer.Dispose();
        r.Dispose();
        dir1.Dispose();
    }

    private sealed class AnonymousThreadWrapper2 : ThreadWrapper
    {
        internal readonly Random r = new Random(Random().NextInt());
        public override void Run()
        {
            int count = 0;
            do
            {
                try
                {
                    for (int docUpto = 0; docUpto < 10; docUpto++)
                    {
                        writer.AddDocument(DocHelper.CreateDocument(10 * count + docUpto, "test", 4));
                    }

                    count++;
                    int limit = count * 10;
                    for (int delUpto = 0; delUpto < 5; delUpto++)
                    {
                        int x = r.NextInt(limit);
                        writer.DeleteDocuments(new Term("field3", "b" + x));
                    }
                }
                catch (Exception t)
                {
                    excs.Add(t);
                    throw new Exception(nameof(Exception), t);
                }
            }
            while (count < iters);
            remainingThreads.DecrementAndGet();
        }

        private readonly int iters;
        private readonly IndexWriter writer;
        private readonly IList<Exception> excs;
        private readonly AtomicInt32 remainingThreads;
        public AnonymousThreadWrapper2(int iters, IndexWriter writer, IList<Exception> excs, AtomicInt32 remainingThreads)
        {
            this.iters = iters;
            this.writer = writer;
            this.excs = excs;
            this.remainingThreads = remainingThreads;
        }
    }

    public virtual void TestForceMergeDeletes()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter w = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(NewTextField("field", "a b c", Field.Store.No));
        Field id = NewStringField("id", "", Field.Store.No);
        doc.Add(id);
        id.SetStringValue("0");
        w.AddDocument(doc);
        id.SetStringValue("1");
        w.AddDocument(doc);
        w.DeleteDocuments(new Term("id", "0"));
        IndexReader r = DirectoryReader.Open(w);
        w.ForceMergeDeletes();
        w.Dispose();
        r.Dispose();
        r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs);
        AssertFalse(r.HasDeletions);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeletesNumDocs()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(NewTextField("field", "a b c", Field.Store.No));
        Field id = NewStringField("id", "", Field.Store.No);
        doc.Add(id);
        id.SetStringValue("0");
        w.AddDocument(doc);
        id.SetStringValue("1");
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(2, r.NumDocs);
        r.Dispose();
        w.DeleteDocuments(new Term("id", "0"));
        r = DirectoryReader.Open(w);
        AssertEquals(1, r.NumDocs);
        r.Dispose();
        w.DeleteDocuments(new Term("id", "1"));
        r = DirectoryReader.Open(w);
        AssertEquals(0, r.NumDocs);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyIndex()
    {
        // Ensures that getReader works on an empty index, which hasn't been committed yet.
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(0, r.NumDocs);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSegmentWarmer()
    {
        Directory dir = NewDirectory();
        AtomicBoolean didWarm = new AtomicBoolean();
        LogMergePolicy mp = NewLogMergePolicy(10);
        mp.TargetSearchConcurrency = 1;
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        iwc.ReaderPooling = true;
        iwc.MergedSegmentWarmer = (r) =>
        {
            IndexSearcher s = NewSearcher(r);
            int count = s.Count(new TermQuery(new Term("foo", "bar")));
            AssertEquals(20, count);
            didWarm.Set(true);
        };
        iwc.MergePolicy = mp;
        IndexWriter w = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(NewStringField("foo", "bar", Field.Store.No));
        for (int i = 0; i < 20; i++)
        {
            w.AddDocument(doc);
        }

        w.WaitForMerges();
        w.Dispose();
        dir.Dispose();
        AssertTrue(didWarm.Get());
    }

    public virtual void TestSimpleMergedSegmentWarmer()
    {
        Directory dir = NewDirectory();
        AtomicBoolean didWarm = new AtomicBoolean();
        InfoStream infoStream = new AnonymousInfoStream(didWarm);
        LogMergePolicy mp = NewLogMergePolicy(10);
        mp.TargetSearchConcurrency = 1;
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        iwc.ReaderPooling = true;
        iwc.InfoStream = infoStream;
        iwc.MergedSegmentWarmer = new SimpleMergedSegmentWarmer(infoStream).Warm;
        iwc.MergePolicy = mp;
        IndexWriter w = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(NewStringField("foo", "bar", Field.Store.No));
        for (int i = 0; i < 20; i++)
        {
            w.AddDocument(doc);
        }

        w.WaitForMerges();
        w.Dispose();
        dir.Dispose();
        AssertTrue(didWarm.Get());
    }

    private sealed class AnonymousInfoStream : InfoStream
    {
        public override void Dispose()
        {
        }

        public override void Message(string component, string message)
        {
            if ("SMSW".Equals(component))
            {
                didWarm.Set(true);
            }
        }

        public override bool IsEnabled(string component)
        {
            return true;
        }

        private readonly AtomicBoolean didWarm;
        public AnonymousInfoStream(AtomicBoolean didWarm)
        {
            this.didWarm = didWarm;
        }
    }

    public virtual void TestReopenAfterNoRealChange()
    {
        Directory d = GetAssertNoDeletesDirectory(NewDirectory());
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxFullFlushMergeWaitMillis = 0;
        IndexWriter w = new IndexWriter(d, iwc);
        // start pooling readers
        DirectoryReader r = DirectoryReader.Open(w);
        DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNull(r2);
        w.AddDocument(new Document());
        DirectoryReader r3 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r3);
        AssertTrue(r3.Version != r.Version);
        AssertTrue(r3.IsCurrent());
        // Deletes nothing in reality...:
        w.DeleteDocuments(new Term("foo", "bar"));
        // ... but IW marks this as not current:
        AssertFalse(r3.IsCurrent());
        DirectoryReader r4 = DirectoryReader.OpenIfChanged(r3);
        AssertNull(r4);
        // Deletes nothing in reality...:
        w.DeleteDocuments(new Term("foo", "bar"));
        DirectoryReader r5 = DirectoryReader.OpenIfChanged(r3, w);
        AssertNull(r5);
        r3.Dispose();
        w.Dispose();
        d.Dispose();
    }

    public virtual void TestNRTOpenExceptions()
    {
        // LUCENE-5262: test that several failed attempts to obtain an NRT reader
        // don't leak file handles.
        MockDirectoryWrapper dir = (MockDirectoryWrapper)GetAssertNoDeletesDirectory(NewMockDirectory());
        AtomicBoolean shouldFail = new AtomicBoolean();
        dir.FailOn(new AnonymousFailure(shouldFail));
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance);
        conf.MaxFullFlushMergeWaitMillis = 0;
        // prevent merges from getting in the way
        IndexWriter writer = new IndexWriter(dir, conf);
        // create a segment and open an NRT reader
        writer.AddDocument(new Document());
        DirectoryReader.Open(writer).Dispose();
        // add a new document so a new NRT reader is required
        writer.AddDocument(new Document());
        // try to obtain an NRT reader twice: first time it fails and closes all the
        // other NRT readers. second time it fails, but also fails to close the
        // other NRT reader, since it is already marked closed!
        for (int i = 0; i < 2; i++)
        {
            shouldFail.Set(true);
            ExpectThrows<FakeIOException>(typeof(FakeIOException), () => DirectoryReader.Open(writer).Dispose());
        }

        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousFailure : MockDirectoryWrapper.Failure
    {
        private AtomicBoolean shouldFail;

        public AnonymousFailure(AtomicBoolean shouldFail)
        {
            this.shouldFail = shouldFail;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (shouldFail.Get())
            {
                if (CallStackContainsAnyOf("GetReadOnlyClone"))
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: now fail; exc:");
                        new Exception().PrintStackTrace(JavaSystem.Out);
                    }

                    shouldFail.Set(false);
                    throw new FakeIOException();
                }
            }
        }
    }

    /// <summary>
    /// Make sure if all we do is open NRT reader against writer, we don't see merge starvation.
    /// </summary>
    public virtual void TestTooManySegments()
    {
        Directory dir = GetAssertNoDeletesDirectory(new ByteBuffersDirectory());
        // Don't use newIndexWriterConfig, because we need a
        // "sane" mergePolicy:
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random())) { MaxFullFlushMergeWaitMillis = 0 };
        IndexWriter w = new IndexWriter(dir, iwc);
        // Create 500 segments:
        for (int i = 0; i < 500; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.No));
            w.AddDocument(doc);
            IndexReader r = DirectoryReader.Open(w);
            // Make sure segment count never exceeds 100:
            AssertTrue(r.Leaves.Count < 100);
            r.Dispose();
        }

        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-5912: make sure when you reopen an NRT reader using a commit point, the SegmentReaders
    // are in fact shared:
    public virtual void TestReopenNRTReaderOnCommit()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter w = new IndexWriter(dir, iwc);
        w.AddDocument(new Document());
        // Pull NRT reader; it has 1 segment:
        DirectoryReader r1 = DirectoryReader.Open(w);
        AssertEquals(1, r1.Leaves.Count);
        w.AddDocument(new Document());
        w.Commit();
        IList<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        AssertEquals(1, commits.Count);
        DirectoryReader r2 = DirectoryReader.OpenIfChanged(r1, commits[0]);
        AssertEquals(2, r2.Leaves.Count);
        // Make sure we shared same instance of SegmentReader w/ first reader:
        AssertTrue(r1.Leaves[0].Reader == r2.Leaves[0].Reader);
        r1.Dispose();
        r2.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIndexReaderWriterWithLeafSorter()
    {
        string FIELD_NAME = "field1";
        bool ASC_SORT = RandomBoolean();
        long MISSING_VALUE = ASC_SORT ? long.MaxValue : long.MinValue; // missing values at the end
        // create a comparator that sort leaf readers according to
        // the min value (asc sort) or max value (desc sort) of its points
        IComparer<LeafReader> leafSorter = Comparator.ComparingLong<LeafReader>((r) =>
        {
            PointValues points = r.GetPointValues(FIELD_NAME);
            if (points != null)
            {
                byte[] sortValue = ASC_SORT ? points.MinPackedValue : points.MaxPackedValue;
                return LongPoint.DecodeDimension(sortValue, 0);
            }

            return MISSING_VALUE;
        });
        if (ASC_SORT == false)
        {
            leafSorter = leafSorter.Reversed();
        }

        int NUM_DOCS = AtLeast(30);
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig();
        iwc.LeafSorter = leafSorter;
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int i = 0; i < NUM_DOCS; ++i)
        {
            Document doc = new Document();
            doc.Add(new LongPoint(FIELD_NAME, RandomLongBetween(1, 99)));
            writer.AddDocument(doc);
            if (i > 0 && i % 10 == 0)
                writer.Flush();
        }

        // Test1: test that leafReaders are sorted according to leafSorter provided in IndexWriterConfig
        {
            using (DirectoryReader reader = DirectoryReader.Open(writer))
            {
                AssertLeavesSorted(reader, leafSorter);
                // add more documents that should be sorted first
                long FIRST_VALUE = ASC_SORT ? 0 : 100;
                for (int i = 0; i < 10; ++i)
                {
                    Document doc = new Document();
                    doc.Add(new LongPoint(FIELD_NAME, FIRST_VALUE));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                // and open again
                using (DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader))
                {
                    AssertLeavesSorted(reader2, leafSorter);
                }
            }
        }

        // Test2: test that leafReaders are sorted according to the provided leafSorter when opened from
        // directory
        {
            using (DirectoryReader reader = DirectoryReader.Open(dir, leafSorter))
            {
                AssertLeavesSorted(reader, leafSorter);
                // add more documents that should be sorted first
                long FIRST_VALUE = ASC_SORT ? 0 : 100;
                for (int i = 0; i < 10; ++i)
                {
                    Document doc = new Document();
                    doc.Add(new LongPoint(FIELD_NAME, FIRST_VALUE));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                // and open again
                using (DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader))
                {
                    AssertLeavesSorted(reader2, leafSorter);
                }
            }
        }

        // Test3: test that FilterDirectoryReader sorts leaves according
        // to leafSorter of its wrapped reader
        {
            using (DirectoryReader reader = new AssertingDirectoryReader(DirectoryReader.Open(dir, leafSorter)))
            {
                AssertLeavesSorted(reader, leafSorter);
                // add more documents that should be sorted first
                long FIRST_VALUE = ASC_SORT ? 0 : 100;
                for (int i = 0; i < 10; ++i)
                {
                    Document doc = new Document();
                    doc.Add(new LongPoint(FIELD_NAME, FIRST_VALUE));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                // and open again
                using (DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader))
                {
                    AssertLeavesSorted(reader2, leafSorter);
                }
            }
        }

        // Test4: test that leafReaders are sorted according to the provided leafSorter when opened from
        // commit
        {
            IList<IndexCommit> commits = DirectoryReader.ListCommits(dir);
            IndexCommit latestCommit = commits[commits.Count - 1];
            using (DirectoryReader reader = DirectoryReader.Open(latestCommit, Version.MinSupportedMajor, leafSorter))
            {
                AssertLeavesSorted(reader, leafSorter);
                // add more documents that should be sorted first
                long FIRST_VALUE = ASC_SORT ? 0 : 100;
                for (int i = 0; i < 10; ++i)
                {
                    Document doc = new Document();
                    doc.Add(new LongPoint(FIELD_NAME, FIRST_VALUE));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                // and open again
                using (DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader))
                {
                    AssertLeavesSorted(reader2, leafSorter);
                }
            }
        }

        writer.Dispose();
        dir.Dispose();
    }

    // assert that the leaf readers of the provided directory reader are sorted according to the
    // provided leafSorter
    private static void AssertLeavesSorted(DirectoryReader reader, IComparer<LeafReader> leafSorter)
    {
        IList<LeafReader> lrs = reader.Leaves.Stream().Map(v => v.Reader).ToList();
        IList<LeafReader> expectedSortedlrs = reader.Leaves.Stream().Map(v => v.Reader).Sorted(leafSorter).ToList();
        AssertEquals(expectedSortedlrs, lrs);
    }
}
