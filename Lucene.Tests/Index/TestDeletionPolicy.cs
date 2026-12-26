using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestDeletionPolicy : LuceneTestCase
{
    private void VerifyCommitOrder(IReadOnlyList<IndexCommit> commits)
    {
        if (commits.IsEmpty())
        {
            return;
        }

        IndexCommit firstCommit = commits[0];
        long last = SegmentInfos.GenerationFromSegmentsFileName(firstCommit.SegmentsFileName);
        AssertEquals(last, firstCommit.Generation);
        for (int i = 1; i < commits.Count; i++)
        {
            IndexCommit commit = commits[i];
            long now = SegmentInfos.GenerationFromSegmentsFileName(commit.SegmentsFileName);
            AssertTrue("SegmentInfos commits are out-of-order", now > last);
            AssertEquals(now, commit.Generation);
            last = now;
        }
    }

    internal class KeepAllDeletionPolicy : IndexDeletionPolicy
    {
        internal int numOnInit;
        internal int numOnCommit;
        internal Directory dir;
        internal KeepAllDeletionPolicy(TestDeletionPolicy pclass, Directory dir)
        {
            this.pclass = pclass;
            this.dir = dir;
        }

        public override void OnInit(IReadOnlyList<IndexCommit> commits)
        {
            this.pclass.VerifyCommitOrder(commits);
            numOnInit++;
        }

        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
            IndexCommit lastCommit = commits[commits.Count - 1];
            DirectoryReader r = DirectoryReader.Open(dir);
            AssertEquals("lastCommit.segmentCount()=" + lastCommit.SegmentCount + " vs IndexReader.segmentCount=" + r.Leaves.Count, r.Leaves.Count, lastCommit.SegmentCount);
            r.Dispose();
            this.pclass.VerifyCommitOrder(commits);
            numOnCommit++;
        }

        private readonly TestDeletionPolicy pclass;
    }

    /// <summary>
    /// This is useful for adding to a big index when you know readers are not using it.
    /// </summary>
    internal class KeepNoneOnInitDeletionPolicy : IndexDeletionPolicy
    {
        internal int numOnInit;
        internal int numOnCommit;

        public KeepNoneOnInitDeletionPolicy(TestDeletionPolicy pclass)
        {
            this.pclass = pclass;
        }

        public override void OnInit(IReadOnlyList<IndexCommit> commits)
        {
            this.pclass.VerifyCommitOrder(commits);
            numOnInit++;
            // On init, delete all commit points:
            foreach (IndexCommit commit in commits)
            {
                commit.Delete();
                AssertTrue(commit.IsDeleted);
            }
        }

        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
            this.pclass.VerifyCommitOrder(commits);
            int size = commits.Count;
            // Delete all but last one:
            for (int i = 0; i < size - 1; i++)
            {
                ((IndexCommit)commits[i]).Delete();
            }

            numOnCommit++;
        }

        private readonly TestDeletionPolicy pclass;
    }

    internal class KeepLastNDeletionPolicy : IndexDeletionPolicy
    {
        internal int numOnInit;
        internal int numOnCommit;
        internal int numToKeep;
        internal int numDelete;
        internal HashSet<string> seen = new HashSet<string>();
        public KeepLastNDeletionPolicy(TestDeletionPolicy pclass, int numToKeep)
        {
            this.pclass = pclass;
            this.numToKeep = numToKeep;
        }

        public override void OnInit(IReadOnlyList<IndexCommit> commits)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: onInit");
            }

            this.pclass.VerifyCommitOrder(commits);
            numOnInit++;
            // do no deletions on init
            DoDeletes(commits, false);
        }

        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: onCommit");
            }

            this.pclass.VerifyCommitOrder(commits);
            DoDeletes(commits, true);
        }

        private void DoDeletes(IReadOnlyList<IndexCommit> commits, bool isCommit)
        {
            // Assert that we really are only called for each new
            // commit:
            if (isCommit)
            {
                string fileName = ((IndexCommit)commits[commits.Count - 1]).SegmentsFileName;
                if (seen.Contains(fileName))
                {
                    throw new Exception("onCommit was called twice on the same commit point: " + fileName);
                }

                seen.Add(fileName);
                numOnCommit++;
            }

            int size = commits.Count;
            for (int i = 0; i < size - numToKeep; i++)
            {
                ((IndexCommit)commits[i]).Delete();
                numDelete++;
            }
        }

        private readonly TestDeletionPolicy pclass;
    }

    internal static long GetCommitTime(IndexCommit commit)
    {
        return long.Parse(commit.UserData["commitTime"]);
    }

    /*
     * Delete a commit only when it has been obsoleted by N
     * seconds.
     */
    internal class ExpirationTimeDeletionPolicy : IndexDeletionPolicy
    {
        internal Directory dir;
        internal double expirationTimeSeconds;
        internal int numDelete;
        public ExpirationTimeDeletionPolicy(TestDeletionPolicy pclass, Directory dir, double seconds)
        {
            this.pclass = pclass;
            this.dir = dir;
            this.expirationTimeSeconds = seconds;
        }

        public override void OnInit(IReadOnlyList<IndexCommit> commits)
        {
            if (commits.IsEmpty())
            {
                return;
            }

            this.pclass.VerifyCommitOrder(commits);
            OnCommit(commits);
        }

        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
            this.pclass.VerifyCommitOrder(commits);
            IndexCommit lastCommit = commits[commits.Count - 1];
            // Any commit older than expireTime should be deleted:
            double expireTime = GetCommitTime(lastCommit) / 1000.0 - expirationTimeSeconds;
            foreach (IndexCommit commit in commits)
            {
                double modTime = GetCommitTime(commit) / 1000.0;
                if (commit != lastCommit && modTime < expireTime)
                {
                    commit.Delete();
                    numDelete += 1;
                }
            }
        }

        private readonly TestDeletionPolicy pclass;
    }

    /*
     * Test "by time expiration" deletion policy:
     */
    // TODO: this wall-clock-dependent test doesn't seem to actually test any deletionpolicy logic?
    [Nightly]
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestExpirationTimeDeletionPolicy()
    {
        double SECONDS = 2.0;
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.IndexDeletionPolicy = new ExpirationTimeDeletionPolicy(this, dir, SECONDS);
        conf.Codec.CompoundFormat.ShouldUseCompoundFile = true;
        IndexWriter writer = new IndexWriter(dir, conf);
        ExpirationTimeDeletionPolicy policy = (ExpirationTimeDeletionPolicy)writer.Config.IndexDeletionPolicy;
        Dictionary<string, string> commitData = new Dictionary<string, string>();
        commitData.Put("commitTime", JavaSystem.NanoTime().ToString());
        writer.SetLiveCommitData(commitData.GetEntrySet());
        writer.Commit();
        writer.Dispose();
        long lastDeleteTime = 0;
        int targetNumDelete = TestUtil.NextInt(Random(), 1, 5);
        while (policy.numDelete < targetNumDelete)
        {
            // Record last time when writer performed deletes of
            // past commits
            lastDeleteTime = JavaSystem.NanoTime();
            conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.OpenMode = OpenMode.Append;
            conf.IndexDeletionPolicy = policy;
            conf.Codec.CompoundFormat.ShouldUseCompoundFile = true;
            writer = new IndexWriter(dir, conf);
            policy = (ExpirationTimeDeletionPolicy)writer.Config.IndexDeletionPolicy;
            for (int j = 0; j < 17; j++)
            {
                AddDoc(writer);
            }

            commitData = new Dictionary<string, string>();
            commitData.Put("commitTime", JavaSystem.NanoTime().ToString());
            writer.SetLiveCommitData(commitData.GetEntrySet());
            writer.Commit();
            writer.Dispose();
            Thread.Sleep((int)(1000.0 * (SECONDS / 5.0)));
        }

        // Then simplistic check: just verify that the
        // segments_N's that still exist are in fact within SECONDS
        // seconds of the last one's mod time, and, that I can
        // open a reader on each:
        long gen = SegmentInfos.GetLastCommitGeneration(dir);
        string fileName = IndexFileNames.FileNameFromGeneration(IndexFileNames.Segments, "", gen);
        bool oneSecondResolution = true;
        while (gen > 0)
        {
            try
            {
                IndexReader reader = DirectoryReader.Open(dir);
                reader.Dispose();
                fileName = IndexFileNames.FileNameFromGeneration(IndexFileNames.Segments, "", gen);
                // if we are on a filesystem that seems to have only
                // 1 second resolution, allow +1 second in commit
                // age tolerance:
                SegmentInfos sis = SegmentInfos.ReadCommit(dir, fileName);
                AssertEquals(Version.Latest, sis.CommitLuceneVersion);
                AssertEquals(Version.Latest, sis.MinSegmentLuceneVersion);
                long modTime = long.Parse(sis.UserData["commitTime"]);
                oneSecondResolution &= (modTime % 1000) == 0;
                long leeway = (long)((SECONDS + (oneSecondResolution ? 1.0 : 0.0)) * 1000);
                AssertTrue("commit point was older than " + SECONDS + " seconds (" + (lastDeleteTime - modTime) + " ms) but did not get deleted ", lastDeleteTime - modTime <= leeway);
            }
            catch (IOException)
            {
                // OK
                break;
            }

            dir.DeleteFile(IndexFileNames.FileNameFromGeneration(IndexFileNames.Segments, "", gen));
            gen--;
        }

        dir.Dispose();
    }

    /*
     * Test a silly deletion policy that keeps all commits around.
     */
    public virtual void TestKeepAllDeletionPolicy()
    {
        for (int pass = 0; pass < 2; pass++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: cycle pass=" + pass);
            }

            bool useCompoundFile = (pass % 2) != 0;
            Directory dir = NewDirectory();
            IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.IndexDeletionPolicy = new KeepAllDeletionPolicy(this, dir);
            conf.MaxBufferedDocs = 10;
            conf.MergeScheduler = new SerialMergeScheduler();
            conf.Codec.CompoundFormat.ShouldUseCompoundFile = useCompoundFile;
            IndexWriter writer = new IndexWriter(dir, conf);
            KeepAllDeletionPolicy policy = (KeepAllDeletionPolicy)writer.Config.IndexDeletionPolicy;
            for (int i = 0; i < 107; i++)
            {
                AddDoc(writer);
            }

            writer.Dispose();
            bool needsMerging;
            {
                DirectoryReader r = DirectoryReader.Open(dir);
                needsMerging = r.Leaves.Count != 1;
                r.Dispose();
            }

            if (needsMerging)
            {
                conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
                conf.OpenMode = OpenMode.Append;
                conf.IndexDeletionPolicy = policy;
                conf.Codec.CompoundFormat.ShouldUseCompoundFile = useCompoundFile;
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: open writer for forceMerge");
                }

                writer = new IndexWriter(dir, conf);
                policy = (KeepAllDeletionPolicy)writer.Config.IndexDeletionPolicy;
                writer.ForceMerge(1);
                writer.Dispose();
            }

            AssertEquals(needsMerging ? 2 : 1, policy.numOnInit);
            // If we are not auto committing then there should
            // be exactly 2 commits (one per close above):
            AssertEquals(1 + (needsMerging ? 1 : 0), policy.numOnCommit);
            // Test listCommits
            ICollection<IndexCommit> commits = DirectoryReader.ListCommits(dir);
            // 2 from closing writer
            AssertEquals(1 + (needsMerging ? 1 : 0), commits.Count);
            // Make sure we can open a reader on each commit:
            foreach (IndexCommit commit in commits)
            {
                IndexReader r = DirectoryReader.Open(commit);
                r.Dispose();
            }

            // Simplistic check: just verify all segments_N's still
            // exist, and, I can open a reader on each:
            long gen = SegmentInfos.GetLastCommitGeneration(dir);
            while (gen > 0)
            {
                IndexReader reader = DirectoryReader.Open(dir);
                reader.Dispose();
                dir.DeleteFile(IndexFileNames.FileNameFromGeneration(IndexFileNames.Segments, "", gen));
                gen--;
                if (gen > 0)
                {
                    // Now that we've removed a commit point, which
                    // should have orphan'd at least one index file.
                    // Open & close a writer and assert that it
                    // actually removed something:
                    int preCount = dir.ListAll().Length;
                    IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
                    iwc.OpenMode = OpenMode.Append;
                    iwc.IndexDeletionPolicy = policy;
                    writer = new IndexWriter(dir, iwc);
                    writer.Dispose();
                    int postCount = dir.ListAll().Length;
                    AssertTrue(postCount < preCount);
                }
            }

            dir.Dispose();
        }
    }

    /* Uses KeepAllDeletionPolicy to keep all commits around,
     * then, opens a new IndexWriter on a previous commit
     * point. */
    public virtual void TestOpenPriorSnapshot()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.IndexDeletionPolicy = new KeepAllDeletionPolicy(this, dir);
        iwc.MaxBufferedDocs = 2;
        iwc.MergePolicy = NewLogMergePolicy(10);
        IndexWriter writer = new IndexWriter(dir, iwc);
        KeepAllDeletionPolicy policy = (KeepAllDeletionPolicy)writer.Config.IndexDeletionPolicy;
        for (int i = 0; i < 10; i++)
        {
            AddDoc(writer);
            if ((1 + i) % 2 == 0)
                writer.Commit();
        }

        writer.Dispose();
        ICollection<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        AssertEquals(5, commits.Count);
        IndexCommit lastCommit = null;
        foreach (IndexCommit commit in commits)
        {
            if (lastCommit == null || commit.Generation > lastCommit.Generation)
                lastCommit = commit;
        }

        AssertTrue(lastCommit != null);
        // Now add 1 doc and merge
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.IndexDeletionPolicy = policy;
        writer = new IndexWriter(dir, iwc1);
        AddDoc(writer);
        AssertEquals(11, writer.GetDocStats().NumDocs);
        writer.ForceMerge(1);
        writer.Dispose();
        AssertEquals(6, DirectoryReader.ListCommits(dir).Count);
        // Now open writer on the commit just before merge:
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.IndexDeletionPolicy = policy;
        iwc2.IndexCommit = lastCommit;
        iwc2.MergePolicy = NewLogMergePolicy(10);
        writer = new IndexWriter(dir, iwc2);
        AssertEquals(10, writer.GetDocStats().NumDocs);
        // Should undo our rollback:
        writer.Rollback();
        DirectoryReader r = DirectoryReader.Open(dir);
        // Still merged, still 11 docs
        AssertEquals(1, r.Leaves.Count);
        AssertEquals(11, r.NumDocs);
        r.Dispose();
        IndexWriterConfig iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc3.IndexDeletionPolicy = policy;
        iwc3.IndexCommit = lastCommit;
        iwc3.MergePolicy = NewLogMergePolicy(10);
        writer = new IndexWriter(dir, iwc3);
        AssertEquals(10, writer.GetDocStats().NumDocs);
        // Commits the rollback:
        writer.Dispose();
        // Now 7 because we made another commit
        AssertEquals(7, DirectoryReader.ListCommits(dir).Count);
        r = DirectoryReader.Open(dir);
        // Not fully merged because we rolled it back, and now only
        // 10 docs
        AssertTrue(r.Leaves.Count > 1);
        AssertEquals(10, r.NumDocs);
        r.Dispose();
        // Re-merge
        IndexWriterConfig iwc4 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc4.IndexDeletionPolicy = policy;
        writer = new IndexWriter(dir, iwc4);
        writer.ForceMerge(1);
        writer.Dispose();
        r = DirectoryReader.Open(dir);
        AssertEquals(1, r.Leaves.Count);
        AssertEquals(10, r.NumDocs);
        r.Dispose();
        // Now open writer on the commit just before merging,
        // but this time keeping only the last commit:
        IndexWriterConfig iwc5 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc5.IndexCommit = lastCommit;
        iwc5.MergePolicy = NewLogMergePolicy(10);
        writer = new IndexWriter(dir, iwc5);
        AssertEquals(10, writer.GetDocStats().NumDocs);
        // Reader still sees fully merged index, because writer
        // opened on the prior commit has not yet committed:
        r = DirectoryReader.Open(dir);
        AssertEquals(1, r.Leaves.Count);
        AssertEquals(10, r.NumDocs);
        r.Dispose();
        writer.Dispose();
        // Now reader sees not-fully-merged index:
        r = DirectoryReader.Open(dir);
        AssertTrue(r.Leaves.Count > 1);
        AssertEquals(10, r.NumDocs);
        r.Dispose();
        dir.Dispose();
    }

    /* Test keeping NO commit points.  This is a viable and
     * useful case eg where you want to build a big index and
     * you know there are no readers.
     */
    public virtual void TestKeepNoneOnInitDeletionPolicy()
    {
        for (int pass = 0; pass < 2; pass++)
        {
            bool useCompoundFile = (pass % 2) != 0;
            Directory dir = NewDirectory();
            IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.OpenMode = OpenMode.Create;
            conf.IndexDeletionPolicy = new KeepNoneOnInitDeletionPolicy(this);
            conf.MaxBufferedDocs = 10;
            conf.Codec.CompoundFormat.ShouldUseCompoundFile = useCompoundFile;
            IndexWriter writer = new IndexWriter(dir, conf);
            KeepNoneOnInitDeletionPolicy policy = (KeepNoneOnInitDeletionPolicy)writer.Config.IndexDeletionPolicy;
            for (int i = 0; i < 107; i++)
            {
                AddDoc(writer);
            }

            writer.Dispose();
            conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.OpenMode = OpenMode.Append;
            conf.IndexDeletionPolicy = policy;
            conf.Codec.CompoundFormat.ShouldUseCompoundFile = true;
            writer = new IndexWriter(dir, conf);
            policy = (KeepNoneOnInitDeletionPolicy)writer.Config.IndexDeletionPolicy;
            writer.ForceMerge(1);
            writer.Dispose();
            AssertEquals(2, policy.numOnInit);
            // If we are not auto committing then there should
            // be exactly 2 commits (one per close above):
            AssertEquals(2, policy.numOnCommit);
            // Simplistic check: just verify the index is in fact
            // readable:
            IndexReader reader = DirectoryReader.Open(dir);
            reader.Dispose();
            dir.Dispose();
        }
    }

    /*
     * Test a deletion policy that keeps last N commits.
     */
    public virtual void TestKeepLastNDeletionPolicy()
    {
        int N = 5;
        for (int pass = 0; pass < 2; pass++)
        {
            bool useCompoundFile = (pass % 2) != 0;
            Directory dir = NewDirectory();
            KeepLastNDeletionPolicy policy = new KeepLastNDeletionPolicy(this, N);
            for (int j = 0; j < N + 1; j++)
            {
                IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
                conf.OpenMode = OpenMode.Create;
                conf.IndexDeletionPolicy = policy;
                conf.MaxBufferedDocs = 10;
                conf.Codec.CompoundFormat.ShouldUseCompoundFile = useCompoundFile;
                IndexWriter writer = new IndexWriter(dir, conf);
                policy = (KeepLastNDeletionPolicy)writer.Config.IndexDeletionPolicy;
                for (int i = 0; i < 17; i++)
                {
                    AddDoc(writer);
                }

                writer.ForceMerge(1);
                writer.Dispose();
            }

            AssertTrue(policy.numDelete > 0);
            AssertEquals(N + 1, policy.numOnInit);
            AssertEquals(N + 1, policy.numOnCommit);
            // Simplistic check: just verify only the past N segments_N's still
            // exist, and, I can open a reader on each:
            long gen = SegmentInfos.GetLastCommitGeneration(dir);
            for (int i = 0; i < N + 1; i++)
            {
                try
                {
                    IndexReader reader = DirectoryReader.Open(dir);
                    reader.Dispose();
                    if (i == N)
                    {
                        Fail("should have failed on commits prior to last " + N);
                    }
                }
                catch (IOException)
                {
                    if (i != N)
                    {
                        throw;
                    }
                }

                if (i < N)
                {
                    dir.DeleteFile(IndexFileNames.FileNameFromGeneration(IndexFileNames.Segments, "", gen));
                }

                gen--;
            }

            dir.Dispose();
        }
    }

    /*
     * Test a deletion policy that keeps last N commits
     * around, through creates.
     */
    public virtual void TestKeepLastNDeletionPolicyWithCreates()
    {
        int N = 10;
        for (int pass = 0; pass < 2; pass++)
        {
            bool useCompoundFile = (pass % 2) != 0;
            Directory dir = NewDirectory();
            IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.OpenMode = OpenMode.Create;
            conf.IndexDeletionPolicy = new KeepLastNDeletionPolicy(this, N);
            conf.MaxBufferedDocs = 10;
            conf.Codec.CompoundFormat.ShouldUseCompoundFile = useCompoundFile;
            IndexWriter writer = new IndexWriter(dir, conf);
            KeepLastNDeletionPolicy policy = (KeepLastNDeletionPolicy)writer.Config.IndexDeletionPolicy;
            writer.Dispose();
            Term searchTerm = new Term("content", "aaa");
            Query query = new TermQuery(searchTerm);
            for (int i = 0; i < N + 1; i++)
            {
                conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
                conf.OpenMode = OpenMode.Append;
                conf.IndexDeletionPolicy = policy;
                conf.MaxBufferedDocs = 10;
                conf.Codec.CompoundFormat.ShouldUseCompoundFile = useCompoundFile;
                writer = new IndexWriter(dir, conf);
                policy = (KeepLastNDeletionPolicy)writer.Config.IndexDeletionPolicy;
                for (int j = 0; j < 17; j++)
                {
                    AddDocWithID(writer, i * (N + 1) + j);
                }

                // this is a commit
                writer.Dispose();
                conf = new IndexWriterConfig(new MockAnalyzer(Random())) { IndexDeletionPolicy = policy, MergePolicy = NoMergePolicy.Instance };
                writer = new IndexWriter(dir, conf);
                policy = (KeepLastNDeletionPolicy)writer.Config.IndexDeletionPolicy;
                writer.DeleteDocuments(new Term("id", "" + (i * (N + 1) + 3)));
                // this is a commit
                writer.Dispose();
                IndexReader reader = DirectoryReader.Open(dir);
                IndexSearcher subsearcher = NewSearcher(reader);
                ScoreDoc[] subhits = subsearcher.Search(query, 1000).ScoreDocs;
                AssertEquals(16, subhits.Length);
                reader.Dispose();
                IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
                iwc.OpenMode = OpenMode.Create;
                iwc.IndexDeletionPolicy = policy;
                writer = new IndexWriter(dir, iwc);
                policy = (KeepLastNDeletionPolicy)writer.Config.IndexDeletionPolicy;
                // This will not commit: there are no changes
                // pending because we opened for "create":
                writer.Dispose();
            }

            AssertEquals(3 * (N + 1) + 1, policy.numOnInit);
            AssertEquals(3 * (N + 1) + 1, policy.numOnCommit);
            IndexReader rwReader = DirectoryReader.Open(dir);
            IndexSearcher searcher = NewSearcher(rwReader);
            ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
            AssertEquals(0, hits.Length);
            // Simplistic check: just verify only the past N segments_N's still
            // exist, and, I can open a reader on each:
            long gen = SegmentInfos.GetLastCommitGeneration(dir);
            int expectedCount = 0;
            rwReader.Dispose();
            for (int i = 0; i < N + 1; i++)
            {
                try
                {
                    IndexReader reader = DirectoryReader.Open(dir);
                    // Work backwards in commits on what the expected
                    // count should be.
                    searcher = NewSearcher(reader);
                    hits = searcher.Search(query, 1000).ScoreDocs;
                    AssertEquals(expectedCount, hits.Length);
                    if (expectedCount == 0)
                    {
                        expectedCount = 16;
                    }
                    else if (expectedCount == 16)
                    {
                        expectedCount = 17;
                    }
                    else if (expectedCount == 17)
                    {
                        expectedCount = 0;
                    }

                    reader.Dispose();
                    if (i == N)
                    {
                        Fail("should have failed on commits before last " + N);
                    }
                }
                catch (IOException)
                {
                    if (i != N)
                    {
                        throw;
                    }
                }

                if (i < N)
                {
                    dir.DeleteFile(IndexFileNames.FileNameFromGeneration(IndexFileNames.Segments, "", gen));
                }

                gen--;
            }

            dir.Dispose();
        }
    }

    public virtual void TestKeepLastNCommitsDeletionPolicy()
    {
        int numCommitsToKeep = 3;
        IndexWriterConfig conf = new IndexWriterConfig(new MockAnalyzer(Random()));
        conf.IndexDeletionPolicy = new KeepLastNCommitsDeletionPolicy(numCommitsToKeep);
        AssertEquals(typeof(KeepLastNCommitsDeletionPolicy), conf.IndexDeletionPolicy.GetType());
        // Create an index and make several commits
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, conf);
        for (int i = 0; i < 5; i++)
        {
            AddDoc(writer);
            writer.Commit();
        }

        writer.Dispose();
        // Check that only the last N commits are kept
        IList<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        AssertEquals(numCommitsToKeep, commits.Count);
        // Verify that we can open and read from each of the remaining commits
        foreach (IndexCommit commit in commits)
        {
            using (DirectoryReader reader = DirectoryReader.Open(commit))
            {
                AssertTrue(reader.NumDocs > 0);
            }
        }

        // Check that the retained commits are the most recent ones
        long latestGen = commits.GetLast().Generation;
        for (int i = 0; i < numCommitsToKeep; i++)
        {
            AssertEquals(latestGen - i, commits[commits.Count - 1 - i].Generation);
        }

        dir.Dispose();
    }

    public virtual void TestKeepLastNCommitsDeletionPolicyWithZeroCommits()
    {
        int numCommitsToKeep = 0;
        IndexWriterConfig conf = new IndexWriterConfig(new MockAnalyzer(Random()));
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => { conf.IndexDeletionPolicy = new KeepLastNCommitsDeletionPolicy(numCommitsToKeep); });
        AssertTrue(expected.GetMessage().Contains("number of recent commits to keep must be positive"));
    }

    private void AddDocWithID(IndexWriter writer, int id)
    {
        Document doc = new Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.No));
        doc.Add(NewStringField("id", "" + id, Field.Store.No));
        writer.AddDocument(doc);
    }

    private void AddDoc(IndexWriter writer)
    {
        Document doc = new Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.No));
        writer.AddDocument(doc);
    }
}
