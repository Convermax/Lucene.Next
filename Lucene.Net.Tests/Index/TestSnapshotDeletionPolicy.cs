using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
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
public class TestSnapshotDeletionPolicy : LuceneTestCase
{
    public static readonly string INDEX_PATH = "test.snapshots";
    protected virtual Org.Apache.Lucene.Index.IndexWriterConfig GetConfig(Random random, IndexDeletionPolicy dp)
    {
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(random));
        if (dp != null)
        {
            conf.SetIndexDeletionPolicy(dp);
        }

        return conf;
    }

    protected virtual void CheckSnapshotExists(Org.Apache.Lucene.Store.Directory dir, IndexCommit c)
    {
        string segFileName = c.GetSegmentsFileName();
        AssertTrue("segments file not found in directory: " + segFileName, SlowFileExists(dir, segFileName));
    }

    protected virtual void CheckMaxDoc(IndexCommit commit, int expectedMaxDoc)
    {
        IndexReader reader = DirectoryReader.Open(commit);
        try
        {
            AssertEquals(expectedMaxDoc, reader.MaxDoc());
        }
        finally
        {
            reader.Dispose();
        }
    }

    protected IList<IndexCommit> snapshots = new List();
    protected virtual void PrepareIndexAndSnapshots(SnapshotDeletionPolicy sdp, Org.Apache.Lucene.Index.IndexWriter writer, int numSnapshots)
    {
        for (int i = 0; i < numSnapshots; i++)
        {
            // create dummy document to trigger commit.
            writer.AddDocument(new Org.Apache.Lucene.Document.Document());
            writer.Commit();
            snapshots.Add(sdp.Snapshot());
        }
    }

    protected virtual SnapshotDeletionPolicy GetDeletionPolicy()
    {
        return new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
    }

    protected virtual void AssertSnapshotExists(Org.Apache.Lucene.Store.Directory dir, SnapshotDeletionPolicy sdp, int numSnapshots, bool checkIndexCommitSame)
    {
        for (int i = 0; i < numSnapshots; i++)
        {
            IndexCommit snapshot = snapshots[i];
            CheckMaxDoc(snapshot, i + 1);
            CheckSnapshotExists(dir, snapshot);
            if (checkIndexCommitSame)
            {
                AssertSame(snapshot, sdp.GetIndexCommit(snapshot.GetGeneration()));
            }
            else
            {
                AssertEquals(snapshot.GetGeneration(), sdp.GetIndexCommit(snapshot.GetGeneration()).GetGeneration());
            }
        }
    }

    public virtual void TestSnapshotDeletionPolicy()
    {
        Org.Apache.Lucene.Store.Directory fsDir = NewDirectory();
        RunTest(Random(), fsDir);
        fsDir.Dispose();
    }

    [SuppressForbidden(reason: "Thread sleep")]
    private void RunTest(Random random, Org.Apache.Lucene.Store.Directory dir)
    {
        int maxIterations = TEST_NIGHTLY ? 100 : 10;
        SnapshotDeletionPolicy dp = GetDeletionPolicy();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(random)).SetIndexDeletionPolicy(dp).SetMaxBufferedDocs(2));
        // Verify we catch misuse:
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            dp.Snapshot();
        }));
        writer.Commit();
        ThreadWrapper t = new AnonymousThreadWrapper(maxIterations, writer);
        t.Start();
        // While the above indexing thread is running, take many
        // backups:
        do
        {
            BackupIndex(dir, dp);
            Thread.Sleep(20);
        }
        while (t.IsAlive());
        t.Join();
        // Add one more document to force writer to commit a
        // final segment, so deletion policy has a chance to
        // delete again:
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        doc.Add(NewField("content", "aaa", customType));
        writer.AddDocument(doc);
        // Make sure we don't have any leftover files in the
        // directory:
        writer.Dispose();
        TestIndexWriter.AssertNoUnreferencedFiles(dir, "some files were not deleted but should have been");
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        [SuppressForbidden(reason: "Thread sleep")]
        public void Run()
        {
            int iterations = 0;
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            FieldType customType = new FieldType(TextField.TYPE_STORED);
            customType.SetStoreTermVectors(true);
            customType.SetStoreTermVectorPositions(true);
            customType.SetStoreTermVectorOffsets(true);
            doc.Add(NewField("content", "aaa", customType));
            do
            {
                for (int i = 0; i < 27; i++)
                {
                    try
                    {
                        writer.AddDocument(doc);
                    }
                    catch (Exception t)
                    {
                        t.PrintStackTrace(System.@out);
                        Fail("addDocument failed");
                    }

                    if (i % 2 == 0)
                    {
                        try
                        {
                            writer.Commit();
                        }
                        catch (Exception e)
                        {
                            throw new Exception(e);
                        }
                    }
                }

                try
                {
                    Thread.Sleep(1);
                }
                catch (InterruptedException ie)
                {
                    throw new ThreadInterruptedException(ie);
                }
            }
            while (++iterations < maxIterations);
        }

        private readonly int maxIterations;
        private readonly Org.Apache.Lucene.Index.IndexWriter writer;
        public AnonymousThreadWrapper(int maxIterations, Org.Apache.Lucene.Index.IndexWriter writer)
        {
            this.maxIterations = maxIterations;
            this.writer = writer;
        }
    }

    /// <summary>
    /// Example showing how to use the SnapshotDeletionPolicy to take a backup. This method does not
    /// really do a backup; instead, it reads every byte of every file just to test that the files
    /// indeed exist and are readable even while the index is changing.
    /// </summary>
    public virtual void BackupIndex(Org.Apache.Lucene.Store.Directory dir, SnapshotDeletionPolicy dp)
    {
        // To backup an index we first take a snapshot:
        IndexCommit snapshot = dp.Snapshot();
        try
        {
            CopyFiles(dir, snapshot);
        }
        finally
        {
            // Make sure to release the snapshot, otherwise these
            // files will never be deleted during this IndexWriter
            // session:
            dp.Release(snapshot);
        }
    }

    private void CopyFiles(Org.Apache.Lucene.Store.Directory dir, IndexCommit cp)
    {
        // While we hold the snapshot, and nomatter how long
        // we take to do the backup, the IndexWriter will
        // never delete the files in the snapshot:
        Collection<string> files = cp.GetFileNames();
        foreach (string fileName in files)
        {
            // NOTE: in a real backup you would not use
            // readFile; you would need to use something else
            // that copies the file to a backup location.  This
            // could even be a spawned shell process (eg "tar",
            // "zip") that takes the list of files and builds a
            // backup.
            ReadFile(dir, fileName);
        }
    }

    internal byte[] buffer = new byte[4096];
    [SuppressForbidden(reason: "Thread sleep")]
    private void ReadFile(Org.Apache.Lucene.Store.Directory dir, string name)
    {
        IndexInput input = dir.OpenInput(name, IOContext.READONCE);
        try
        {
            long size = dir.FileLength(name);
            long bytesLeft = size;
            while (bytesLeft > 0)
            {
                int numToRead;
                if (bytesLeft < buffer.Length)
                    numToRead = (int)(bytesLeft);
                else
                    numToRead = buffer.Length;
                input.ReadBytes(buffer, 0, numToRead, false);
                bytesLeft -= numToRead;
            }

            // Don't do this in your real backups!  This is just
            // to force a backup to take a somewhat long time, to
            // make sure we are exercising the fact that the
            // IndexWriter should not delete this file even when I
            // take my time reading it.
            Thread.Sleep(1);
        }
        finally
        {
            input.Dispose();
        }
    }

    public virtual void TestBasicSnapshots()
    {
        int numSnapshots = 3;
        // Create 3 snapshots: snapshot0, snapshot1, snapshot2
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), GetDeletionPolicy()));
        SnapshotDeletionPolicy sdp = (SnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        PrepareIndexAndSnapshots(sdp, writer, numSnapshots);
        writer.Dispose();
        AssertEquals(numSnapshots, sdp.GetSnapshots().Count);
        AssertEquals(numSnapshots, sdp.GetSnapshotCount());
        AssertSnapshotExists(dir, sdp, numSnapshots, true);
        // open a reader on a snapshot - should succeed.
        DirectoryReader.Open(snapshots[0]).Dispose();
        // open a new IndexWriter w/ no snapshots to keep and assert that all snapshots are gone.
        sdp = GetDeletionPolicy();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), sdp));
        writer.DeleteUnusedFiles();
        writer.Dispose();
        AssertEquals("no snapshots should exist", 1, DirectoryReader.ListCommits(dir).Count);
        dir.Dispose();
    }

    public virtual void TestMultiThreadedSnapshotting()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), GetDeletionPolicy()));
        SnapshotDeletionPolicy sdp = (SnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        ThreadWrapper[] threads = new ThreadWrapper[10];
        IndexCommit[] snapshots = new IndexCommit[threads.Length];
        CountDownLatch startingGun = new CountDownLatch(1);
        for (int i = 0; i < threads.Length; i++)
        {
            int finalI = i;
            threads[i] = new AnonymousThreadWrapper1(this, startingGun, writer, finalI, sdp);
            threads[i].SetName("t" + i);
        }

        foreach (ThreadWrapper t in threads)
        {
            t.Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        // Do one last commit, so that after we release all snapshots, we stay w/ one commit
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        for (int i = 0; i < threads.Length; i++)
        {
            sdp.Release(snapshots[i]);
            writer.DeleteUnusedFiles();
        }

        AssertEquals(1, DirectoryReader.ListCommits(dir).Count);
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                startingGun.Await();
                writer.AddDocument(new Org.Apache.Lucene.Document.Document());
                writer.Commit();
                this.pclass.snapshots[finalI] = sdp.Snapshot();
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly TestSnapshotDeletionPolicy pclass;
        private readonly CountDownLatch startingGun;
        private readonly Org.Apache.Lucene.Index.IndexWriter writer;
        private readonly int finalI;
        private readonly SnapshotDeletionPolicy sdp;
        public AnonymousThreadWrapper1(TestSnapshotDeletionPolicy pclass, CountDownLatch startingGun, Org.Apache.Lucene.Index.IndexWriter writer, int finalI, SnapshotDeletionPolicy sdp)
        {
            this.pclass = pclass;
            this.startingGun = startingGun;
            this.writer = writer;
            this.finalI = finalI;
            this.sdp = sdp;
        }
    }

    public virtual void TestRollbackToOldSnapshot()
    {
        int numSnapshots = 2;
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        SnapshotDeletionPolicy sdp = GetDeletionPolicy();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), sdp));
        PrepareIndexAndSnapshots(sdp, writer, numSnapshots);
        writer.Dispose();
        // now open the writer on "snapshot0" - make sure it succeeds
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), sdp).SetIndexCommit(snapshots[0]));
        // this does the actual rollback
        writer.Commit();
        writer.DeleteUnusedFiles();
        AssertSnapshotExists(dir, sdp, numSnapshots - 1, false);
        writer.Dispose();
        // but 'snapshot1' files will still exist (need to release snapshot before they can be deleted).
        string segFileName = snapshots[1].GetSegmentsFileName();
        AssertTrue("snapshot files should exist in the directory: " + segFileName, SlowFileExists(dir, segFileName));
        dir.Dispose();
    }

    public virtual void TestReleaseSnapshot()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), GetDeletionPolicy()));
        SnapshotDeletionPolicy sdp = (SnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        PrepareIndexAndSnapshots(sdp, writer, 1);
        // Create another commit - we must do that, because otherwise the "snapshot"
        // files will still remain in the index, since it's the last commit.
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        // Release
        string segFileName = snapshots[0].GetSegmentsFileName();
        sdp.Release(snapshots[0]);
        writer.DeleteUnusedFiles();
        writer.Dispose();
        AssertFalse("segments file should not be found in dirctory: " + segFileName, SlowFileExists(dir, segFileName));
        dir.Dispose();
    }

    public virtual void TestSnapshotLastCommitTwice()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), GetDeletionPolicy()));
        SnapshotDeletionPolicy sdp = (SnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        IndexCommit s1 = sdp.Snapshot();
        IndexCommit s2 = sdp.Snapshot();
        // should be the same instance
        AssertSame(s1, s2);
        // create another commit
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        // release "s1" should not delete "s2"
        sdp.Release(s1);
        writer.DeleteUnusedFiles();
        CheckSnapshotExists(dir, s2);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingCommits()
    {
        // Tests the behavior of SDP when commits that are given at ctor are missing
        // on onInit().
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), GetDeletionPolicy()));
        SnapshotDeletionPolicy sdp = (SnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        IndexCommit s1 = sdp.Snapshot();
        // create another commit, not snapshotted.
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Dispose();
        // open a new writer w/ KeepOnlyLastCommit policy, so it will delete "s1"
        // commit.
        new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), null)).Dispose();
        AssertFalse("snapshotted commit should not exist", SlowFileExists(dir, s1.GetSegmentsFileName()));
        dir.Dispose();
    }
}