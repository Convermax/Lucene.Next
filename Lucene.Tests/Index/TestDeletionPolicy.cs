using Lucene.Document;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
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
using Version = Lucene.Util.Version;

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
        long last = SegmentInfos.GenerationFromSegmentsFileName(firstCommit.GetSegmentsFileName());
        AssertEquals(last, firstCommit.GetGeneration());
        for (int i = 1; i < commits.Count; i++)
        {
            IndexCommit commit = commits[i];
            long now = SegmentInfos.GenerationFromSegmentsFileName(commit.GetSegmentsFileName());
            AssertTrue("SegmentInfos commits are out-of-order", now > last);
            AssertEquals(now, commit.GetGeneration());
            last = now;
        }
    }

    internal class KeepAllDeletionPolicy : IndexDeletionPolicy
    {
        internal int numOnInit;
        internal int numOnCommit;
        internal Lucene.Store.Directory dir;
        internal KeepAllDeletionPolicy(TestDeletionPolicy pclass, Lucene.Store.Directory dir)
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
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
            AssertEquals("lastCommit.segmentCount()=" + lastCommit.GetSegmentCount() + " vs IndexReader.segmentCount=" + r.Leaves().Count, r.Leaves().Count, lastCommit.GetSegmentCount());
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
                AssertTrue(commit.IsDeleted());
            }
        }

        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
            this.pclass.VerifyCommitOrder(commits);
            int size = commits.Count;
            // Delete all but last one:
            for (int i = 0; i < size - 1; i++)
            {
                ((IndexCommit)(commits[i])).Delete();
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
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: onInit");
            }

            this.pclass.VerifyCommitOrder(commits);
            numOnInit++;
            // do no deletions on init
            DoDeletes(commits, false);
        }

        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: onCommit");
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
                string fileName = ((IndexCommit)(commits[commits.Count - 1])).GetSegmentsFileName();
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
                ((IndexCommit)(commits[i])).Delete();
                numDelete++;
            }
        }

        private readonly TestDeletionPolicy pclass;
    }

    internal static long GetCommitTime(IndexCommit commit)
    {
        return long.Parse(commit.GetUserData()["commitTime"]);
    }

    /*
     * Delete a commit only when it has been obsoleted by N
     * seconds.
     */
    internal class ExpirationTimeDeletionPolicy : IndexDeletionPolicy
    {
        internal Lucene.Store.Directory dir;
        internal double expirationTimeSeconds;
        internal int numDelete;
        public ExpirationTimeDeletionPolicy(TestDeletionPolicy pclass, Lucene.Store.Directory dir, double seconds)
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(new ExpirationTimeDeletionPolicy(this, dir, SECONDS));
        conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(true);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        ExpirationTimeDeletionPolicy policy = (ExpirationTimeDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        Dictionary<string, string> commitData = new Dictionary<string, string>();
        commitData.Put("commitTime", DummySystem.NanoTime().ToString());
        writer.SetLiveCommitData(commitData.EntrySet());
        writer.Commit();
        writer.Dispose();
        long lastDeleteTime = 0;
        int targetNumDelete = TestUtil.NextInt(Random(), 1, 5);
        while (policy.numDelete < targetNumDelete)
        {
            // Record last time when writer performed deletes of
            // past commits
            lastDeleteTime = DummySystem.NanoTime();
            conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetIndexDeletionPolicy(policy);
            conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(true);
            writer = new Lucene.Index.IndexWriter(dir, conf);
            policy = (ExpirationTimeDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
            for (int j = 0; j < 17; j++)
            {
                AddDoc(writer);
            }

            commitData = new Dictionary<string, string>();
            commitData.Put("commitTime", DummySystem.NanoTime().ToString());
            writer.SetLiveCommitData(commitData.EntrySet());
            writer.Commit();
            writer.Dispose();
            Thread.Sleep((int)((1000.0 * (SECONDS / 5.0))));
        }

        // Then simplistic check: just verify that the
        // segments_N's that still exist are in fact within SECONDS
        // seconds of the last one's mod time, and, that I can
        // open a reader on each:
        long gen = SegmentInfos.GetLastCommitGeneration(dir);
        string fileName = IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", gen);
        bool oneSecondResolution = true;
        while (gen > 0)
        {
            try
            {
                IndexReader reader = DirectoryReader.Open(dir);
                reader.Dispose();
                fileName = IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", gen);
                // if we are on a filesystem that seems to have only
                // 1 second resolution, allow +1 second in commit
                // age tolerance:
                SegmentInfos sis = SegmentInfos.ReadCommit(dir, fileName);
                AssertEquals(Version.LATEST, sis.GetCommitLuceneVersion());
                AssertEquals(Version.LATEST, sis.GetMinSegmentLuceneVersion());
                long modTime = long.Parse(sis.GetUserData()["commitTime"]);
                oneSecondResolution &= (modTime % 1000) == 0;
                long leeway = (long)(((SECONDS + (oneSecondResolution ? 1.0 : 0.0)) * 1000));
                AssertTrue("commit point was older than " + SECONDS + " seconds (" + (lastDeleteTime - modTime) + " ms) but did not get deleted ", lastDeleteTime - modTime <= leeway);
            }
            catch (System.IO.IOException _)
            {
                // OK
                break;
            }

            dir.DeleteFile(IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", gen));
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
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: cycle pass=" + pass);
            }

            bool useCompoundFile = (pass % 2) != 0;
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(new KeepAllDeletionPolicy(this, dir)).SetMaxBufferedDocs(10).SetMergeScheduler(new SerialMergeScheduler());
            conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(useCompoundFile);
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
            KeepAllDeletionPolicy policy = (KeepAllDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
            for (int i = 0; i < 107; i++)
            {
                AddDoc(writer);
            }

            writer.Dispose();
            bool needsMerging;
            {
                Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
                needsMerging = r.Leaves().Count != 1;
                r.Dispose();
            }

            if (needsMerging)
            {
                conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetIndexDeletionPolicy(policy);
                conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(useCompoundFile);
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: open writer for forceMerge");
                }

                writer = new Lucene.Index.IndexWriter(dir, conf);
                policy = (KeepAllDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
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
                dir.DeleteFile(IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", gen));
                gen--;
                if (gen > 0)
                {
                    // Now that we've removed a commit point, which
                    // should have orphan'd at least one index file.
                    // Open & close a writer and assert that it
                    // actually removed something:
                    int preCount = dir.ListAll().Length;
                    writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetIndexDeletionPolicy(policy));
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(new KeepAllDeletionPolicy(this, dir)).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(10)));
        KeepAllDeletionPolicy policy = (KeepAllDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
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
            if (lastCommit == null || commit.GetGeneration() > lastCommit.GetGeneration())
                lastCommit = commit;
        }

        AssertTrue(lastCommit != null);
        // Now add 1 doc and merge
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(policy));
        AddDoc(writer);
        AssertEquals(11, writer.GetDocStats().numDocs);
        writer.ForceMerge(1);
        writer.Dispose();
        AssertEquals(6, DirectoryReader.ListCommits(dir).Count);
        // Now open writer on the commit just before merge:
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(policy).SetIndexCommit(lastCommit).SetMergePolicy(NewLogMergePolicy(10)));
        AssertEquals(10, writer.GetDocStats().numDocs);
        // Should undo our rollback:
        writer.Rollback();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        // Still merged, still 11 docs
        AssertEquals(1, r.Leaves().Count);
        AssertEquals(11, r.NumDocs());
        r.Dispose();
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(policy).SetIndexCommit(lastCommit).SetMergePolicy(NewLogMergePolicy(10)));
        AssertEquals(10, writer.GetDocStats().numDocs);
        // Commits the rollback:
        writer.Dispose();
        // Now 7 because we made another commit
        AssertEquals(7, DirectoryReader.ListCommits(dir).Count);
        r = DirectoryReader.Open(dir);
        // Not fully merged because we rolled it back, and now only
        // 10 docs
        AssertTrue(r.Leaves().Count > 1);
        AssertEquals(10, r.NumDocs());
        r.Dispose();
        // Re-merge
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(policy));
        writer.ForceMerge(1);
        writer.Dispose();
        r = DirectoryReader.Open(dir);
        AssertEquals(1, r.Leaves().Count);
        AssertEquals(10, r.NumDocs());
        r.Dispose();
        // Now open writer on the commit just before merging,
        // but this time keeping only the last commit:
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexCommit(lastCommit).SetMergePolicy(NewLogMergePolicy(10)));
        AssertEquals(10, writer.GetDocStats().numDocs);
        // Reader still sees fully merged index, because writer
        // opened on the prior commit has not yet committed:
        r = DirectoryReader.Open(dir);
        AssertEquals(1, r.Leaves().Count);
        AssertEquals(10, r.NumDocs());
        r.Dispose();
        writer.Dispose();
        // Now reader sees not-fully-merged index:
        r = DirectoryReader.Open(dir);
        AssertTrue(r.Leaves().Count > 1);
        AssertEquals(10, r.NumDocs());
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
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetIndexDeletionPolicy(new KeepNoneOnInitDeletionPolicy(this)).SetMaxBufferedDocs(10);
            conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(useCompoundFile);
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
            KeepNoneOnInitDeletionPolicy policy = (KeepNoneOnInitDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
            for (int i = 0; i < 107; i++)
            {
                AddDoc(writer);
            }

            writer.Dispose();
            conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetIndexDeletionPolicy(policy);
            conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(true);
            writer = new Lucene.Index.IndexWriter(dir, conf);
            policy = (KeepNoneOnInitDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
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
            Lucene.Store.Directory dir = NewDirectory();
            KeepLastNDeletionPolicy policy = new KeepLastNDeletionPolicy(this, N);
            for (int j = 0; j < N + 1; j++)
            {
                Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetIndexDeletionPolicy(policy).SetMaxBufferedDocs(10);
                conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(useCompoundFile);
                Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
                policy = (KeepLastNDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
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
                catch (System.IO.IOException e)
                {
                    if (i != N)
                    {
                        throw;
                    }
                }

                if (i < N)
                {
                    dir.DeleteFile(IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", gen));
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
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetIndexDeletionPolicy(new KeepLastNDeletionPolicy(this, N)).SetMaxBufferedDocs(10);
            conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(useCompoundFile);
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
            KeepLastNDeletionPolicy policy = (KeepLastNDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
            writer.Dispose();
            Term searchTerm = new Term("content", "aaa");
            Query query = new TermQuery(searchTerm);
            for (int i = 0; i < N + 1; i++)
            {
                conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetIndexDeletionPolicy(policy).SetMaxBufferedDocs(10);
                conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(useCompoundFile);
                writer = new Lucene.Index.IndexWriter(dir, conf);
                policy = (KeepLastNDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
                for (int j = 0; j < 17; j++)
                {
                    AddDocWithID(writer, i * (N + 1) + j);
                }

                // this is a commit
                writer.Dispose();
                conf = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(policy).SetMergePolicy(NoMergePolicy.INSTANCE);
                writer = new Lucene.Index.IndexWriter(dir, conf);
                policy = (KeepLastNDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
                writer.DeleteDocuments(new Term("id", "" + (i * (N + 1) + 3)));
                // this is a commit
                writer.Dispose();
                IndexReader reader = DirectoryReader.Open(dir);
                IndexSearcher subsearcher = NewSearcher(reader);
                ScoreDoc[] subhits = subsearcher.Search(query, 1000).scoreDocs;
                AssertEquals(16, subhits.Length);
                reader.Dispose();
                writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetIndexDeletionPolicy(policy));
                policy = (KeepLastNDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
                // This will not commit: there are no changes
                // pending because we opened for "create":
                writer.Dispose();
            }

            AssertEquals(3 * (N + 1) + 1, policy.numOnInit);
            AssertEquals(3 * (N + 1) + 1, policy.numOnCommit);
            IndexReader rwReader = DirectoryReader.Open(dir);
            IndexSearcher searcher = NewSearcher(rwReader);
            ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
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
                    hits = searcher.Search(query, 1000).scoreDocs;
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
                catch (System.IO.IOException e)
                {
                    if (i != N)
                    {
                        throw;
                    }
                }

                if (i < N)
                {
                    dir.DeleteFile(IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", gen));
                }

                gen--;
            }

            dir.Dispose();
        }
    }

    public virtual void TestKeepLastNCommitsDeletionPolicy()
    {
        int numCommitsToKeep = 3;
        Lucene.Index.IndexWriterConfig conf = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetIndexDeletionPolicy(new KeepLastNCommitsDeletionPolicy(numCommitsToKeep));
        AssertEquals(typeof(KeepLastNCommitsDeletionPolicy), conf.GetIndexDeletionPolicy().GetType());
        // Create an index and make several commits
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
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
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(commit))
            {
                AssertTrue(reader.NumDocs() > 0);
            }
        }

        // Check that the retained commits are the most recent ones
        long latestGen = commits.GetLast().GetGeneration();
        for (int i = 0; i < numCommitsToKeep; i++)
        {
            AssertEquals(latestGen - i, commits[commits.Count - 1 - i].GetGeneration());
        }

        dir.Dispose();
    }

    public virtual void TestKeepLastNCommitsDeletionPolicyWithZeroCommits()
    {
        int numCommitsToKeep = 0;
        Lucene.Index.IndexWriterConfig conf = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => conf.SetIndexDeletionPolicy(new KeepLastNCommitsDeletionPolicy(numCommitsToKeep))));
        AssertTrue(expected.GetMessage().Contains("number of recent commits to keep must be positive"));
    }

    private void AddDocWithID(Lucene.Index.IndexWriter writer, int id)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        doc.Add(NewStringField("id", "" + id, Field.Store.NO));
        writer.AddDocument(doc);
    }

    private void AddDoc(Lucene.Index.IndexWriter writer)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        writer.AddDocument(doc);
    }
}