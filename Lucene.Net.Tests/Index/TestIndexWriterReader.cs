using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
using static Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper;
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
public class TestIndexWriterReader : LuceneTestCase
{
    private readonly int numThreads = TEST_NIGHTLY ? 5 : 2;
    public static int Count(Term t, IndexReader r)
    {
        int count = 0;
        PostingsEnum td = TestUtil.Docs(Random(), r, t.Field(), new BytesRef(t.Text()), null, 0);
        if (td != null)
        {
            Bits liveDocs = MultiBits.GetLiveDocs(r);
            while (td.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                td.DocID();
                if (liveDocs == null || liveDocs[td.DocID()])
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
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, iwc);
        for (int i = 0; i < 97; i++)
        {
            Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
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
                }
            }

            AssertFalse(reader.IsCurrent());
            reader.Dispose();
        }

        // make sure all merging is done etc.
        writer.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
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
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, iwc);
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
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        if (iwc.GetMaxBufferedDocs() < 20)
        {
            iwc.SetMaxBufferedDocs(20);
        }

        // no merging
        iwc.SetMergePolicy(NoMergePolicy.INSTANCE);
        if (VERBOSE)
        {
            System.@out.Println("TEST: make index");
        }

        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, iwc);
        // create the index
        CreateIndexNoClose(!doFullMerge, "index1", writer);
        // writer.flush(false, true, true);
        // get a reader
        Org.Apache.Lucene.Index.DirectoryReader r1 = DirectoryReader.Open(writer);
        AssertTrue(r1.IsCurrent());
        string id10 = r1.StoredFields().Document(10).GetField("id").StringValue();
        Org.Apache.Lucene.Document.Document newDoc = r1.StoredFields().Document(10);
        newDoc.RemoveField("id");
        newDoc.Add(new Org.Apache.Lucene.Document.Field("id", Convert.ToString(8000), DocHelper.STRING_TYPE_STORED_WITH_TVS));
        writer.UpdateDocument(new Term("id", id10), newDoc);
        AssertFalse(r1.IsCurrent());
        System.@out.Println("TEST: now get reader");
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.Open(writer);
        AssertTrue(r2.IsCurrent());
        AssertEquals(0, Count(new Term("id", id10), r2));
        if (VERBOSE)
        {
            System.@out.Println("TEST: verify id");
        }

        AssertEquals(1, Count(new Term("id", Convert.ToString(8000)), r2));
        r1.Dispose();
        AssertTrue(r2.IsCurrent());
        writer.Dispose();
        // writer.close wrote a new commit
        AssertFalse(r2.IsCurrent());
        Org.Apache.Lucene.Index.DirectoryReader r3 = DirectoryReader.Open(dir1);
        AssertTrue(r3.IsCurrent());
        AssertFalse(r2.IsCurrent());
        AssertEquals(0, Count(new Term("id", id10), r3));
        AssertEquals(1, Count(new Term("id", Convert.ToString(8000)), r3));
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a b c", Field.Store.NO));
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a b c", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Dispose();
        iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a b c", Field.Store.NO));
        Org.Apache.Lucene.Index.DirectoryReader nrtReader = DirectoryReader.Open(writer);
        AssertTrue(nrtReader.IsCurrent());
        writer.AddDocument(doc);
        // should see the changes
        AssertFalse(nrtReader.IsCurrent());
        // make sure we don't have a merge going on
        writer.ForceMerge(1);
        AssertFalse(nrtReader.IsCurrent());
        nrtReader.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader dirReader = DirectoryReader.Open(dir);
        nrtReader = DirectoryReader.Open(writer);
        AssertTrue(dirReader.IsCurrent());
        // nothing was committed yet so we are still current
        AssertTrue(nrtReader.IsCurrent());
        // sees the actual document added
        AssertEquals(2, nrtReader.MaxDoc());
        AssertEquals(1, dirReader.MaxDoc());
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
        Org.Apache.Lucene.Store.Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0);
        if (iwc.GetMaxBufferedDocs() < 20)
        {
            iwc.SetMaxBufferedDocs(20);
        }

        // no merging
        iwc.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, iwc);
        // create the index
        CreateIndexNoClose(!doFullMerge, "index1", writer);
        writer.Flush(false, true);
        // create a 2nd index
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random())));
        CreateIndexNoClose(!doFullMerge, "index2", writer2);
        writer2.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r0 = DirectoryReader.Open(writer);
        AssertTrue(r0.IsCurrent());
        writer.AddIndexes(dir2);
        AssertFalse(r0.IsCurrent());
        r0.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r1 = DirectoryReader.Open(writer);
        AssertTrue(r1.IsCurrent());
        writer.Commit();
        // A commit is seen as a change to NRT reader:
        AssertFalse(r1.IsCurrent());
        AssertEquals(200, r1.MaxDoc());
        int index2df = r1.DocFreq(new Term("indexname", "index2"));
        AssertEquals(100, index2df);
        // verify the docs are from different indexes
        Org.Apache.Lucene.Document.Document doc5 = r1.StoredFields().Document(5);
        AssertEquals("index1", doc5["indexname"]);
        Org.Apache.Lucene.Document.Document doc150 = r1.StoredFields().Document(150);
        AssertEquals("index2", doc150["indexname"]);
        r1.Dispose();
        writer.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestAddIndexes2()
    {
        bool doFullMerge = false;
        Org.Apache.Lucene.Store.Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0));
        // create a 2nd index
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0));
        CreateIndexNoClose(!doFullMerge, "index2", writer2);
        writer2.Dispose();
        writer.AddIndexes(dir2);
        writer.AddIndexes(dir2);
        writer.AddIndexes(dir2);
        writer.AddIndexes(dir2);
        writer.AddIndexes(dir2);
        IndexReader r1 = DirectoryReader.Open(writer);
        AssertEquals(500, r1.MaxDoc());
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
        Org.Apache.Lucene.Store.Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0));
        // create the index
        CreateIndexNoClose(!doFullMerge, "index1", writer);
        writer.Flush(false, true);
        // get a reader
        IndexReader r1 = DirectoryReader.Open(writer);
        string id10 = r1.StoredFields().Document(10).GetField("id").StringValue();
        // deleted IW docs should not show up in the next getReader
        writer.DeleteDocuments(new Term("id", id10));
        IndexReader r2 = DirectoryReader.Open(writer);
        AssertEquals(1, Count(new Term("id", id10), r1));
        AssertEquals(0, Count(new Term("id", id10), r2));
        string id50 = r1.StoredFields().Document(50).GetField("id").StringValue();
        AssertEquals(1, Count(new Term("id", id50), r1));
        writer.DeleteDocuments(new Term("id", id50));
        IndexReader r3 = DirectoryReader.Open(writer);
        AssertEquals(0, Count(new Term("id", id10), r3));
        AssertEquals(0, Count(new Term("id", id50), r3));
        string id75 = r1.StoredFields().Document(75).GetField("id").StringValue();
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
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0));
        IndexReader w2r1 = DirectoryReader.Open(writer);
        AssertEquals(0, Count(new Term("id", id10), w2r1));
        w2r1.Dispose();
        writer.Dispose();
        dir1.Dispose();
    }

    public virtual void TestAddIndexesAndDoDeletesThreads()
    {
        int numIter = TEST_NIGHTLY ? 2 : 1;
        int numDirs = TEST_NIGHTLY ? 3 : 2;
        Org.Apache.Lucene.Store.Directory mainDir = GetAssertNoDeletesDirectory(NewDirectory());
        Org.Apache.Lucene.Index.IndexWriter mainWriter = new Org.Apache.Lucene.Index.IndexWriter(mainDir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()).SetMaxFullFlushMergeWaitMillis(0));
        TestUtil.ReduceOpenFiles(mainWriter);
        AddDirectoriesThreads addDirThreads = new AddDirectoriesThreads(numIter, mainWriter);
        addDirThreads.LaunchThreads(numDirs);
        addDirThreads.JoinThreads();
        // assertEquals(100 + numDirs * (3 * numIter / 4) * addDirThreads.numThreads
        //    * addDirThreads.NUM_INIT_DOCS, addDirThreads.mainwriter.getDocStats().numDocs);
        AssertEquals(addDirThreads.count.IntValue(), addDirThreads.mainWriter.GetDocStats().numDocs);
        addDirThreads.Dispose(true);
        AssertTrue(addDirThreads.failures.IsEmpty());
        TestUtil.CheckIndex(mainDir);
        IndexReader reader = DirectoryReader.Open(mainDir);
        AssertEquals(addDirThreads.count.IntValue(), reader.NumDocs());
        // assertEquals(100 + numDirs * (3 * numIter / 4) * addDirThreads.numThreads
        //    * addDirThreads.NUM_INIT_DOCS, reader.numDocs());
        reader.Dispose();
        addDirThreads.CloseDir();
        mainDir.Dispose();
    }

    private class AddDirectoriesThreads
    {
        internal Org.Apache.Lucene.Store.Directory addDir;
        internal static readonly int NUM_INIT_DOCS = 100;
        internal int numDirs;
        internal readonly ThreadWrapper[] threads = new ThreadWrapper[this.pclass.numThreads];
        internal Org.Apache.Lucene.Index.IndexWriter mainWriter;
        internal readonly IList<Exception> failures = new List();
        internal Org.Apache.Lucene.Index.DirectoryReader[] readers;
        internal AtomicInt32 count = new AtomicInt32(0);
        internal AtomicInt32 numaddIndexes = new AtomicInt32(0);
        public AddDirectoriesThreads(int numDirs, Org.Apache.Lucene.Index.IndexWriter mainWriter)
        {
            this.numDirs = numDirs;
            this.mainWriter = mainWriter;
            addDir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(addDir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0).SetMaxBufferedDocs(2));
            TestUtil.ReduceOpenFiles(writer);
            for (int i = 0; i < NUM_INIT_DOCS; i++)
            {
                Org.Apache.Lucene.Document.Document doc = DocHelper.CreateDocument(i, "addindex", 4);
                writer.AddDocument(doc);
            }

            writer.Dispose();
            readers = new Org.Apache.Lucene.Index.DirectoryReader[numDirs];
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
                catch (InterruptedException ie)
                {
                    throw new ThreadInterruptedException(ie);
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
            t.PrintStackTrace(System.@out);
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
            public void Run()
            {
                try
                {
                    Org.Apache.Lucene.Store.Directory[] dirs = new Org.Apache.Lucene.Store.Directory[this.pclass.numDirs];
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

        internal virtual void DoBody(int j, Org.Apache.Lucene.Store.Directory[] dirs)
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
            }

            count.AddAndGet(dirs.Length * NUM_INIT_DOCS);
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
        Org.Apache.Lucene.Store.Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0));
        IndexReader r1 = DirectoryReader.Open(writer);
        AssertEquals(0, r1.MaxDoc());
        CreateIndexNoClose(false, "index1", writer);
        writer.Flush(!doFullMerge, true);
        IndexReader iwr1 = DirectoryReader.Open(writer);
        AssertEquals(100, iwr1.MaxDoc());
        IndexReader r2 = DirectoryReader.Open(writer);
        AssertEquals(r2.MaxDoc(), 100);
        // add 100 documents
        for (int x = 10000; x < 10000 + 100; x++)
        {
            Org.Apache.Lucene.Document.Document d = DocHelper.CreateDocument(x, "index1", 5);
            writer.AddDocument(d);
        }

        writer.Flush(false, true);
        // verify the reader was reopened internally
        IndexReader iwr2 = DirectoryReader.Open(writer);
        AssertTrue(iwr2 != r1);
        AssertEquals(200, iwr2.MaxDoc());
        // should have flushed out a segment
        IndexReader r3 = DirectoryReader.Open(writer);
        AssertTrue(r2 != r3);
        AssertEquals(200, r3.MaxDoc());
        // dec ref the readers rather than close them because
        // closing flushes changes to the writer
        r1.Dispose();
        iwr1.Dispose();
        r2.Dispose();
        r3.Dispose();
        iwr2.Dispose();
        writer.Dispose();
        // test whether the changes made it to the directory
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0));
        IndexReader w2r1 = DirectoryReader.Open(writer);
        // insure the deletes were actually flushed to the directory
        AssertEquals(200, w2r1.MaxDoc());
        w2r1.Dispose();
        writer.Dispose();
        dir1.Dispose();
    }

    public static void CreateIndex(Random random, Org.Apache.Lucene.Store.Directory dir1, string indexName, bool multiSegment)
    {
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir1, LuceneTestCase.NewIndexWriterConfig(random, new MockAnalyzer(random)).SetMergePolicy(new LogDocMergePolicy()));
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

    public static void CreateIndexNoClose(bool multiSegment, string indexName, Org.Apache.Lucene.Index.IndexWriter w)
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
        Org.Apache.Lucene.Store.Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        // Enroll warmer
        AtomicInt32 warmCount = new AtomicInt32();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMaxFullFlushMergeWaitMillis(0).SetMergedSegmentWarmer(((leafReader) => warmCount.IncrementAndGet())).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy()));
        // create the index
        CreateIndexNoClose(false, "test", writer);
        // get a reader to put writer into near real-time mode
        IndexReader r1 = DirectoryReader.Open(writer);
        ((LogMergePolicy)(writer.GetConfig().GetMergePolicy())).SetMergeFactor(2);
        int num = TEST_NIGHTLY ? AtLeast(100) : AtLeast(10);
        for (int i = 0; i < num; i++)
        {
            writer.AddDocument(DocHelper.CreateDocument(i, "test", 4));
        }

        ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).Sync();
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
        Org.Apache.Lucene.Store.Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMaxFullFlushMergeWaitMillis(0));
        writer.Commit();
        // create the index
        CreateIndexNoClose(false, "test", writer);
        // get a reader to put writer into near real-time mode
        Org.Apache.Lucene.Index.DirectoryReader r1 = DirectoryReader.Open(writer);
        TestUtil.CheckIndex(dir1);
        writer.Commit();
        TestUtil.CheckIndex(dir1);
        AssertEquals(100, r1.NumDocs());
        for (int i = 0; i < 10; i++)
        {
            writer.AddDocument(DocHelper.CreateDocument(i, "test", 4));
        }

        ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).Sync();
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r1);
        if (r2 != null)
        {
            r1.Dispose();
            r1 = r2;
        }

        AssertEquals(110, r1.NumDocs());
        writer.Dispose();
        r1.Dispose();
        dir1.Dispose();
    }

    // Make sure reader remains usable even if IndexWriter closes
    public virtual void TestAfterClose()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0));
        // create the index
        CreateIndexNoClose(false, "test", writer);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer);
        writer.Dispose();
        TestUtil.CheckIndex(dir1);
        // reader should remain usable even after IndexWriter is closed:
        AssertEquals(100, r.NumDocs());
        Query q = new TermQuery(new Term("indexname", "test"));
        IndexSearcher searcher = NewSearcher(r);
        AssertEquals(100, searcher.Count(q));
        ExpectThrows(typeof(ObjectDisposedException), (() => DirectoryReader.OpenIfChanged(r)));
        r.Dispose();
        dir1.Dispose();
    }

    // Stress test reopen during addIndexes
    public virtual void TestDuringAddIndexes()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetAssertNoDeletesDirectory(NewDirectory());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0).SetMergePolicy(NewLogMergePolicy(2)));
        // create the index
        CreateIndexNoClose(false, "test", writer);
        writer.Commit();
        Org.Apache.Lucene.Store.Directory[] dirs = new Org.Apache.Lucene.Store.Directory[10];
        for (int i = 0; i < 10; i++)
        {
            dirs[i] = new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(dir1));
        }

        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer);
        int numIterations = 10;
        IList<Exception> excs = Collections.SynchronizedList(new List());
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
            Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
            if (r2 != null)
            {
                r.Dispose();
                r = r2;
                Query q = new TermQuery(new Term("indexname", "test"));
                IndexSearcher searcher = NewSearcher(r);
                long count = searcher.Count(q);
                AssertTrue(count >= lastCount);
                lastCount = count;
            }
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        // final check
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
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
            Collection<string> openDeletedFiles = ((MockDirectoryWrapper)(dir1)).GetOpenDeletedFiles();
            AssertEquals("openDeleted=" + openDeletedFiles, 0, openDeletedFiles.Count);
        }

        writer.Dispose();
        dir1.Dispose();
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public void Run()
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
                    throw new Exception(t);
                }
            }
            while (count < numIterations);
            threadDone.Set(true);
        }

        private readonly int numIterations;
        private readonly Org.Apache.Lucene.Index.IndexWriter writer;
        private readonly Org.Apache.Lucene.Store.Directory[] dirs;
        private readonly IList<Exception> excs;
        private readonly AtomicBoolean threadDone;
        public AnonymousThreadWrapper1(int numIterations, Org.Apache.Lucene.Index.IndexWriter writer, Org.Apache.Lucene.Store.Directory[] dirs, IList<Exception> excs, AtomicBoolean threadDone)
        {
            this.numIterations = numIterations;
            this.writer = writer;
            this.dirs = dirs;
            this.excs = excs;
            this.threadDone = threadDone;
        }
    }

    private Org.Apache.Lucene.Store.Directory GetAssertNoDeletesDirectory(Org.Apache.Lucene.Store.Directory directory)
    {
        if (directory is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(directory)).SetAssertNoDeleteOpenFile(true);
        }

        return directory;
    }

    // Stress test reopen during add/delete
    public virtual void TestDuringAddDelete()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(2));
        if (TEST_NIGHTLY)
        {
            // if we have a ton of iterations we need to make sure we don't do unnecessary
            // extra flushing otherwise we will time out on nightly
            iwc.SetRAMBufferSizeMB(IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB);
            iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        }

        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, iwc);
        // create the index
        CreateIndexNoClose(false, "test", writer);
        writer.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer);
        int iters = TEST_NIGHTLY ? 1000 : 10;
        IList<Exception> excs = Collections.SynchronizedList(new List());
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
            Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
            if (r2 != null)
            {
                r.Dispose();
                r = r2;
                Query q = new TermQuery(new Term("indexname", "test"));
                IndexSearcher searcher = NewSearcher(r);
                sum += searcher.Count(q);
            }
        }

        for (int i = 0; i < numThreads; i++)
        {
            threads[i].Join();
        }

        // at least search once
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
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
        internal readonly Random r = new Random(Random().NextLong());
        public void Run()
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
                    throw new Exception(t);
                }
            }
            while (count < iters);
            remainingThreads.DecrementAndGet();
        }

        private readonly int iters;
        private readonly Org.Apache.Lucene.Index.IndexWriter writer;
        private readonly IList<Exception> excs;
        private readonly AtomicInt32 remainingThreads;
        public AnonymousThreadWrapper2(int iters, Org.Apache.Lucene.Index.IndexWriter writer, IList<Exception> excs, AtomicInt32 remainingThreads)
        {
            this.iters = iters;
            this.writer = writer;
            this.excs = excs;
            this.remainingThreads = remainingThreads;
        }
    }

    public virtual void TestForceMergeDeletes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a b c", Field.Store.NO));
        Org.Apache.Lucene.Document.Field id = NewStringField("id", "", Field.Store.NO);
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
        AssertEquals(1, r.NumDocs());
        AssertFalse(r.HasDeletions());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeletesNumDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a b c", Field.Store.NO));
        Org.Apache.Lucene.Document.Field id = NewStringField("id", "", Field.Store.NO);
        doc.Add(id);
        id.SetStringValue("0");
        w.AddDocument(doc);
        id.SetStringValue("1");
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(2, r.NumDocs());
        r.Dispose();
        w.DeleteDocuments(new Term("id", "0"));
        r = DirectoryReader.Open(w);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        w.DeleteDocuments(new Term("id", "1"));
        r = DirectoryReader.Open(w);
        AssertEquals(0, r.NumDocs());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyIndex()
    {
        // Ensures that getReader works on an empty index, which hasn't been committed yet.
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(0, r.NumDocs());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSegmentWarmer()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        AtomicBoolean didWarm = new AtomicBoolean();
        LogMergePolicy mp = NewLogMergePolicy(10);
        mp.SetTargetSearchConcurrency(1);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetReaderPooling(true).SetMergedSegmentWarmer(((r) =>
        {
            IndexSearcher s = NewSearcher(r);
            int count = s.Count(new TermQuery(new Term("foo", "bar")));
            AssertEquals(20, count);
            didWarm.Set(true);
        })).SetMergePolicy(mp));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("foo", "bar", Field.Store.NO));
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        AtomicBoolean didWarm = new AtomicBoolean();
        InfoStream infoStream = new AnonymousInfoStream(didWarm);
        LogMergePolicy mp = NewLogMergePolicy(10);
        mp.SetTargetSearchConcurrency(1);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetReaderPooling(true).SetInfoStream(infoStream).SetMergedSegmentWarmer(new SimpleMergedSegmentWarmer(infoStream)).SetMergePolicy(mp));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("foo", "bar", Field.Store.NO));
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
        Org.Apache.Lucene.Store.Directory d = GetAssertNoDeletesDirectory(NewDirectory());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0));
        // start pooling readers
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNull(r2);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader r3 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r3);
        AssertTrue(r3.GetVersion() != r.GetVersion());
        AssertTrue(r3.IsCurrent());
        // Deletes nothing in reality...:
        w.DeleteDocuments(new Term("foo", "bar"));
        // ... but IW marks this as not current:
        AssertFalse(r3.IsCurrent());
        Org.Apache.Lucene.Index.DirectoryReader r4 = DirectoryReader.OpenIfChanged(r3);
        AssertNull(r4);
        // Deletes nothing in reality...:
        w.DeleteDocuments(new Term("foo", "bar"));
        Org.Apache.Lucene.Index.DirectoryReader r5 = DirectoryReader.OpenIfChanged(r3, w);
        AssertNull(r5);
        r3.Dispose();
        w.Dispose();
        d.Dispose();
    }

    public virtual void TestNRTOpenExceptions()
    {
        // LUCENE-5262: test that several failed attempts to obtain an NRT reader
        // don't leak file handles.
        MockDirectoryWrapper dir = (MockDirectoryWrapper)(GetAssertNoDeletesDirectory(NewMockDirectory()));
        AtomicBoolean shouldFail = new AtomicBoolean();
        dir.FailOn(new AnonymousFailure());
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0);
        // prevent merges from getting in the way
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        // create a segment and open an NRT reader
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        DirectoryReader.Open(writer).Dispose();
        // add a new document so a new NRT reader is required
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        // try to obtain an NRT reader twice: first time it fails and closes all the
        // other NRT readers. second time it fails, but also fails to close the
        // other NRT reader, since it is already marked closed!
        for (int i = 0; i < 2; i++)
        {
            shouldFail.Set(true);
            ExpectThrows(typeof(FakeIOException), (() => DirectoryReader.Open(writer).Dispose()));
        }

        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousFailure : MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (shouldFail.Get())
            {
                if (CallStackContainsAnyOf("getReadOnlyClone"))
                {
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: now fail; exc:");
                        new Exception().PrintStackTrace(System.@out);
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
        Org.Apache.Lucene.Store.Directory dir = GetAssertNoDeletesDirectory(new ByteBuffersDirectory());
        // Don't use newIndexWriterConfig, because we need a
        // "sane" mergePolicy:
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxFullFlushMergeWaitMillis(0);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        // Create 500 segments:
        for (int i = 0; i < 500; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            w.AddDocument(doc);
            IndexReader r = DirectoryReader.Open(w);
            // Make sure segment count never exceeds 100:
            AssertTrue(r.Leaves().Count < 100);
            r.Dispose();
        }

        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-5912: make sure when you reopen an NRT reader using a commit point, the SegmentReaders
    // are in fact shared:
    public virtual void TestReopenNRTReaderOnCommit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        // Pull NRT reader; it has 1 segment:
        Org.Apache.Lucene.Index.DirectoryReader r1 = DirectoryReader.Open(w);
        AssertEquals(1, r1.Leaves().Count);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        IList<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        AssertEquals(1, commits.Count);
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r1, commits[0]);
        AssertEquals(2, r2.Leaves().Count);
        // Make sure we shared same instance of SegmentReader w/ first reader:
        AssertTrue(r1.Leaves()[0].Reader() == r2.Leaves()[0].Reader());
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
        IComparer<LeafReader> leafSorter = Comparator.ComparingLong(((r) =>
        {
            try
            {
                PointValues points = r.GetPointValues(FIELD_NAME);
                if (points != null)
                {
                    byte[] sortValue = ASC_SORT ? points.GetMinPackedValue() : points.GetMaxPackedValue();
                    return LongPoint.DecodeDimension(sortValue, 0);
                }
            }
            catch (System.IO.IOException e)
            {
            }

            return MISSING_VALUE;
        }));
        if (ASC_SORT == false)
        {
            leafSorter = leafSorter.Reversed();
        }

        int NUM_DOCS = AtLeast(30);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig();
        iwc.SetLeafSorter(leafSorter);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < NUM_DOCS; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new LongPoint(FIELD_NAME, RandomLongBetween(1, 99)));
            writer.AddDocument(doc);
            if (i > 0 && i % 10 == 0)
                writer.Flush();
        }

        // Test1: test that leafReaders are sorted according to leafSorter provided in IndexWriterConfig
        {
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                AssertLeavesSorted(reader, leafSorter);
                // add more documents that should be sorted first
                long FIRST_VALUE = ASC_SORT ? 0 : 100;
                for (int i = 0; i < 10; ++i)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new LongPoint(FIELD_NAME, FIRST_VALUE));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                // and open again
                using (Org.Apache.Lucene.Index.DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader))
                {
                    AssertLeavesSorted(reader2, leafSorter);
                }
            }
        }

        // Test2: test that leafReaders are sorted according to the provided leafSorter when opened from
        // directory
        {
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir, leafSorter))
            {
                AssertLeavesSorted(reader, leafSorter);
                // add more documents that should be sorted first
                long FIRST_VALUE = ASC_SORT ? 0 : 100;
                for (int i = 0; i < 10; ++i)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new LongPoint(FIELD_NAME, FIRST_VALUE));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                // and open again
                using (Org.Apache.Lucene.Index.DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader))
                {
                    AssertLeavesSorted(reader2, leafSorter);
                }
            }
        }

        // Test3: test that FilterDirectoryReader sorts leaves according
        // to leafSorter of its wrapped reader
        {
            using (Org.Apache.Lucene.Index.DirectoryReader reader = new AssertingDirectoryReader(DirectoryReader.Open(dir, leafSorter)))
            {
                AssertLeavesSorted(reader, leafSorter);
                // add more documents that should be sorted first
                long FIRST_VALUE = ASC_SORT ? 0 : 100;
                for (int i = 0; i < 10; ++i)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new LongPoint(FIELD_NAME, FIRST_VALUE));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                // and open again
                using (Org.Apache.Lucene.Index.DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader))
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
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(latestCommit, Version.MIN_SUPPORTED_MAJOR, leafSorter))
            {
                AssertLeavesSorted(reader, leafSorter);
                // add more documents that should be sorted first
                long FIRST_VALUE = ASC_SORT ? 0 : 100;
                for (int i = 0; i < 10; ++i)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new LongPoint(FIELD_NAME, FIRST_VALUE));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                // and open again
                using (Org.Apache.Lucene.Index.DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader))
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
    private static void AssertLeavesSorted(Org.Apache.Lucene.Index.DirectoryReader reader, IComparer<LeafReader> leafSorter)
    {
        IList<LeafReader> lrs = reader.Leaves().Stream().Map(LeafReaderContext.Reader()).ToList();
        IList<LeafReader> expectedSortedlrs = reader.Leaves().Stream().Map(LeafReaderContext.Reader()).Sorted(leafSorter).ToList();
        AssertEquals(expectedSortedlrs, lrs);
    }
}