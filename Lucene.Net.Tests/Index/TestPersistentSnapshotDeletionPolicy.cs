using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Store;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public class TestPersistentSnapshotDeletionPolicy : TestSnapshotDeletionPolicy
{
    public override void SetUp()
    {
        base.SetUp();
    }

    public override void TearDown()
    {
        base.TearDown();
    }

    private SnapshotDeletionPolicy GetDeletionPolicy(Org.Apache.Lucene.Store.Directory dir)
    {
        return new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.CREATE);
    }

    public virtual void TestExistingSnapshots()
    {
        int numSnapshots = 3;
        MockDirectoryWrapper dir = NewMockDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), GetDeletionPolicy(dir)));
        PersistentSnapshotDeletionPolicy psdp = (PersistentSnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        AssertNull(psdp.GetLastSaveFile());
        PrepareIndexAndSnapshots(psdp, writer, numSnapshots);
        AssertNotNull(psdp.GetLastSaveFile());
        writer.Dispose();
        // Make sure only 1 save file exists:
        int count = 0;
        foreach (string file in dir.ListAll())
        {
            if (file.StartsWith(PersistentSnapshotDeletionPolicy.SNAPSHOTS_PREFIX))
            {
                count++;
            }
        }

        AssertEquals(1, count);
        // Make sure we fsync:
        dir.Crash();
        dir.ClearCrash();
        // Re-initialize and verify snapshots were persisted
        psdp = new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.APPEND);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), psdp));
        psdp = (PersistentSnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        AssertEquals(numSnapshots, psdp.GetSnapshots().Count);
        AssertEquals(numSnapshots, psdp.GetSnapshotCount());
        AssertSnapshotExists(dir, psdp, numSnapshots, false);
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        snapshots.Add(psdp.Snapshot());
        AssertEquals(numSnapshots + 1, psdp.GetSnapshots().Count);
        AssertEquals(numSnapshots + 1, psdp.GetSnapshotCount());
        AssertSnapshotExists(dir, psdp, numSnapshots + 1, false);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestNoSnapshotInfos()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.CREATE);
        dir.Dispose();
    }

    public virtual void TestMissingSnapshots()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.APPEND);
        }));
        dir.Dispose();
    }

    public virtual void TestExceptionDuringSave()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.CREATE_OR_APPEND)));
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        PersistentSnapshotDeletionPolicy psdp = (PersistentSnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        try
        {
            psdp.Snapshot();
        }
        catch (System.IO.IOException ioe)
        {
            if (ioe.GetMessage().Equals("now fail on purpose"))
            {
            }
            else
            {
                throw ioe;
            }
        }

        AssertEquals(0, psdp.GetSnapshotCount());
        writer.Dispose();
        AssertEquals(1, DirectoryReader.ListCommits(dir).Count);
        dir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure : MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (CallStackContains(typeof(PersistentSnapshotDeletionPolicy), "persist"))
            {
                throw new System.IO.IOException("now fail on purpose");
            }
        }
    }

    public virtual void TestSnapshotRelease()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), GetDeletionPolicy(dir)));
        PersistentSnapshotDeletionPolicy psdp = (PersistentSnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        PrepareIndexAndSnapshots(psdp, writer, 1);
        writer.Dispose();
        psdp.Release(snapshots[0]);
        psdp = new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.APPEND);
        AssertEquals("Should have no snapshots !", 0, psdp.GetSnapshotCount());
        dir.Dispose();
    }

    public virtual void TestSnapshotReleaseByGeneration()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, GetConfig(Random(), GetDeletionPolicy(dir)));
        PersistentSnapshotDeletionPolicy psdp = (PersistentSnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        PrepareIndexAndSnapshots(psdp, writer, 1);
        writer.Dispose();
        psdp.Release(snapshots[0].GetGeneration());
        psdp = new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.APPEND);
        AssertEquals("Should have no snapshots !", 0, psdp.GetSnapshotCount());
        dir.Dispose();
    }
}