using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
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

namespace Org.Apache.Lucene.Index;
public class TestIndexWriterCommit : LuceneTestCase
{
    /*
     * Simple test for "commit on close": open writer then
     * add a bunch of docs, making sure reader does not see
     * these docs until writer is closed.
     */
    public virtual void TestCommitOnClose()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 14; i++)
        {
            TestIndexWriter.AddDoc(writer);
        }

        writer.Dispose();
        Term searchTerm = new Term("content", "aaa");
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
        AssertEquals("first number of hits", 14, hits.Length);
        reader.Dispose();
        reader = DirectoryReader.Open(dir);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 11; j++)
            {
                TestIndexWriter.AddDoc(writer);
            }

            IndexReader r = DirectoryReader.Open(dir);
            searcher = NewSearcher(r);
            hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
            AssertEquals("reader incorrectly sees changes from writer", 14, hits.Length);
            r.Dispose();
            AssertTrue("reader should have still been current", reader.IsCurrent());
        }

        // Now, close the writer:
        writer.Dispose();
        AssertFalse("reader should not be current now", reader.IsCurrent());
        IndexReader r = DirectoryReader.Open(dir);
        searcher = NewSearcher(r);
        hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
        AssertEquals("reader did not see changes after writer was closed", 47, hits.Length);
        r.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    /*
     * Simple test for "commit on close": open writer, then
     * add a bunch of docs, making sure reader does not see
     * them until writer has closed.  Then instead of
     * closing the writer, call abort and verify reader sees
     * nothing was added.  Then verify we can open the index
     * and add docs to it.
     */
    public virtual void TestCommitOnCloseAbort()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10));
        for (int i = 0; i < 14; i++)
        {
            TestIndexWriter.AddDoc(writer);
        }

        writer.Dispose();
        Term searchTerm = new Term("content", "aaa");
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
        AssertEquals("first number of hits", 14, hits.Length);
        reader.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(10));
        for (int j = 0; j < 17; j++)
        {
            TestIndexWriter.AddDoc(writer);
        }

        // Delete all docs:
        writer.DeleteDocuments(searchTerm);
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
        AssertEquals("reader incorrectly sees changes from writer", 14, hits.Length);
        reader.Dispose();
        // Now, close the writer:
        writer.Rollback();
        TestIndexWriter.AssertNoUnreferencedFiles(dir, "unreferenced files remain after rollback()");
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
        AssertEquals("saw changes after writer.abort", 14, hits.Length);
        reader.Dispose();
        // Now make sure we can re-open the index, add docs,
        // and all is good:
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(10));
        for (int i = 0; i < 12; i++)
        {
            for (int j = 0; j < 17; j++)
            {
                TestIndexWriter.AddDoc(writer);
            }

            IndexReader r = DirectoryReader.Open(dir);
            searcher = NewSearcher(r);
            hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
            AssertEquals("reader incorrectly sees changes from writer", 14, hits.Length);
            r.Dispose();
        }

        writer.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        searcher = NewSearcher(r);
        hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
        AssertEquals("didn't see changes after close", 218, hits.Length);
        r.Dispose();
        dir.Dispose();
    }

    /*
     * Verify that a writer with "commit on close" indeed
     * cleans up the temp segments created after opening
     * that are not referenced by the starting segments
     * file.  We check this by using MockDirectoryWrapper to
     * measure max temp disk space used.
     */
    // TODO: can this write less docs/indexes?
    public virtual void TestCommitOnCloseDiskUsage()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        Analyzer analyzer;
        if (Random().NextBoolean())
        {
            // no payloads
            analyzer = new AnonymousAnalyzer();
        }
        else
        {
            // fixed length payloads
            int length = Random().NextInt(200);
            analyzer = new AnonymousAnalyzer1(length);
        }

        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(10).SetReaderPooling(false).SetMergePolicy(NewLogMergePolicy(10)));
        for (int j = 0; j < 30; j++)
        {
            TestIndexWriter.AddDocWithIndex(writer, j);
        }

        writer.Dispose();
        dir.ResetMaxUsedSizeInBytes();
        dir.SetTrackDiskUsage(true);
        long startDiskUsage = dir.GetMaxUsedSizeInBytes();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(10).SetMergeScheduler(new SerialMergeScheduler()).SetReaderPooling(false).SetMergePolicy(NewLogMergePolicy(10)));
        for (int j = 0; j < 1470; j++)
        {
            TestIndexWriter.AddDocWithIndex(writer, j);
        }

        long midDiskUsage = dir.GetMaxUsedSizeInBytes();
        dir.ResetMaxUsedSizeInBytes();
        writer.ForceMerge(1);
        writer.Dispose();
        DirectoryReader.Open(dir).Dispose();
        long endDiskUsage = dir.GetMaxUsedSizeInBytes();
        // Ending index is 50X as large as starting index; due
        // to 3X disk usage normally we allow 150X max
        // transient usage.  If something is wrong w/ deleter
        // and it doesn't delete intermediate segments then it
        // will exceed this 150X:
        // System.out.println("start " + startDiskUsage + "; mid " + midDiskUsage + ";end " +
        // endDiskUsage);
        AssertTrue("writer used too much space while adding documents: mid=" + midDiskUsage + " start=" + startDiskUsage + " end=" + endDiskUsage + " max=" + (startDiskUsage * 150), midDiskUsage < 150 * startDiskUsage);
        AssertTrue("writer used too much space after close: endDiskUsage=" + endDiskUsage + " startDiskUsage=" + startDiskUsage + " max=" + (startDiskUsage * 150), endDiskUsage < 150 * startDiskUsage);
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.WHITESPACE, true));
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(tokenizer, new MockFixedLengthPayloadFilter(Random(), tokenizer, length));
        }

        private readonly // fixed length payloads
        int length;
        public AnonymousAnalyzer1(// fixed length payloads
        int length)
        {
            this.length = length;
        }
    }

    /*
     * Verify that calling forceMerge when writer is open for
     * "commit on close" works correctly both for rollback()
     * and close().
     */
    public virtual void TestCommitOnCloseForceMerge()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10).SetMergePolicy(NewLogMergePolicy(10)));
        for (int j = 0; j < 17; j++)
        {
            TestIndexWriter.AddDocWithIndex(writer, j);
        }

        writer.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        writer.ForceMerge(1);
        // Open a reader before closing (commiting) the writer:
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        // Reader should see index as multi-seg at this
        // point:
        AssertTrue("Reader incorrectly sees one segment", reader.Leaves().Count > 1);
        reader.Dispose();
        // Abort the writer:
        writer.Rollback();
        TestIndexWriter.AssertNoUnreferencedFiles(dir, "aborted writer after forceMerge");
        // Open a reader after aborting writer:
        reader = DirectoryReader.Open(dir);
        // Reader should still see index as multi-segment
        AssertTrue("Reader incorrectly sees one segment", reader.Leaves().Count > 1);
        reader.Dispose();
        if (VERBOSE)
        {
            System.@out.Println("TEST: do real full merge");
        }

        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        writer.ForceMerge(1);
        writer.Dispose();
        if (VERBOSE)
        {
            System.@out.Println("TEST: writer closed");
        }

        TestIndexWriter.AssertNoUnreferencedFiles(dir, "aborted writer after forceMerge");
        // Open a reader after aborting writer:
        reader = DirectoryReader.Open(dir);
        // Reader should see index as one segment
        AssertEquals("Reader incorrectly sees more than one segment", 1, reader.Leaves().Count);
        reader.Dispose();
        dir.Dispose();
    }

    // LUCENE-2095: make sure with multiple threads commit
    // doesn't return until all changes are in fact in the
    // index
    public virtual void TestCommitThreadSafety()
    {
        int NUM_THREADS = 5;
        int maxIterations = 10;
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        TestUtil.ReduceOpenFiles(w.w);
        w.Commit();
        AtomicBoolean failed = new AtomicBoolean();
        ThreadWrapper[] threads = new ThreadWrapper[NUM_THREADS];
        for (int i = 0; i < NUM_THREADS; i++)
        {
            int finalI = i;
            threads[i] = new AnonymousThreadWrapper(dir, maxIterations, failed, finalI, w);
            threads[i].Start();
        }

        for (int i = 0; i < NUM_THREADS; i++)
        {
            threads[i].Join();
        }

        AssertFalse(failed.Get());
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
                Org.Apache.Lucene.Document.Field f = NewStringField("f", "", Field.Store.NO);
                doc.Add(f);
                int iterations = 0;
                int count = 0;
                do
                {
                    if (failed.Get())
                        break;
                    for (int j = 0; j < 10; j++)
                    {
                        string s = finalI + "_" + String.ValueOf(count++);
                        f.SetStringValue(s);
                        w.AddDocument(doc);
                        w.Commit();
                        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
                        AssertNotNull(r2);
                        AssertTrue(r2 != r);
                        r.Dispose();
                        r = r2;
                        AssertEquals("term=f:" + s + "; r=" + r, 1, r.DocFreq(new Term("f", s)));
                    }
                }
                while (++iterations < maxIterations);
                r.Dispose();
            }
            catch (Exception t)
            {
                failed.Set(true);
                throw new Exception(t);
            }
        }

        private readonly Org.Apache.Lucene.Store.Directory dir;
        private readonly int maxIterations;
        private readonly AtomicBoolean failed;
        private readonly int finalI;
        private readonly RandomIndexWriter w;
        public AnonymousThreadWrapper(Org.Apache.Lucene.Store.Directory dir, int maxIterations, AtomicBoolean failed, int finalI, RandomIndexWriter w)
        {
            this.dir = dir;
            this.maxIterations = maxIterations;
            this.failed = failed;
            this.finalI = finalI;
            this.w = w;
        }
    }

    // LUCENE-1044: test writer.commit() when ac=false
    public virtual void TestForceCommit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(5)));
        writer.Commit();
        for (int i = 0; i < 23; i++)
            TestIndexWriter.AddDoc(writer);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs());
        writer.Commit();
        Org.Apache.Lucene.Index.DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader);
        AssertNotNull(reader2);
        AssertEquals(0, reader.NumDocs());
        AssertEquals(23, reader2.NumDocs());
        reader.Dispose();
        for (int i = 0; i < 17; i++)
            TestIndexWriter.AddDoc(writer);
        AssertEquals(23, reader2.NumDocs());
        reader2.Dispose();
        reader = DirectoryReader.Open(dir);
        AssertEquals(23, reader.NumDocs());
        reader.Dispose();
        writer.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(40, reader.NumDocs());
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestFutureCommit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(NoDeletionPolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        w.AddDocument(doc);
        // commit to "first"
        Dictionary<string, string> commitData = new Dictionary();
        commitData.Put("tag", "first");
        w.SetLiveCommitData(commitData.EntrySet());
        w.Commit();
        // commit to "second"
        w.AddDocument(doc);
        commitData.Put("tag", "second");
        w.SetLiveCommitData(commitData.EntrySet());
        w.Dispose();
        // open "first" with IndexWriter
        IndexCommit commit = null;
        foreach (IndexCommit c in DirectoryReader.ListCommits(dir))
        {
            if (c.GetUserData()["tag"].Equals("first"))
            {
                commit = c;
                break;
            }
        }

        AssertNotNull(commit);
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(NoDeletionPolicy.INSTANCE).SetIndexCommit(commit));
        AssertEquals(1, w.GetDocStats().numDocs);
        // commit IndexWriter to "third"
        w.AddDocument(doc);
        commitData.Put("tag", "third");
        w.SetLiveCommitData(commitData.EntrySet());
        w.Dispose();
        // make sure "second" commit is still there
        commit = null;
        foreach (IndexCommit c in DirectoryReader.ListCommits(dir))
        {
            if (c.GetUserData()["tag"].Equals("second"))
            {
                commit = c;
                break;
            }
        }

        AssertNotNull(commit);
        dir.Dispose();
    }

    public virtual void TestZeroCommits()
    {
        // Tests that if we don't call commit(), the directory has 0 commits. This has
        // changed since LUCENE-2386, where before IW would always commit on a fresh
        // new index.
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        ExpectThrows(typeof(IndexNotFoundException), (() =>
        {
            DirectoryReader.ListCommits(dir);
        }));
        // No changes still should generate a commit, because it's a new index.
        writer.Dispose();
        AssertEquals("expected 1 commits!", 1, DirectoryReader.ListCommits(dir).Count);
        dir.Dispose();
    }

    // LUCENE-1274: test writer.prepareCommit()
    public virtual void TestPrepareCommit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(5)));
        writer.Commit();
        for (int i = 0; i < 23; i++)
            TestIndexWriter.AddDoc(writer);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs());
        writer.PrepareCommit();
        IndexReader reader2 = DirectoryReader.Open(dir);
        AssertEquals(0, reader2.NumDocs());
        writer.Commit();
        IndexReader reader3 = DirectoryReader.OpenIfChanged(reader);
        AssertNotNull(reader3);
        AssertEquals(0, reader.NumDocs());
        AssertEquals(0, reader2.NumDocs());
        AssertEquals(23, reader3.NumDocs());
        reader.Dispose();
        reader2.Dispose();
        for (int i = 0; i < 17; i++)
            TestIndexWriter.AddDoc(writer);
        AssertEquals(23, reader3.NumDocs());
        reader3.Dispose();
        reader = DirectoryReader.Open(dir);
        AssertEquals(23, reader.NumDocs());
        reader.Dispose();
        writer.PrepareCommit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(23, reader.NumDocs());
        reader.Dispose();
        writer.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(40, reader.NumDocs());
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    // LUCENE-1274: test writer.prepareCommit()
    public virtual void TestPrepareCommitRollback()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(5)));
        writer.Commit();
        for (int i = 0; i < 23; i++)
        {
            TestIndexWriter.AddDoc(writer);
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs());
        writer.PrepareCommit();
        IndexReader reader2 = DirectoryReader.Open(dir);
        AssertEquals(0, reader2.NumDocs());
        writer.Rollback();
        IndexReader reader3 = DirectoryReader.OpenIfChanged(reader);
        AssertNull(reader3);
        AssertEquals(0, reader.NumDocs());
        AssertEquals(0, reader2.NumDocs());
        reader.Dispose();
        reader2.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 17; i++)
        {
            TestIndexWriter.AddDoc(writer);
        }

        reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs());
        reader.Dispose();
        writer.PrepareCommit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs());
        reader.Dispose();
        writer.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(17, reader.NumDocs());
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    // LUCENE-1274
    public virtual void TestPrepareCommitNoChanges()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.PrepareCommit();
        writer.Commit();
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs());
        reader.Dispose();
        dir.Dispose();
    }

    // LUCENE-1382
    public virtual void TestCommitUserData()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
        for (int j = 0; j < 17; j++)
            TestIndexWriter.AddDoc(w);
        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        // commit(Map) never called for this index
        AssertEquals(0, r.GetIndexCommit().GetUserData().Count);
        r.Dispose();
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
        for (int j = 0; j < 17; j++)
            TestIndexWriter.AddDoc(w);
        Dictionary<string, string> data = new Dictionary();
        data.Put("label", "test1");
        w.SetLiveCommitData(data.EntrySet());
        w.Dispose();
        r = DirectoryReader.Open(dir);
        AssertEquals("test1", r.GetIndexCommit().GetUserData()["label"]);
        r.Dispose();
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        w.ForceMerge(1);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestPrepareCommitThenClose()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.PrepareCommit();
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            w.Dispose();
        }));
        w.Commit();
        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.MaxDoc());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-7335: make sure commit data is late binding
    public virtual void TestCommitDataIsLive()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Dictionary<string, string> commitData = new Dictionary();
        commitData.Put("foo", "bar");
        // make sure "foo" / "bar" doesn't take
        w.SetLiveCommitData(commitData.EntrySet());
        commitData.Clear();
        commitData.Put("boo", "baz");
        // this finally does the commit, and should burn "boo" / "baz"
        w.Dispose();
        IList<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        AssertEquals(1, commits.Count);
        IndexCommit commit = commits[0];
        Dictionary<string, string> data = commit.GetUserData();
        AssertEquals(1, data.Count);
        AssertEquals("baz", data["boo"]);
        dir.Dispose();
    }
}