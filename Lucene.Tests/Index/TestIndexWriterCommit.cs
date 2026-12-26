using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestIndexWriterCommit : LuceneTestCase
{
    /*
     * Simple test for "commit on close": open writer then
     * add a bunch of docs, making sure reader does not see
     * these docs until writer is closed.
     */
    public virtual void TestCommitOnClose()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 14; i++)
        {
            TestIndexWriter.AddDoc(writer);
        }

        writer.Dispose();
        Term searchTerm = new Term("content", "aaa");
        DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(new TermQuery(searchTerm), 1000).ScoreDocs;
        AssertEquals("first number of hits", 14, hits.Length);
        reader.Dispose();
        reader = DirectoryReader.Open(dir);
        writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 11; j++)
            {
                TestIndexWriter.AddDoc(writer);
            }

            IndexReader subr = DirectoryReader.Open(dir);
            searcher = NewSearcher(subr);
            hits = searcher.Search(new TermQuery(searchTerm), 1000).ScoreDocs;
            AssertEquals("reader incorrectly sees changes from writer", 14, hits.Length);
            subr.Dispose();
            AssertTrue("reader should have still been current", reader.IsCurrent());
        }

        // Now, close the writer:
        writer.Dispose();
        AssertFalse("reader should not be current now", reader.IsCurrent());
        IndexReader r = DirectoryReader.Open(dir);
        searcher = NewSearcher(r);
        hits = searcher.Search(new TermQuery(searchTerm), 1000).ScoreDocs;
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 10;
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int i = 0; i < 14; i++)
        {
            TestIndexWriter.AddDoc(writer);
        }

        writer.Dispose();
        Term searchTerm = new Term("content", "aaa");
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(new TermQuery(searchTerm), 1000).ScoreDocs;
        AssertEquals("first number of hits", 14, hits.Length);
        reader.Dispose();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Append;
        iwc1.MaxBufferedDocs = 10;
        writer = new IndexWriter(dir, iwc1);
        for (int j = 0; j < 17; j++)
        {
            TestIndexWriter.AddDoc(writer);
        }

        // Delete all docs:
        writer.DeleteDocuments(searchTerm);
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        hits = searcher.Search(new TermQuery(searchTerm), 1000).ScoreDocs;
        AssertEquals("reader incorrectly sees changes from writer", 14, hits.Length);
        reader.Dispose();
        // Now, close the writer:
        writer.Rollback();
        TestIndexWriter.AssertNoUnreferencedFiles(dir, "unreferenced files remain after rollback()");
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        hits = searcher.Search(new TermQuery(searchTerm), 1000).ScoreDocs;
        AssertEquals("saw changes after writer.abort", 14, hits.Length);
        reader.Dispose();
        // Now make sure we can re-open the index, add docs,
        // and all is good:
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.OpenMode = OpenMode.Append;
        iwc2.MaxBufferedDocs = 10;
        writer = new IndexWriter(dir, iwc2);
        for (int i = 0; i < 12; i++)
        {
            for (int j = 0; j < 17; j++)
            {
                TestIndexWriter.AddDoc(writer);
            }

            IndexReader subr = DirectoryReader.Open(dir);
            searcher = NewSearcher(subr);
            hits = searcher.Search(new TermQuery(searchTerm), 1000).ScoreDocs;
            AssertEquals("reader incorrectly sees changes from writer", 14, hits.Length);
            subr.Dispose();
        }

        writer.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        searcher = NewSearcher(r);
        hits = searcher.Search(new TermQuery(searchTerm), 1000).ScoreDocs;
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
    [Nightly]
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

        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 10;
        iwc.ReaderPooling = false;
        iwc.MergePolicy = NewLogMergePolicy(10);
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int j = 0; j < 30; j++)
        {
            TestIndexWriter.AddDocWithIndex(writer, j);
        }

        writer.Dispose();
        dir.ResetMaxUsedSizeInBytes();
        dir.SetTrackDiskUsage(true);
        long startDiskUsage = dir.GetMaxUsedSizeInBytes();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(analyzer);
        iwc1.OpenMode = OpenMode.Append;
        iwc1.MaxBufferedDocs = 10;
        iwc1.MergeScheduler = new SerialMergeScheduler();
        iwc1.ReaderPooling = false;
        iwc1.MergePolicy = NewLogMergePolicy(10);
        writer = new IndexWriter(dir, iwc1);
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
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.Whitespace, true));
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, true);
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 10;
        iwc.MergePolicy = NewLogMergePolicy(10);
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int j = 0; j < 17; j++)
        {
            TestIndexWriter.AddDocWithIndex(writer, j);
        }

        writer.Dispose();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Append;
        writer = new IndexWriter(dir, iwc1);
        writer.ForceMerge(1);
        // Open a reader before closing (committing) the writer:
        DirectoryReader reader = DirectoryReader.Open(dir);
        // Reader should see index as multi-seg at this
        // point:
        AssertTrue("Reader incorrectly sees one segment", reader.Leaves.Count > 1);
        reader.Dispose();
        // Abort the writer:
        writer.Rollback();
        TestIndexWriter.AssertNoUnreferencedFiles(dir, "aborted writer after forceMerge");
        // Open a reader after aborting writer:
        reader = DirectoryReader.Open(dir);
        // Reader should still see index as multi-segment
        AssertTrue("Reader incorrectly sees one segment", reader.Leaves.Count > 1);
        reader.Dispose();
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: do real full merge");
        }

        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.OpenMode = OpenMode.Append;
        writer = new IndexWriter(dir, iwc2);
        writer.ForceMerge(1);
        writer.Dispose();
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: writer closed");
        }

        TestIndexWriter.AssertNoUnreferencedFiles(dir, "aborted writer after forceMerge");
        // Open a reader after aborting writer:
        reader = DirectoryReader.Open(dir);
        // Reader should see index as one segment
        AssertEquals("Reader incorrectly sees more than one segment", 1, reader.Leaves.Count);
        reader.Dispose();
        dir.Dispose();
    }

    // LUCENE-2095: make sure with multiple threads commit
    // doesn't return until all changes are in fact in the
    // index
    // TODO: incredibly slow (can we just use 2 threads?)
    [Nightly]
    public virtual void TestCommitThreadSafety()
    {
        int NUM_THREADS = 5;
        int maxIterations = 10;
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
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
        public override void Run()
        {
            try
            {
                Document doc = new Document();
                DirectoryReader r = DirectoryReader.Open(dir);
                Field f = NewStringField("f", "", Field.Store.No);
                doc.Add(f);
                int iterations = 0;
                int count = 0;
                do
                {
                    if (failed.Get())
                        break;
                    for (int j = 0; j < 10; j++)
                    {
                        string s = finalI + "_" + Convert.ToString(count++);
                        f.SetStringValue(s);
                        w.AddDocument(doc);
                        w.Commit();
                        DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
                        AssertNotNull(r2);
                        AssertTrue(r2 != r);
                        r.Dispose();
                        r = r2;
                        AssertEquals("term=f:" + s + "; r=" + r, 1, r.GetDocFreq(new Term("f", s)));
                    }
                }
                while (++iterations < maxIterations);
                r.Dispose();
            }
            catch (Exception t)
            {
                failed.Set(true);
                throw new Exception(nameof(Exception), t);
            }
        }

        private readonly Directory dir;
        private readonly int maxIterations;
        private readonly AtomicBoolean failed;
        private readonly int finalI;
        private readonly RandomIndexWriter w;
        public AnonymousThreadWrapper(Directory dir, int maxIterations, AtomicBoolean failed, int finalI, RandomIndexWriter w)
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        iwc.MergePolicy = NewLogMergePolicy(5);
        IndexWriter writer = new IndexWriter(dir, iwc);
        writer.Commit();
        for (int i = 0; i < 23; i++)
            TestIndexWriter.AddDoc(writer);
        DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs);
        writer.Commit();
        DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader);
        AssertNotNull(reader2);
        AssertEquals(0, reader.NumDocs);
        AssertEquals(23, reader2.NumDocs);
        reader.Dispose();
        for (int i = 0; i < 17; i++)
            TestIndexWriter.AddDoc(writer);
        AssertEquals(23, reader2.NumDocs);
        reader2.Dispose();
        reader = DirectoryReader.Open(dir);
        AssertEquals(23, reader.NumDocs);
        reader.Dispose();
        writer.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(40, reader.NumDocs);
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestFutureCommit()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.IndexDeletionPolicy = NoDeletionPolicy.Instance;
        IndexWriter w = new IndexWriter(dir, iwc);
        Document doc = new Document();
        w.AddDocument(doc);
        // commit to "first"
        Dictionary<string, string> commitData = new Dictionary<string, string>();
        commitData.Put("tag", "first");
        w.SetLiveCommitData(commitData.GetEntrySet());
        w.Commit();
        // commit to "second"
        w.AddDocument(doc);
        commitData.Put("tag", "second");
        w.SetLiveCommitData(commitData.GetEntrySet());
        w.Dispose();
        // open "first" with IndexWriter
        IndexCommit commit = null;
        foreach (IndexCommit c in DirectoryReader.ListCommits(dir))
        {
            if (c.UserData["tag"].Equals("first"))
            {
                commit = c;
                break;
            }
        }

        AssertNotNull(commit);
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.IndexDeletionPolicy = NoDeletionPolicy.Instance;
        iwc1.IndexCommit = commit;
        w = new IndexWriter(dir, iwc1);
        AssertEquals(1, w.GetDocStats().NumDocs);
        // commit IndexWriter to "third"
        w.AddDocument(doc);
        commitData.Put("tag", "third");
        w.SetLiveCommitData(commitData.GetEntrySet());
        w.Dispose();
        // make sure "second" commit is still there
        commit = null;
        foreach (IndexCommit c in DirectoryReader.ListCommits(dir))
        {
            if (c.UserData["tag"].Equals("second"))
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
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        ExpectThrows<IndexNotFoundException>(typeof(IndexNotFoundException), () =>
        {
            DirectoryReader.ListCommits(dir);
        });
        // No changes still should generate a commit, because it's a new index.
        writer.Dispose();
        AssertEquals("expected 1 commits!", 1, DirectoryReader.ListCommits(dir).Count);
        dir.Dispose();
    }

    // LUCENE-1274: test writer.prepareCommit()
    public virtual void TestPrepareCommit()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        iwc.MergePolicy = NewLogMergePolicy(5);
        IndexWriter writer = new IndexWriter(dir, iwc);
        writer.Commit();
        for (int i = 0; i < 23; i++)
            TestIndexWriter.AddDoc(writer);
        DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs);
        writer.PrepareCommit();
        IndexReader reader2 = DirectoryReader.Open(dir);
        AssertEquals(0, reader2.NumDocs);
        writer.Commit();
        IndexReader reader3 = DirectoryReader.OpenIfChanged(reader);
        AssertNotNull(reader3);
        AssertEquals(0, reader.NumDocs);
        AssertEquals(0, reader2.NumDocs);
        AssertEquals(23, reader3.NumDocs);
        reader.Dispose();
        reader2.Dispose();
        for (int i = 0; i < 17; i++)
            TestIndexWriter.AddDoc(writer);
        AssertEquals(23, reader3.NumDocs);
        reader3.Dispose();
        reader = DirectoryReader.Open(dir);
        AssertEquals(23, reader.NumDocs);
        reader.Dispose();
        writer.PrepareCommit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(23, reader.NumDocs);
        reader.Dispose();
        writer.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(40, reader.NumDocs);
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    // LUCENE-1274: test writer.prepareCommit()
    public virtual void TestPrepareCommitRollback()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        iwc.MergePolicy = NewLogMergePolicy(5);
        IndexWriter writer = new IndexWriter(dir, iwc);
        writer.Commit();
        for (int i = 0; i < 23; i++)
        {
            TestIndexWriter.AddDoc(writer);
        }

        DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs);
        writer.PrepareCommit();
        IndexReader reader2 = DirectoryReader.Open(dir);
        AssertEquals(0, reader2.NumDocs);
        writer.Rollback();
        IndexReader reader3 = DirectoryReader.OpenIfChanged(reader);
        AssertNull(reader3);
        AssertEquals(0, reader.NumDocs);
        AssertEquals(0, reader2.NumDocs);
        reader.Dispose();
        reader2.Dispose();
        writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 17; i++)
        {
            TestIndexWriter.AddDoc(writer);
        }

        reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs);
        reader.Dispose();
        writer.PrepareCommit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs);
        reader.Dispose();
        writer.Commit();
        reader = DirectoryReader.Open(dir);
        AssertEquals(17, reader.NumDocs);
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    // LUCENE-1274
    public virtual void TestPrepareCommitNoChanges()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.PrepareCommit();
        writer.Commit();
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.NumDocs);
        reader.Dispose();
        dir.Dispose();
    }

    // LUCENE-1382
    public virtual void TestCommitUserData()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        IndexWriter w = new IndexWriter(dir, iwc);
        for (int j = 0; j < 17; j++)
            TestIndexWriter.AddDoc(w);
        w.Dispose();
        DirectoryReader r = DirectoryReader.Open(dir);
        // commit(Map) never called for this index
        AssertEquals(0, r.IndexCommit.UserData.Count);
        r.Dispose();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.MaxBufferedDocs = 2;
        w = new IndexWriter(dir, iwc1);
        for (int j = 0; j < 17; j++)
            TestIndexWriter.AddDoc(w);
        Dictionary<string, string> data = new Dictionary<string, string>();
        data.Put("label", "test1");
        w.SetLiveCommitData(data.GetEntrySet());
        w.Dispose();
        r = DirectoryReader.Open(dir);
        AssertEquals("test1", r.IndexCommit.UserData["label"]);
        r.Dispose();
        w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        w.ForceMerge(1);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestPrepareCommitThenClose()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        w.AddDocument(new Document());
        w.PrepareCommit();
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () =>
        {
            w.Dispose();
        });
        w.Commit();
        w.Dispose();
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.MaxDoc);
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-7335: make sure commit data is late binding
    public virtual void TestCommitDataIsLive()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        w.AddDocument(new Document());
        Dictionary<string, string> commitData = new Dictionary<string, string>();
        commitData.Put("foo", "bar");
        // make sure "foo" / "bar" doesn't take
        w.SetLiveCommitData(commitData.GetEntrySet());
        commitData.Clear();
        commitData.Put("boo", "baz");
        // this finally does the commit, and should burn "boo" / "baz"
        w.Dispose();
        IList<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        AssertEquals(1, commits.Count);
        IndexCommit commit = commits[0];
        IDictionary<string, string> data = commit.UserData;
        AssertEquals(1, data.Count);
        AssertEquals("baz", data["boo"]);
        dir.Dispose();
    }
}
