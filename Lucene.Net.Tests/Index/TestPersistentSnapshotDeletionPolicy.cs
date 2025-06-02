using Lucene.Document;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Store;
using Lucene.Tests.Store;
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
public class TestPersistentSnapshotDeletionPolicy : TestSnapshotDeletionPolicy
{
    [Before]
    public override void SetUp()
    {
        base.SetUp();
    }

    [After]
    public override void TearDown()
    {
        base.TearDown();
    }

    private SnapshotDeletionPolicy GetDeletionPolicy(Lucene.Store.Directory dir)
    {
        return new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.CREATE);
    }

    [Test]
    public virtual void TestExistingSnapshots()
    {
        int numSnapshots = 3;
        MockDirectoryWrapper dir = NewMockDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, GetConfig(Random(), GetDeletionPolicy(dir)));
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
        writer = new Lucene.Index.IndexWriter(dir, GetConfig(Random(), psdp));
        psdp = (PersistentSnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        AssertEquals(numSnapshots, psdp.GetSnapshots().Count);
        AssertEquals(numSnapshots, psdp.GetSnapshotCount());
        AssertSnapshotExists(dir, psdp, numSnapshots, false);
        writer.AddDocument(new Lucene.Document.Document());
        writer.Commit();
        snapshots.Add(psdp.Snapshot());
        AssertEquals(numSnapshots + 1, psdp.GetSnapshots().Count);
        AssertEquals(numSnapshots + 1, psdp.GetSnapshotCount());
        AssertSnapshotExists(dir, psdp, numSnapshots + 1, false);
        writer.Dispose();
        dir.Dispose();
    }

    [Test]
    public virtual void TestNoSnapshotInfos()
    {
        Lucene.Store.Directory dir = NewDirectory();
        new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.CREATE);
        dir.Dispose();
    }

    [Test]
    public virtual void TestMissingSnapshots()
    {
        Lucene.Store.Directory dir = NewDirectory();
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.APPEND);
        }));
        dir.Dispose();
    }

    public virtual void TestExceptionDuringSave()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(new AnonymousFailure());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, GetConfig(Random(), new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.CREATE_OR_APPEND)));
        writer.AddDocument(new Lucene.Document.Document());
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

    private sealed class AnonymousFailure : MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (CallStackContains(typeof(PersistentSnapshotDeletionPolicy), "persist"))
            {
                throw new System.IO.IOException("now fail on purpose");
            }
        }
    }

    [Test]
    public virtual void TestSnapshotRelease()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, GetConfig(Random(), GetDeletionPolicy(dir)));
        PersistentSnapshotDeletionPolicy psdp = (PersistentSnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        PrepareIndexAndSnapshots(psdp, writer, 1);
        writer.Dispose();
        psdp.Release(snapshots[0]);
        psdp = new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.APPEND);
        AssertEquals("Should have no snapshots !", 0, psdp.GetSnapshotCount());
        dir.Dispose();
    }

    [Test]
    public virtual void TestSnapshotReleaseByGeneration()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, GetConfig(Random(), GetDeletionPolicy(dir)));
        PersistentSnapshotDeletionPolicy psdp = (PersistentSnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        PrepareIndexAndSnapshots(psdp, writer, 1);
        writer.Dispose();
        psdp.Release(snapshots[0].GetGeneration());
        psdp = new PersistentSnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy(), dir, OpenMode.APPEND);
        AssertEquals("Should have no snapshots !", 0, psdp.GetSnapshotCount());
        dir.Dispose();
    }
}