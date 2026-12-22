using Lucene.Document;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using static Lucene.Tests.Store.MockDirectoryWrapper;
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

namespace Lucene.Index;
public class TestDirectoryReaderReopen : LuceneTestCase
{
    public virtual void DoTestReopen()
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        CreateIndex(Random(), dir1, false);
        PerformDefaultTests(new AnonymousTestReopen(dir1));
        dir1.Dispose();
        Lucene.Store.Directory dir2 = NewDirectory();
        CreateIndex(Random(), dir2, true);
        PerformDefaultTests(new AnonymousTestReopen1(dir2));
        dir2.Dispose();
    }

    private sealed class AnonymousTestReopen : TestReopen
    {
        private Store.Directory dir1;

        public AnonymousTestReopen(Store.Directory dir1)
        {
            this.dir1 = dir1;
        }

        public override void ModifyIndex(int i)
        {
            TestDirectoryReaderReopen.ModifyIndex(i, dir1);
        }

        public override Lucene.Index.DirectoryReader OpenReader()
        {
            return DirectoryReader.Open(dir1);
        }
    }

    internal sealed class AnonymousTestReopen1 : TestReopen
    {
        private Store.Directory dir2;

        public AnonymousTestReopen1(Store.Directory dir2)
        {
            this.dir2 = dir2;
        }

        public override void ModifyIndex(int i)
        {
            TestDirectoryReaderReopen.ModifyIndex(i, dir2);
        }

        public override Lucene.Index.DirectoryReader OpenReader()
        {
            return DirectoryReader.Open(dir2);
        }
    }

    // LUCENE-1228: IndexWriter.commit() does not update the index version
    // populate an index in iterations.
    // at the end of every iteration, commit the index and reopen/recreate the reader.
    // in each iteration verify the work of previous iteration.
    // try this once with reopen once recreate, on both RAMDir and FSDir.
    public virtual void TestCommitReopen()
    {
        Lucene.Store.Directory dir = NewDirectory();
        DoTestReopenWithCommit(Random(), dir, true);
        dir.Dispose();
    }

    public virtual void TestCommitRecreate()
    {
        Lucene.Store.Directory dir = NewDirectory();
        DoTestReopenWithCommit(Random(), dir, false);
        dir.Dispose();
    }

    private void DoTestReopenWithCommit(Random random, Lucene.Store.Directory dir, bool withReopen)
    {
        Lucene.Index.IndexWriter iwriter = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(random)).SetOpenMode(OpenMode.CREATE).SetMergeScheduler(new SerialMergeScheduler()).SetMergePolicy(NewLogMergePolicy()));
        iwriter.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        try
        {
            int M = 3;
            FieldType customType = new FieldType(TextField.TYPE_STORED);
            customType.SetTokenized(false);
            FieldType customType2 = new FieldType(TextField.TYPE_STORED);
            customType2.SetTokenized(false);
            customType2.SetOmitNorms(true);
            FieldType customType3 = new FieldType();
            customType3.SetStored(true);
            for (int i = 0; i < 4; i++)
            {
                for (int j = 0; j < M; j++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(NewField("id", i + "_" + j, customType));
                    doc.Add(NewField("id2", i + "_" + j, customType2));
                    doc.Add(NewField("id3", i + "_" + j, customType3));
                    iwriter.AddDocument(doc);
                    if (i > 0)
                    {
                        int k = i - 1;
                        int n = j + k * M;
                        DocumentStoredFieldVisitor visitor = new DocumentStoredFieldVisitor();
                        reader.StoredFields().Document(n, visitor);
                        Lucene.Document.Document prevIterationDoc = visitor.GetDocument();
                        AssertNotNull(prevIterationDoc);
                        string id = prevIterationDoc["id"];
                        AssertEquals(k + "_" + j, id);
                    }
                }

                iwriter.Commit();
                if (withReopen)
                {
                    // reopen
                    Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(reader);
                    if (r2 != null)
                    {
                        reader.Dispose();
                        reader = r2;
                    }
                }
                else
                {
                    // recreate
                    reader.Dispose();
                    reader = DirectoryReader.Open(dir);
                }
            }
        }
        finally
        {
            iwriter.Dispose();
            reader.Dispose();
        }
    }

    private void PerformDefaultTests(TestReopen test)
    {
        Lucene.Index.DirectoryReader index1 = test.OpenReader();
        Lucene.Index.DirectoryReader index2 = test.OpenReader();
        TestDirectoryReader.AssertIndexEquals(index1, index2);
        // verify that reopen() does not return a new reader instance
        // in case the index has no changes
        ReaderCouple couple = RefreshReader(index2, false);
        AssertTrue(couple.refreshedReader == index2);
        couple = RefreshReader(index2, test, 0, true);
        index1.Dispose();
        index1 = couple.newReader;
        Lucene.Index.DirectoryReader index2_refreshed = couple.refreshedReader;
        index2.Dispose();
        // test if refreshed reader and newly opened reader return equal results
        TestDirectoryReader.AssertIndexEquals(index1, index2_refreshed);
        index2_refreshed.Dispose();
        AssertReaderClosed(index2, true);
        AssertReaderClosed(index2_refreshed, true);
        index2 = test.OpenReader();
        for (int i = 1; i < 4; i++)
        {
            index1.Dispose();
            couple = RefreshReader(index2, test, i, true);
            // refresh DirectoryReader
            index2.Dispose();
            index2 = couple.refreshedReader;
            index1 = couple.newReader;
            TestDirectoryReader.AssertIndexEquals(index1, index2);
        }

        index1.Dispose();
        index2.Dispose();
        AssertReaderClosed(index1, true);
        AssertReaderClosed(index2, true);
    }

    public virtual void TestThreadSafety()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // NOTE: this also controls the number of threads!
        int n = TestUtil.NextInt(Random(), 20, 40);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < n; i++)
        {
            writer.AddDocument(CreateDocument(i, 3));
        }

        writer.ForceMerge(1);
        writer.Dispose();
        TestReopen test = new AnonymousTestReopen2(dir, n);
        IList<ReaderCouple> readers = Collections.SynchronizedList(new List<ReaderCouple>());
        Lucene.Index.DirectoryReader firstReader = DirectoryReader.Open(dir);
        Lucene.Index.DirectoryReader reader = firstReader;
        ReaderThread[] threads = new ReaderThread[n];
        ICollection<Lucene.Index.DirectoryReader> readersToClose = Collections.SynchronizedSet(new HashSet<Lucene.Index.DirectoryReader>());
        for (int i = 0; i < n; i++)
        {
            if (i % 2 == 0)
            {
                Lucene.Index.DirectoryReader refreshed = DirectoryReader.OpenIfChanged(reader);
                if (refreshed != null)
                {
                    readersToClose.Add(reader);
                    reader = refreshed;
                }
            }

            Lucene.Index.DirectoryReader r = reader;
            int index = i;
            ReaderThreadTask task;
            if (i < 4 || (i >= 10 && i < 14) || i > 18)
            {
                task = new AnonymousReaderThreadTask(this, index, r, test, readersToClose, readers);
            }
            else
            {
                task = new AnonymousReaderThreadTask1(readers);
            }

            threads[i] = new ReaderThread(task);
            threads[i].Start();
        }

        lock (this)
        {
            this.Wait(1000);
        }

        for (int i = 0; i < n; i++)
        {
            if (threads[i] != null)
            {
                threads[i].StopThread();
            }
        }

        for (int i = 0; i < n; i++)
        {
            if (threads[i] != null)
            {
                threads[i].Join();
                if (threads[i].error != null)
                {
                    string msg = "Error occurred in thread " + threads[i].GetName() + ":\n" + threads[i].error.GetMessage();
                    Fail(msg);
                }
            }
        }

        foreach (Lucene.Index.DirectoryReader readerToClose in readersToClose)
        {
            readerToClose.Dispose();
        }

        firstReader.Dispose();
        reader.Dispose();
        foreach (Lucene.Index.DirectoryReader readerToClose in readersToClose)
        {
            AssertReaderClosed(readerToClose, true);
        }

        AssertReaderClosed(reader, true);
        AssertReaderClosed(firstReader, true);
        dir.Dispose();
    }

    private sealed class AnonymousTestReopen2 : TestReopen
    {
        public override void ModifyIndex(int i)
        {
            Lucene.Index.IndexWriter modifier = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
            modifier.AddDocument(CreateDocument(n + i, 6));
            modifier.Dispose();
        }

        public override Lucene.Index.DirectoryReader OpenReader()
        {
            return DirectoryReader.Open(dir);
        }

        private readonly Lucene.Store.Directory dir;
        private readonly // NOTE: this also controls the number of threads!
        int n;
        public AnonymousTestReopen2(Lucene.Store.Directory dir, // NOTE: this also controls the number of threads!
        int n)
        {
            this.dir = dir;
            this.n = n;
        }
    }

    private sealed class AnonymousReaderThreadTask : ReaderThreadTask
    {
        public override void Run()
        {
            Random rnd = LuceneTestCase.Random();
            while (!stopped)
            {
                if (index % 2 == 0)
                {
                    // refresh reader synchronized
                    ReaderCouple c = (this.pclass.RefreshReader(r, test, index, true));
                    readersToClose.Add(c.newReader);
                    readersToClose.Add(c.refreshedReader);
                    readers.Add(c);
                    // prevent too many readers
                    break;
                }
                else
                {
                    // not synchronized
                    Lucene.Index.DirectoryReader refreshed = DirectoryReader.OpenIfChanged(r);
                    if (refreshed == null)
                    {
                        refreshed = r;
                    }

                    IndexSearcher searcher = NewSearcher(refreshed);
                    ScoreDoc[] hits = searcher.Search(new TermQuery(new Term("field1", "a" + rnd.NextInt(refreshed.MaxDoc()))), 1000).scoreDocs;
                    if (hits.Length > 0)
                    {
                        searcher.StoredFields().Document(hits[0].doc);
                    }

                    if (refreshed != r)
                    {
                        refreshed.Dispose();
                    }
                }

                lock (this)
                {
                    this.Wait(TestUtil.NextInt(Random(), 1, 100));
                }
            }
        }

        private readonly int index;
        private readonly Lucene.Index.DirectoryReader r;
        private readonly TestReopen test;
        private readonly ICollection<Lucene.Index.DirectoryReader> readersToClose;
        private readonly IList<ReaderCouple> readers;
        public AnonymousReaderThreadTask(TestDirectoryReaderReopen pclass, int index, Lucene.Index.DirectoryReader r, TestReopen test, ICollection<Lucene.Index.DirectoryReader> readersToClose, IList<ReaderCouple> readers)
        {
            this.pclass = pclass;
            this.index = index;
            this.r = r;
            this.test = test;
            this.readersToClose = readersToClose;
            this.readers = readers;
        }
        private readonly TestDirectoryReaderReopen pclass;
    }

    private sealed class AnonymousReaderThreadTask1 : ReaderThreadTask
    {
        public override void Run()
        {
            Random rnd = LuceneTestCase.Random();
            while (!stopped)
            {
                int numReaders = readers.Count;
                if (numReaders > 0)
                {
                    ReaderCouple c = readers[rnd.NextInt(numReaders)];
                    TestDirectoryReader.AssertIndexEquals(c.newReader, c.refreshedReader);
                }

                lock (this)
                {
                    this.Wait(TestUtil.NextInt(Random(), 1, 100));
                }
            }
        }

        private readonly IList<ReaderCouple> readers;
        public AnonymousReaderThreadTask1(IList<ReaderCouple> readers)
        {
            this.readers = readers;
        }
    }

    internal class ReaderCouple
    {
        internal ReaderCouple(Lucene.Index.DirectoryReader r1, Lucene.Index.DirectoryReader r2)
        {
            newReader = r1;
            refreshedReader = r2;
        }

        internal Lucene.Index.DirectoryReader newReader;
        internal Lucene.Index.DirectoryReader refreshedReader;
    }

    internal abstract class ReaderThreadTask
    {
        protected volatile bool stopped;
        public virtual void Stop()
        {
            this.stopped = true;
        }

        public abstract void Run();
    }

    private class ReaderThread : ThreadWrapper
    {
        internal ReaderThreadTask task;
        internal Exception error;
        internal ReaderThread(ReaderThreadTask task)
        {
            this.task = task;
        }

        public virtual void StopThread()
        {
            this.task.Stop();
        }

        public override void Run()
        {
            try
            {
                this.task.Run();
            }
            catch (Exception r)
            {
                r.PrintStackTrace(DummySystem.@out);
                this.error = r;
            }
        }
    }

    private object createReaderMutex = new object ();
    private ReaderCouple RefreshReader(Lucene.Index.DirectoryReader reader, bool hasChanges)
    {
        return RefreshReader(reader, null, -1, hasChanges);
    }

    internal virtual ReaderCouple RefreshReader(Lucene.Index.DirectoryReader reader, TestReopen test, int modify, bool hasChanges)
    {
        lock (createReaderMutex)
        {
            Lucene.Index.DirectoryReader r = null;
            if (test != null)
            {
                test.ModifyIndex(modify);
                r = test.OpenReader();
            }

            Lucene.Index.DirectoryReader refreshed = null;
            try
            {
                refreshed = DirectoryReader.OpenIfChanged(reader);
                if (refreshed == null)
                {
                    refreshed = reader;
                }
            }
            finally
            {
                if (refreshed == null && r != null)
                {
                    // Hit exception -- close opened reader
                    r.Dispose();
                }
            }

            if (hasChanges)
            {
                if (refreshed == reader)
                {
                    Fail("No new DirectoryReader instance created during refresh.");
                }
            }
            else
            {
                if (refreshed != reader)
                {
                    Fail("New DirectoryReader instance created during refresh even though index had no changes.");
                }
            }

            return new ReaderCouple(r, refreshed);
        }
    }

    public static void CreateIndex(Random random, Lucene.Store.Directory dir, bool multiSegment)
    {
        MergePolicy mp;
        if (multiSegment)
        {
            mp = NoMergePolicy.INSTANCE;
        }
        else
        {
            mp = new LogDocMergePolicy();
        }

        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, LuceneTestCase.NewIndexWriterConfig(random, new MockAnalyzer(random)).SetMergePolicy(mp));
        for (int i = 0; i < 100; i++)
        {
            w.AddDocument(CreateDocument(i, 4));
            if (multiSegment && (i % 10) == 0)
            {
                w.Commit();
            }
        }

        if (!multiSegment)
        {
            w.ForceMerge(1);
        }

        w.Dispose();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        if (multiSegment)
        {
            AssertTrue(r.Leaves().Count > 1);
        }
        else
        {
            AssertTrue(r.Leaves().Count == 1);
        }

        r.Dispose();
    }

    public static Lucene.Document.Document CreateDocument(int n, int numFields)
    {
        StringBuilder sb = new StringBuilder();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        sb.Append("a");
        sb.Append(n);
        FieldType customType2 = new FieldType(TextField.TYPE_STORED);
        customType2.SetTokenized(false);
        customType2.SetOmitNorms(true);
        FieldType customType3 = new FieldType();
        customType3.SetStored(true);
        doc.Add(new TextField("field1", sb.ToString(), Field.Store.YES));
        doc.Add(new Lucene.Document.Field("fielda", sb.ToString(), customType2));
        doc.Add(new Lucene.Document.Field("fieldb", sb.ToString(), customType3));
        sb.Append(" b");
        sb.Append(n);
        for (int i = 1; i < numFields; i++)
        {
            doc.Add(new TextField("field" + (i + 1), sb.ToString(), Field.Store.YES));
        }

        return doc;
    }

    internal static void ModifyIndex(int i, Lucene.Store.Directory dir)
    {
        switch (i)
        {
            case 0:
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: modify index");
                }

                Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
                w.DeleteDocuments(new Term("field2", "a11"));
                w.DeleteDocuments(new Term("field2", "b30"));
                w.Dispose();
                break;
            }

            case 1:
            {
                Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
                w.ForceMerge(1);
                w.Dispose();
                break;
            }

            case 2:
            {
                Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
                w.AddDocument(CreateDocument(101, 4));
                w.ForceMerge(1);
                w.AddDocument(CreateDocument(102, 4));
                w.AddDocument(CreateDocument(103, 4));
                w.Dispose();
                break;
            }

            case 3:
            {
                Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
                w.AddDocument(CreateDocument(101, 4));
                w.Dispose();
                break;
            }
        }
    }

    internal static void AssertReaderClosed(IndexReader reader, bool checkSubReaders)
    {
        AssertEquals(0, reader.GetRefCount());
        if (checkSubReaders && reader is CompositeReader)
        {
            // we cannot use reader context here, as reader is
            // already closed and calling getTopReaderContext() throws AlreadyClosed!
            IEnumerable<IndexReader> subReaders = ((CompositeReader)(reader)).GetSequentialSubReaders();
            foreach (IndexReader r in subReaders)
            {
                AssertReaderClosed(r, checkSubReaders);
            }
        }
    }

    internal abstract class TestReopen
    {
        public abstract Lucene.Index.DirectoryReader OpenReader();
        public abstract void ModifyIndex(int i);
    }

    internal class KeepAllCommits : IndexDeletionPolicy
    {
        public override void OnInit(IReadOnlyList<IndexCommit> commits)
        {
        }

        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
        }
    }

    public virtual void TestReopenOnCommit()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(new KeepAllCommits()).SetMaxBufferedDocs(-1).SetMergePolicy(NewLogMergePolicy(10)));
        for (int i = 0; i < 4; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            writer.AddDocument(doc);
            Dictionary<string, string> data = new Dictionary<string, string>();
            data.Put("index", i + "");
            writer.SetLiveCommitData(data.EntrySet());
            writer.Commit();
        }

        for (int i = 0; i < 4; i++)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
            Dictionary<string, string> data = new Dictionary<string, string>();
            data.Put("index", (4 + i) + "");
            writer.SetLiveCommitData(data.EntrySet());
            writer.Commit();
        }

        writer.Dispose();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(0, r.NumDocs());
        ICollection<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        foreach (IndexCommit commit in commits)
        {
            Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r, commit);
            AssertNotNull(r2);
            AssertTrue(r2 != r);
            IDictionary<string, string> s = commit.GetUserData();
            int v;
            if (s.Count == 0)
            {
                // First commit created by IW
                v = -1;
            }
            else
            {
                v = int.Parse(s["index"]);
            }

            if (v < 4)
            {
                AssertEquals(1 + v, r2.NumDocs());
            }
            else
            {
                AssertEquals(7 - v, r2.NumDocs());
            }

            r.Dispose();
            r = r2;
        }

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestOpenIfChangedNRTToCommit()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // Can't use RIW because it randomly commits:
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "value", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        IList<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        AssertEquals(1, commits.Count);
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(2, r.NumDocs());
        IndexReader r2 = DirectoryReader.OpenIfChanged(r, commits[0]);
        AssertNotNull(r2);
        r.Dispose();
        AssertEquals(1, r2.NumDocs());
        w.Dispose();
        r2.Dispose();
        dir.Dispose();
    }

    public virtual void TestOverDecRefDuringReopen()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "id", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "id2", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        // Open reader w/ one segment w/ 2 docs:
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        // Delete 1 doc from the segment:
        // System.out.println("TEST: now delete");
        w.DeleteDocuments(new Term("id", "id"));
        // System.out.println("TEST: now commit");
        w.Commit();
        // Fail when reopen tries to open the live docs file:
        dir.FailOn(new AnonymousFailure());
        // Now reopen:
        // System.out.println("TEST: now reopen");
        ExpectThrows<FakeIOException>(typeof(FakeIOException), (() =>
        {
            DirectoryReader.OpenIfChanged(r);
        }));
        IndexSearcher s = NewSearcher(r);
        AssertEquals(1, s.Count(new TermQuery(new Term("id", "id"))));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousFailure : MockDirectoryWrapper.Failure
    {
        internal bool failed;
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (failed)
            {
                return;
            }

            // System.out.println("failOn: ");
            // new Throwable().printStackTrace(System.out);
            if (CallStackContainsAnyOf("ReadLiveDocs"))
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: now fail; exc:");
                    new Exception().PrintStackTrace(DummySystem.@out);
                }

                failed = true;
                throw new FakeIOException();
            }
        }
    }

    public virtual void TestNPEAfterInvalidReindex1()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "id", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "id2", Field.Store.NO));
        w.AddDocument(doc);
        w.DeleteDocuments(new Term("id", "id"));
        w.Commit();
        w.Dispose();
        // Open reader w/ one segment w/ 2 docs, 1 deleted:
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        // Blow away the index:
        foreach (string fileName in dir.ListAll())
        {
            dir.DeleteFile(fileName);
        }

        w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "id", Field.Store.NO));
        doc.Add(new NumericDocValuesField("ndv", 13));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "id2", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "id2", Field.Store.NO));
        w.AddDocument(doc);
        w.UpdateNumericDocValue(new Term("id", "id"), "ndv", 17L);
        w.Commit();
        w.Dispose();
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DirectoryReader.OpenIfChanged(r);
        }));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNPEAfterInvalidReindex2()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "id", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "id2", Field.Store.NO));
        w.AddDocument(doc);
        w.DeleteDocuments(new Term("id", "id"));
        w.Commit();
        w.Dispose();
        // Open reader w/ one segment w/ 2 docs, 1 deleted:
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        // Blow away the index:
        foreach (string name in dir.ListAll())
        {
            dir.DeleteFile(name);
        }

        w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "id", Field.Store.NO));
        doc.Add(new NumericDocValuesField("ndv", 13));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "id2", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        w.Dispose();
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DirectoryReader.OpenIfChanged(r);
        }));
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test reopening backwards from a non-NRT reader (with document deletes)
    /// </summary>
    public virtual void TestNRTMdeletes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        SnapshotDeletionPolicy snapshotter = new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
        iwc.SetIndexDeletionPolicy(snapshotter);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        // make sure all index metadata is written out
        writer.Commit();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("key", "value1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("key", "value2", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        IndexCommit ic1 = snapshotter.Snapshot();
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("key", "value3", Field.Store.YES));
        writer.UpdateDocument(new Term("key", "value1"), doc);
        writer.Commit();
        IndexCommit ic2 = snapshotter.Snapshot();
        Lucene.Index.DirectoryReader latest = DirectoryReader.Open(ic2);
        AssertEquals(2, latest.Leaves().Count);
        // This reader will be used for searching against commit point 1
        Lucene.Index.DirectoryReader oldest = DirectoryReader.OpenIfChanged(latest, ic1);
        AssertEquals(1, oldest.Leaves().Count);
        // sharing same core
        AssertSame(latest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey(), oldest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey());
        latest.Dispose();
        oldest.Dispose();
        snapshotter.Release(ic1);
        snapshotter.Release(ic2);
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test reopening backwards from an NRT reader (with document deletes)
    /// </summary>
    public virtual void TestNRTMdeletes2()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        SnapshotDeletionPolicy snapshotter = new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
        iwc.SetIndexDeletionPolicy(snapshotter);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        // make sure all index metadata is written out
        writer.Commit();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("key", "value1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("key", "value2", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        IndexCommit ic1 = snapshotter.Snapshot();
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("key", "value3", Field.Store.YES));
        writer.UpdateDocument(new Term("key", "value1"), doc);
        Lucene.Index.DirectoryReader latest = DirectoryReader.Open(writer);
        AssertEquals(2, latest.Leaves().Count);
        // This reader will be used for searching against commit point 1
        Lucene.Index.DirectoryReader oldest = DirectoryReader.OpenIfChanged(latest, ic1);
        // This reader should not see the deletion:
        AssertEquals(2, oldest.NumDocs());
        AssertFalse(oldest.HasDeletions());
        snapshotter.Release(ic1);
        AssertEquals(1, oldest.Leaves().Count);
        // sharing same core
        AssertSame(latest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey(), oldest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey());
        latest.Dispose();
        oldest.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test reopening backwards from a non-NRT reader with DV updates
    /// </summary>
    public virtual void TestNRTMupdates()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        SnapshotDeletionPolicy snapshotter = new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
        iwc.SetIndexDeletionPolicy(snapshotter);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        // make sure all index metadata is written out
        writer.Commit();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("key", "value1", Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv", 1));
        writer.AddDocument(doc);
        writer.Commit();
        IndexCommit ic1 = snapshotter.Snapshot();
        writer.UpdateNumericDocValue(new Term("key", "value1"), "dv", 2);
        writer.Commit();
        IndexCommit ic2 = snapshotter.Snapshot();
        Lucene.Index.DirectoryReader latest = DirectoryReader.Open(ic2);
        AssertEquals(1, latest.Leaves().Count);
        // This reader will be used for searching against commit point 1
        Lucene.Index.DirectoryReader oldest = DirectoryReader.OpenIfChanged(latest, ic1);
        AssertEquals(1, oldest.Leaves().Count);
        // sharing same core
        AssertSame(latest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey(), oldest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey());
        NumericDocValues values = GetOnlyLeafReader(oldest).GetNumericDocValues("dv");
        AssertEquals(0, values.NextDoc());
        AssertEquals(1, values.LongValue());
        values = GetOnlyLeafReader(latest).GetNumericDocValues("dv");
        AssertEquals(0, values.NextDoc());
        AssertEquals(2, values.LongValue());
        latest.Dispose();
        oldest.Dispose();
        snapshotter.Release(ic1);
        snapshotter.Release(ic2);
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test reopening backwards from an NRT reader with DV updates
    /// </summary>
    public virtual void TestNRTMupdates2()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        SnapshotDeletionPolicy snapshotter = new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
        iwc.SetIndexDeletionPolicy(snapshotter);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        // make sure all index metadata is written out
        writer.Commit();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("key", "value1", Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv", 1));
        writer.AddDocument(doc);
        writer.Commit();
        IndexCommit ic1 = snapshotter.Snapshot();
        writer.UpdateNumericDocValue(new Term("key", "value1"), "dv", 2);
        Lucene.Index.DirectoryReader latest = DirectoryReader.Open(writer);
        AssertEquals(1, latest.Leaves().Count);
        // This reader will be used for searching against commit point 1
        Lucene.Index.DirectoryReader oldest = DirectoryReader.OpenIfChanged(latest, ic1);
        AssertEquals(1, oldest.Leaves().Count);
        // sharing same core
        AssertSame(latest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey(), oldest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey());
        NumericDocValues values = GetOnlyLeafReader(oldest).GetNumericDocValues("dv");
        AssertEquals(0, values.NextDoc());
        AssertEquals(1, values.LongValue());
        values = GetOnlyLeafReader(latest).GetNumericDocValues("dv");
        AssertEquals(0, values.NextDoc());
        AssertEquals(2, values.LongValue());
        latest.Dispose();
        oldest.Dispose();
        snapshotter.Release(ic1);
        writer.Dispose();
        dir.Dispose();
    }

    // LUCENE-5931: we make a "best effort" to catch this abuse and throw a clear(er)
    // exception than what would otherwise look like hard to explain index corruption during searching
    public virtual void TestDeleteIndexFilesWhileReaderStillOpen()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "value", Field.Store.NO));
        w.AddDocument(doc);
        // Creates single segment index:
        w.Dispose();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        // Abuse: remove all files while reader is open; one is supposed to use IW.deleteAll, or open a
        // new IW with OpenMode.CREATE instead:
        foreach (string file in dir.ListAll())
        {
            dir.DeleteFile(file);
        }

        w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "value", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "value2", Field.Store.NO));
        w.AddDocument(doc);
        // Writes same segment, this time with two documents:
        w.Commit();
        w.DeleteDocuments(new Term("field", "value2"));
        w.AddDocument(doc);
        // Writes another segments file, so openIfChanged sees that the index has in fact changed:
        w.Dispose();
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DirectoryReader.OpenIfChanged(r);
        }));
    }

    public virtual void TestReuseUnchangedLeafReaderOnDVUpdate()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        indexWriterConfig.SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, indexWriterConfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        doc.Add(new NumericDocValuesField("some_docvalue", 2));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(2, reader.NumDocs());
        AssertEquals(2, reader.MaxDoc());
        AssertEquals(0, reader.NumDeletedDocs());
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        writer.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField("some_docvalue", 1));
        writer.Commit();
        Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(reader);
        AssertNotSame(newReader, reader);
        reader.Dispose();
        reader = newReader;
        AssertEquals(2, reader.NumDocs());
        AssertEquals(2, reader.MaxDoc());
        AssertEquals(0, reader.NumDeletedDocs());
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "3", Field.Store.YES));
        doc.Add(new StringField("version", "3", Field.Store.YES));
        writer.UpdateDocument(new Term("id", "3"), doc);
        writer.Commit();
        newReader = DirectoryReader.OpenIfChanged(reader);
        AssertNotSame(newReader, reader);
        AssertEquals(2, newReader.GetSequentialSubReaders().Count);
        AssertEquals(1, reader.GetSequentialSubReaders().Count);
        AssertSame(reader.GetSequentialSubReaders()[0], newReader.GetSequentialSubReaders()[0]);
        reader.Dispose();
        reader = newReader;
        AssertEquals(3, reader.NumDocs());
        AssertEquals(3, reader.MaxDoc());
        AssertEquals(0, reader.NumDeletedDocs());
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestReopenWithExecutor()
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        ExecutorService executorService1 = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            CreateIndex(Random(), dir1, false);
            PerformDefaultTests(new AnonymousTestReopen3(dir1, executorService1));
        }
        finally
        {
            executorService1.Shutdown();
        }

        dir1.Dispose();
        Lucene.Store.Directory dir2 = NewDirectory();
        ExecutorService executorService2 = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            CreateIndex(Random(), dir2, true);
            PerformDefaultTests(new AnonymousTestReopen4(dir2, executorService2));
        }
        finally
        {
            executorService2.Shutdown();
        }

        dir2.Dispose();
    }

    private sealed class AnonymousTestReopen3 : TestReopen
    {
        private readonly Lucene.Store.Directory dir1;
        private readonly ExecutorService executorService1;
        public AnonymousTestReopen3(Lucene.Store.Directory dir1, ExecutorService executorService1)
        {
            this.dir1 = dir1;
            this.executorService1 = executorService1;
        }

        public override void ModifyIndex(int i)
        {
            TestDirectoryReaderReopen.ModifyIndex(i, dir1);
        }

        public override Lucene.Index.DirectoryReader OpenReader()
        {
            return DirectoryReader.Open(dir1, executorService1);
        }
    }

    private sealed class AnonymousTestReopen4 : TestReopen
    {
        private readonly Lucene.Store.Directory dir2;
        private readonly ExecutorService executorService2;
        public AnonymousTestReopen4(Lucene.Store.Directory dir2, ExecutorService executorService2)
        {
            this.dir2 = dir2;
            this.executorService2 = executorService2;
        }

        public override void ModifyIndex(int i)
        {
            TestDirectoryReaderReopen.ModifyIndex(i, dir2);
        }

        public override Lucene.Index.DirectoryReader OpenReader()
        {
            return DirectoryReader.Open(dir2, executorService2);
        }
    }

    public virtual void TestCommitReopenWithExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            DoTestReopenWithCommit(Random(), dir, true, executorService);
        }
        finally
        {
            executorService.Shutdown();
        }

        dir.Dispose();
    }

    private void DoTestReopenWithCommit(Random random, Lucene.Store.Directory dir, bool withReopen, ExecutorService executorService)
    {
        Lucene.Index.IndexWriter iwriter = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(random)).SetOpenMode(OpenMode.CREATE).SetMergeScheduler(new SerialMergeScheduler()).SetMergePolicy(NewLogMergePolicy()));
        iwriter.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir, executorService);
        try
        {
            int M = 3;
            FieldType customType = new FieldType(TextField.TYPE_STORED);
            customType.SetTokenized(false);
            FieldType customType2 = new FieldType(TextField.TYPE_STORED);
            customType2.SetTokenized(false);
            customType2.SetOmitNorms(true);
            FieldType customType3 = new FieldType();
            customType3.SetStored(true);
            for (int i = 0; i < 4; i++)
            {
                for (int j = 0; j < M; j++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(NewField("id", i + "_" + j, customType));
                    doc.Add(NewField("id2", i + "_" + j, customType2));
                    doc.Add(NewField("id3", i + "_" + j, customType3));
                    if (i > 0)
                    {
                        int k = i - 1;
                        int n = j + k * M;
                        Lucene.Document.Document prevIterationDoc = reader.StoredFields().Document(n);
                        AssertNotNull(prevIterationDoc);
                        string id = prevIterationDoc["id"];
                        AssertEquals(k + "_" + j, id);
                    }

                    iwriter.AddDocument(doc);
                }

                iwriter.Commit();
                if (withReopen)
                {
                    Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(reader, executorService);
                    if (r2 != null)
                    {
                        reader.Dispose();
                        reader = r2;
                    }
                }
                else
                {
                    reader.Dispose();
                    reader = DirectoryReader.Open(dir, executorService);
                }
            }
        }
        finally
        {
            iwriter.Dispose();
            reader.Dispose();
        }
    }

    public virtual void TestCommitRecreateWithExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            DoTestReopenWithCommit(Random(), dir, false, executorService);
        }
        finally
        {
            executorService.Shutdown();
        }

        dir.Dispose();
    }

    public virtual void TestThreadSafetyWithExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // NOTE: this also controls the number of threads!
        int n = TestUtil.NextInt(Random(), 20, 40);
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
            for (int i = 0; i < n; i++)
            {
                writer.AddDocument(CreateDocument(i, 3));
            }

            writer.ForceMerge(1);
            writer.Dispose();
            TestReopen test = new AnonymousTestReopen5(dir, n, executorService);
            IList<ReaderCouple> readers = Collections.SynchronizedList(new List<ReaderCouple>());
            Lucene.Index.DirectoryReader firstReader = DirectoryReader.Open(dir, executorService);
            Lucene.Index.DirectoryReader reader = firstReader;
            ReaderThread[] threads = new ReaderThread[n];
            ICollection<Lucene.Index.DirectoryReader> readersToClose = Collections.SynchronizedSet(new HashSet<Lucene.Index.DirectoryReader>());
            for (int i = 0; i < n; i++)
            {
                if (i % 2 == 0)
                {
                    Lucene.Index.DirectoryReader refreshed = DirectoryReader.OpenIfChanged(reader, executorService);
                    if (refreshed != null)
                    {
                        readersToClose.Add(reader);
                        reader = refreshed;
                    }
                }

                Lucene.Index.DirectoryReader r = reader;
                int index = i;
                ReaderThreadTask task;
                if (i < 4 || (i >= 10 && i < 14) || i > 18)
                {
                    task = new AnonymousReaderThreadTask2(this, index, r, test, readersToClose, readers, executorService);
                }
                else
                {
                    task = new AnonymousReaderThreadTask3(readers);
                }

                threads[i] = new ReaderThread(task);
                threads[i].Start();
            }

            lock (this)
            {
                this.Wait(1000);
            }

            for (int i = 0; i < n; i++)
            {
                if (threads[i] != null)
                {
                    threads[i].StopThread();
                }
            }

            for (int i = 0; i < n; i++)
            {
                if (threads[i] != null)
                {
                    threads[i].Join();
                    if (threads[i].error != null)
                    {
                        string msg = "Error occurred in thread " + threads[i].GetName() + ":\n" + threads[i].error.GetMessage();
                        Fail(msg);
                    }
                }
            }

            foreach (Lucene.Index.DirectoryReader readerToClose in readersToClose)
            {
                readerToClose.Dispose();
            }

            firstReader.Dispose();
            reader.Dispose();
            foreach (Lucene.Index.DirectoryReader readerToClose in readersToClose)
            {
                AssertReaderClosed(readerToClose, true);
            }

            AssertReaderClosed(reader, true);
            AssertReaderClosed(firstReader, true);
            dir.Dispose();
        }
        finally
        {
            executorService.Shutdown();
        }
    }

    private sealed class AnonymousTestReopen5 : TestReopen
    {
        public override void ModifyIndex(int i)
        {
            Lucene.Index.IndexWriter modifier = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
            modifier.AddDocument(CreateDocument(n + i, 6));
            modifier.Dispose();
        }

        public override Lucene.Index.DirectoryReader OpenReader()
        {
            return DirectoryReader.Open(dir, executorService);
        }

        private readonly Lucene.Store.Directory dir;
        private readonly // NOTE: this also controls the number of threads!
        int n;
        private readonly ExecutorService executorService;
        public AnonymousTestReopen5(Lucene.Store.Directory dir, // NOTE: this also controls the number of threads!
        int n, ExecutorService executorService)
        {
            this.dir = dir;
            this.n = n;
            this.executorService = executorService;
        }
    }

    private sealed class AnonymousReaderThreadTask2 : ReaderThreadTask
    {
        public override void Run()
        {
            Random rnd = LuceneTestCase.Random();
            while (!stopped)
            {
                if (index % 2 == 0)
                {
                    // refresh reader synchronized
                    ReaderCouple c = (this.pclass.RefreshReader(r, test, index, true));
                    readersToClose.Add(c.newReader);
                    readersToClose.Add(c.refreshedReader);
                    readers.Add(c);
                    // prevent too many readers
                    break;
                }
                else
                {
                    // not synchronized
                    Lucene.Index.DirectoryReader refreshed = DirectoryReader.OpenIfChanged(r, executorService);
                    if (refreshed == null)
                    {
                        refreshed = r;
                    }

                    IndexSearcher searcher = NewSearcher(refreshed);
                    ScoreDoc[] hits = searcher.Search(new TermQuery(new Term("field1", "a" + rnd.NextInt(refreshed.MaxDoc()))), 1000).scoreDocs;
                    if (hits.Length > 0)
                    {
                        searcher.StoredFields().Document(hits[0].doc);
                    }

                    if (refreshed != r)
                    {
                        refreshed.Dispose();
                    }
                }

                lock (this)
                {
                    this.Wait(TestUtil.NextInt(Random(), 1, 100));
                }
            }
        }

        private readonly TestDirectoryReaderReopen pclass;
        private readonly int index;
        private readonly Lucene.Index.DirectoryReader r;
        private readonly TestReopen test;
        private readonly ICollection<Lucene.Index.DirectoryReader> readersToClose;
        private readonly IList<ReaderCouple> readers;
        private readonly ExecutorService executorService;
        public AnonymousReaderThreadTask2(TestDirectoryReaderReopen pclass, int index, Lucene.Index.DirectoryReader r, TestReopen test, ICollection<Lucene.Index.DirectoryReader> readersToClose, IList<ReaderCouple> readers, ExecutorService executorService)
        {
            this.pclass = pclass;
            this.index = index;
            this.r = r;
            this.test = test;
            this.readersToClose = readersToClose;
            this.readers = readers;
            this.executorService = executorService;
        }
    }

    private sealed class AnonymousReaderThreadTask3 : ReaderThreadTask
    {
        public override void Run()
        {
            Random rnd = LuceneTestCase.Random();
            while (!stopped)
            {
                int numReaders = readers.Count;
                if (numReaders > 0)
                {
                    ReaderCouple c = readers[rnd.NextInt(numReaders)];
                    TestDirectoryReader.AssertIndexEquals(c.newReader, c.refreshedReader);
                }

                lock (this)
                {
                    this.Wait(TestUtil.NextInt(Random(), 1, 100));
                }
            }
        }

        private readonly IList<ReaderCouple> readers;
        public AnonymousReaderThreadTask3(IList<ReaderCouple> readers)
        {
            this.readers = readers;
        }
    }

    public virtual void TestReopenOnCommitWithExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(new KeepAllCommits()).SetMaxBufferedDocs(-1).SetMergePolicy(NewLogMergePolicy(10)));
            for (int i = 0; i < 4; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewStringField("id", "" + i, Field.Store.NO));
                writer.AddDocument(doc);
                Dictionary<string, string> data = new Dictionary<string, string>();
                data.Put("index", i + "");
                writer.SetLiveCommitData(data.EntrySet());
                writer.Commit();
            }

            for (int i = 0; i < 4; i++)
            {
                writer.DeleteDocuments(new Term("id", "" + i));
                Dictionary<string, string> data = new Dictionary<string, string>();
                data.Put("index", (4 + i) + "");
                writer.SetLiveCommitData(data.EntrySet());
                writer.Commit();
            }

            writer.Dispose();
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir, executorService);
            AssertEquals(0, r.NumDocs());
            IList<IndexCommit> commits = DirectoryReader.ListCommits(dir);
            foreach (IndexCommit commit in commits)
            {
                Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r, commit);
                AssertNotNull(r2);
                AssertTrue(r2 != r);
                IDictionary<string, string> s = commit.GetUserData();
                int v;
                if (s.Count == 0)
                {
                    v = -1;
                }
                else
                {
                    v = int.Parse(s["index"]);
                }

                if (v < 4)
                {
                    AssertEquals(1 + v, r2.NumDocs());
                }
                else
                {
                    AssertEquals(7 - v, r2.NumDocs());
                }

                r.Dispose();
                r = r2;
            }

            r.Dispose();
            dir.Dispose();
        }
        finally
        {
            executorService.Shutdown();
        }
    }

    public virtual void TestOpenIfChangedNRTToCommitWithExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("field", "value", Field.Store.NO));
            w.AddDocument(doc);
            w.Commit();
            IList<IndexCommit> commits = DirectoryReader.ListCommits(dir);
            AssertEquals(1, commits.Count);
            w.AddDocument(doc);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            AssertEquals(2, r.NumDocs());
            IndexReader r2 = DirectoryReader.OpenIfChanged(r, commits[0], executorService);
            AssertNotNull(r2);
            r.Dispose();
            AssertEquals(1, r2.NumDocs());
            w.Dispose();
            r2.Dispose();
            dir.Dispose();
        }
        finally
        {
            executorService.Shutdown();
        }
    }

    public virtual void TestOverDecRefDuringReopenWithExecutor()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
            iwc.SetCodec(TestUtil.GetDefaultCodec());
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "id", Field.Store.NO));
            w.AddDocument(doc);
            doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "id2", Field.Store.NO));
            w.AddDocument(doc);
            w.Commit();
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir, executorService);
            w.DeleteDocuments(new Term("id", "id"));
            w.Commit();
            dir.FailOn(new AnonymousFailure1());
            ExpectThrows(typeof(FakeIOException), (() =>
            {
                DirectoryReader.OpenIfChanged(r, executorService);
            }));
            IndexSearcher s = NewSearcher(r);
            AssertEquals(1, s.Count(new TermQuery(new Term("id", "id"))));
            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
        finally
        {
            executorService.Shutdown();
        }
    }

    private sealed class AnonymousFailure1 : MockDirectoryWrapper.Failure
    {
        internal bool failed;
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (failed)
            {
                return;
            }

            if (CallStackContainsAnyOf("readLiveDocs"))
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: now fail; exc:");
                    new Exception().PrintStackTrace(DummySystem.@out);
                }

                failed = true;
                throw new FakeIOException();
            }
        }
    }

    public virtual void TestNPEAfterInvalidReindex1WithExecutor()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "id", Field.Store.NO));
            w.AddDocument(doc);
            doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "id2", Field.Store.NO));
            w.AddDocument(doc);
            w.DeleteDocuments(new Term("id", "id"));
            w.Commit();
            w.Dispose();
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir, executorService);
            foreach (string fileName in dir.ListAll())
            {
                dir.DeleteFile(fileName);
            }

            w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
            doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "id", Field.Store.NO));
            doc.Add(new NumericDocValuesField("ndv", 13));
            w.AddDocument(doc);
            doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "id2", Field.Store.NO));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "id2", Field.Store.NO));
            w.AddDocument(doc);
            w.UpdateNumericDocValue(new Term("id", "id"), "ndv", 17L);
            w.Commit();
            w.Dispose();
            ExpectThrows(typeof(InvalidOperationException), (() =>
            {
                DirectoryReader.OpenIfChanged(r, executorService);
            }));
            r.Dispose();
            dir.Dispose();
        }
        finally
        {
            executorService.Shutdown();
        }
    }

    public virtual void TestNPEAfterInvalidReindex2WithExecutor()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "id", Field.Store.NO));
            w.AddDocument(doc);
            doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "id2", Field.Store.NO));
            w.AddDocument(doc);
            w.DeleteDocuments(new Term("id", "id"));
            w.Commit();
            w.Dispose();
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir, executorService);
            foreach (string name in dir.ListAll())
            {
                dir.DeleteFile(name);
            }

            w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
            doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "id", Field.Store.NO));
            doc.Add(new NumericDocValuesField("ndv", 13));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "id2", Field.Store.NO));
            w.AddDocument(doc);
            w.Commit();
            w.Dispose();
            ExpectThrows(typeof(InvalidOperationException), (() =>
            {
                DirectoryReader.OpenIfChanged(r, executorService);
            }));
            r.Dispose();
            dir.Dispose();
        }
        finally
        {
            executorService.Shutdown();
        }
    }

    public virtual void TestNRTMdeletesWithExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
            SnapshotDeletionPolicy snapshotter = new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
            iwc.SetIndexDeletionPolicy(snapshotter);
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
            writer.Commit();
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("key", "value1", Field.Store.YES));
            writer.AddDocument(doc);
            doc = new Lucene.Document.Document();
            doc.Add(new StringField("key", "value2", Field.Store.YES));
            writer.AddDocument(doc);
            writer.Commit();
            IndexCommit ic1 = snapshotter.Snapshot();
            doc = new Lucene.Document.Document();
            doc.Add(new StringField("key", "value3", Field.Store.YES));
            writer.UpdateDocument(new Term("key", "value1"), doc);
            writer.Commit();
            IndexCommit ic2 = snapshotter.Snapshot();
            Lucene.Index.DirectoryReader latest = DirectoryReader.Open(ic2, executorService);
            AssertEquals(2, latest.Leaves().Count);
            Lucene.Index.DirectoryReader oldest = DirectoryReader.OpenIfChanged(latest, ic1, executorService);
            AssertEquals(1, oldest.Leaves().Count);
            AssertSame(latest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey(), oldest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey());
            latest.Dispose();
            oldest.Dispose();
            snapshotter.Release(ic1);
            snapshotter.Release(ic2);
            writer.Dispose();
            dir.Dispose();
        }
        finally
        {
            executorService.Shutdown();
        }
    }

    public virtual void TestNRTMdeletes2WithExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
            SnapshotDeletionPolicy snapshotter = new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
            iwc.SetIndexDeletionPolicy(snapshotter);
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
            writer.Commit();
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("key", "value1", Field.Store.YES));
            writer.AddDocument(doc);
            doc = new Lucene.Document.Document();
            doc.Add(new StringField("key", "value2", Field.Store.YES));
            writer.AddDocument(doc);
            writer.Commit();
            IndexCommit ic1 = snapshotter.Snapshot();
            doc = new Lucene.Document.Document();
            doc.Add(new StringField("key", "value3", Field.Store.YES));
            writer.UpdateDocument(new Term("key", "value1"), doc);
            Lucene.Index.DirectoryReader latest = DirectoryReader.Open(writer);
            AssertEquals(2, latest.Leaves().Count);
            Lucene.Index.DirectoryReader oldest = DirectoryReader.OpenIfChanged(latest, ic1, executorService);
            AssertEquals(2, oldest.NumDocs());
            AssertFalse(oldest.HasDeletions());
            snapshotter.Release(ic1);
            AssertEquals(1, oldest.Leaves().Count);
            AssertSame(latest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey(), oldest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey());
            latest.Dispose();
            oldest.Dispose();
            writer.Dispose();
            dir.Dispose();
        }
        finally
        {
            executorService.Shutdown();
        }
    }

    public virtual void TestNRTMupdatesWithExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SnapshotDeletionPolicy snapshotter = new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
            iwc.SetIndexDeletionPolicy(snapshotter);
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
            writer.Commit();
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("key", "value1", Field.Store.YES));
            doc.Add(new NumericDocValuesField("dv", 1));
            writer.AddDocument(doc);
            writer.Commit();
            IndexCommit ic1 = snapshotter.Snapshot();
            writer.UpdateNumericDocValue(new Term("key", "value1"), "dv", 2);
            writer.Commit();
            IndexCommit ic2 = snapshotter.Snapshot();
            Lucene.Index.DirectoryReader latest = DirectoryReader.Open(ic2, executorService);
            AssertEquals(1, latest.Leaves().Count);
            Lucene.Index.DirectoryReader oldest = DirectoryReader.OpenIfChanged(latest, ic1, executorService);
            AssertEquals(1, oldest.Leaves().Count);
            AssertSame(latest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey(), oldest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey());
            NumericDocValues values = GetOnlyLeafReader(oldest).GetNumericDocValues("dv");
            AssertEquals(0, values.NextDoc());
            AssertEquals(1, values.LongValue());
            values = GetOnlyLeafReader(latest).GetNumericDocValues("dv");
            AssertEquals(0, values.NextDoc());
            AssertEquals(2, values.LongValue());
            latest.Dispose();
            oldest.Dispose();
            snapshotter.Release(ic1);
            snapshotter.Release(ic2);
            writer.Dispose();
            dir.Dispose();
        }
        finally
        {
            executorService.Shutdown();
        }
    }

    public virtual void TestNRTMupdates2WithExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SnapshotDeletionPolicy snapshotter = new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
            iwc.SetIndexDeletionPolicy(snapshotter);
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
            writer.Commit();
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("key", "value1", Field.Store.YES));
            doc.Add(new NumericDocValuesField("dv", 1));
            writer.AddDocument(doc);
            writer.Commit();
            IndexCommit ic1 = snapshotter.Snapshot();
            writer.UpdateNumericDocValue(new Term("key", "value1"), "dv", 2);
            Lucene.Index.DirectoryReader latest = DirectoryReader.Open(writer);
            AssertEquals(1, latest.Leaves().Count);
            Lucene.Index.DirectoryReader oldest = DirectoryReader.OpenIfChanged(latest, ic1, executorService);
            AssertEquals(1, oldest.Leaves().Count);
            AssertSame(latest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey(), oldest.Leaves()[0].Reader().GetCoreCacheHelper().GetKey());
            NumericDocValues values = GetOnlyLeafReader(oldest).GetNumericDocValues("dv");
            AssertEquals(0, values.NextDoc());
            AssertEquals(1, values.LongValue());
            values = GetOnlyLeafReader(latest).GetNumericDocValues("dv");
            AssertEquals(0, values.NextDoc());
            AssertEquals(2, values.LongValue());
            latest.Dispose();
            oldest.Dispose();
            snapshotter.Release(ic1);
            writer.Dispose();
            dir.Dispose();
        }
        finally
        {
            executorService.Shutdown();
        }
    }

    public virtual void TestDeleteIndexFilesWhileReaderStillOpenWithExecutor()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("field", "value", Field.Store.NO));
            w.AddDocument(doc);
            w.Dispose();
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir, executorService);
            foreach (string file in dir.ListAll())
            {
                dir.DeleteFile(file);
            }

            w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
            doc = new Lucene.Document.Document();
            doc.Add(NewStringField("field", "value", Field.Store.NO));
            w.AddDocument(doc);
            doc = new Lucene.Document.Document();
            doc.Add(NewStringField("field", "value2", Field.Store.NO));
            w.AddDocument(doc);
            w.Commit();
            w.DeleteDocuments(new Term("field", "value2"));
            w.AddDocument(doc);
            w.Dispose();
            ExpectThrows(typeof(InvalidOperationException), (() =>
            {
                DirectoryReader.OpenIfChanged(r, executorService);
            }));
            r.Dispose();
            dir.Dispose();
        }
        finally
        {
            executorService.Shutdown();
        }
    }

    public virtual void TestReuseUnchangedLeafReaderOnDVUpdateWithExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReaderReopen"));
        try
        {
            Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
            indexWriterConfig.SetMergePolicy(NoMergePolicy.INSTANCE);
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, indexWriterConfig);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "1", Field.Store.YES));
            doc.Add(new StringField("version", "1", Field.Store.YES));
            doc.Add(new NumericDocValuesField("some_docvalue", 2));
            writer.AddDocument(doc);
            doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "2", Field.Store.YES));
            doc.Add(new StringField("version", "1", Field.Store.YES));
            writer.AddDocument(doc);
            writer.Commit();
            Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir, executorService);
            AssertEquals(2, reader.NumDocs());
            AssertEquals(2, reader.MaxDoc());
            AssertEquals(0, reader.NumDeletedDocs());
            doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "1", Field.Store.YES));
            doc.Add(new StringField("version", "2", Field.Store.YES));
            writer.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField("some_docvalue", 1));
            writer.Commit();
            Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(reader, executorService);
            AssertNotSame(newReader, reader);
            reader.Dispose();
            reader = newReader;
            AssertEquals(2, reader.NumDocs());
            AssertEquals(2, reader.MaxDoc());
            AssertEquals(0, reader.NumDeletedDocs());
            doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "3", Field.Store.YES));
            doc.Add(new StringField("version", "3", Field.Store.YES));
            writer.UpdateDocument(new Term("id", "3"), doc);
            writer.Commit();
            newReader = DirectoryReader.OpenIfChanged(reader, executorService);
            AssertNotSame(newReader, reader);
            AssertEquals(2, newReader.GetSequentialSubReaders().Count);
            AssertEquals(1, reader.GetSequentialSubReaders().Count);
            AssertSame(reader.GetSequentialSubReaders()[0], newReader.GetSequentialSubReaders()[0]);
            reader.Dispose();
            reader = newReader;
            AssertEquals(3, reader.NumDocs());
            AssertEquals(3, reader.MaxDoc());
            AssertEquals(0, reader.NumDeletedDocs());
            IOUtils.Dispose(reader, writer, dir);
        }
        finally
        {
            executorService.Shutdown();
        }
    }
}