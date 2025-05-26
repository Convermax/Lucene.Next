using Org.Apache.Lucene.Document;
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
public class TestCrash : LuceneTestCase
{
    private Org.Apache.Lucene.Index.IndexWriter InitIndex(Random random, bool initialCommit)
    {
        return InitIndex(random, NewMockDirectory(random, NoLockFactory.INSTANCE), initialCommit, true);
    }

    private Org.Apache.Lucene.Index.IndexWriter InitIndex(Random random, MockDirectoryWrapper dir, bool initialCommit, bool commitOnClose)
    {
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(random)).SetMaxBufferedDocs(10).SetMergeScheduler(new ConcurrentMergeScheduler()).SetCommitOnClose(commitOnClose));
        ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
        if (initialCommit)
        {
            writer.Commit();
        }

        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        doc.Add(NewTextField("id", "0", Field.Store.NO));
        for (int i = 0; i < 157; i++)
            writer.AddDocument(doc);
        return writer;
    }

    private void Crash(Org.Apache.Lucene.Index.IndexWriter writer)
    {
        MockDirectoryWrapper dir = (MockDirectoryWrapper)(writer.GetDirectory());
        ConcurrentMergeScheduler cms = (ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler());
        cms.Sync();
        dir.Crash();
        cms.Sync();
        dir.ClearCrash();
    }

    public virtual void TestCrashWhileIndexing()
    {
        // This test relies on being able to open a reader before any commit
        // happened, so we must create an initial commit just to allow that, but
        // before any documents were added.
        Org.Apache.Lucene.Index.IndexWriter writer = InitIndex(Random(), true);
        MockDirectoryWrapper dir = (MockDirectoryWrapper)(writer.GetDirectory());
        // We create leftover files because merging could be
        // running when we crash:
        dir.SetAssertNoUnrefencedFilesOnClose(false);
        Crash(writer);
        IndexReader reader = DirectoryReader.Open(dir);
        AssertTrue(reader.NumDocs() < 157);
        reader.Dispose();
        // Make a new dir, copying from the crashed dir, and
        // open IW on it, to confirm IW "recovers" after a
        // crash:
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory(dir);
        dir.Dispose();
        new RandomIndexWriter(Random(), dir2).Dispose();
        dir2.Dispose();
    }

    public virtual void TestWriterAfterCrash()
    {
        // This test relies on being able to open a reader before any commit
        // happened, so we must create an initial commit just to allow that, but
        // before any documents were added.
        if (VERBOSE)
        {
            System.@out.Println("TEST: initIndex");
        }

        Org.Apache.Lucene.Index.IndexWriter writer = InitIndex(Random(), true);
        if (VERBOSE)
        {
            System.@out.Println("TEST: done initIndex");
        }

        MockDirectoryWrapper dir = (MockDirectoryWrapper)(writer.GetDirectory());
        // We create leftover files because merging could be
        // running / store files could be open when we crash:
        dir.SetAssertNoUnrefencedFilesOnClose(false);
        if (VERBOSE)
        {
            System.@out.Println("TEST: now crash");
        }

        Crash(writer);
        writer = InitIndex(Random(), dir, false, true);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertTrue(reader.NumDocs() < 314);
        reader.Dispose();
        // Make a new dir, copying from the crashed dir, and
        // open IW on it, to confirm IW "recovers" after a
        // crash:
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory(dir);
        dir.Dispose();
        new RandomIndexWriter(Random(), dir2).Dispose();
        dir2.Dispose();
    }

    public virtual void TestCrashAfterReopen()
    {
        Org.Apache.Lucene.Index.IndexWriter writer = InitIndex(Random(), false);
        MockDirectoryWrapper dir = (MockDirectoryWrapper)(writer.GetDirectory());
        // We create leftover files because merging could be
        // running when we crash:
        dir.SetAssertNoUnrefencedFilesOnClose(false);
        writer.Dispose();
        writer = InitIndex(Random(), dir, false, true);
        AssertEquals(314, writer.GetDocStats().maxDoc);
        Crash(writer);
        IndexReader reader = DirectoryReader.Open(dir);
        AssertTrue(reader.NumDocs() >= 157);
        reader.Dispose();
        // Make a new dir, copying from the crashed dir, and
        // open IW on it, to confirm IW "recovers" after a
        // crash:
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory(dir);
        dir.Dispose();
        new RandomIndexWriter(Random(), dir2).Dispose();
        dir2.Dispose();
    }

    public virtual void TestCrashAfterClose()
    {
        Org.Apache.Lucene.Index.IndexWriter writer = InitIndex(Random(), false);
        MockDirectoryWrapper dir = (MockDirectoryWrapper)(writer.GetDirectory());
        writer.Dispose();
        dir.Crash();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(157, reader.NumDocs());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestCrashAfterCloseNoWait()
    {
        Random random = Random();
        MockDirectoryWrapper dir = NewMockDirectory(random, NoLockFactory.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = InitIndex(random, dir, false, false);
        try
        {
            writer.Commit();
        }
        finally
        {
            writer.Dispose();
        }

        dir.Crash();
        /*
         String[] l = dir.list();
         DummyArrays.sort(l);
         for(int i=0;i<l.length;i++)
         System.out.println("file " + i + " = " + l[i] + " " + dir.fileLength(l[i]) + " bytes");
         */
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(157, reader.NumDocs());
        reader.Dispose();
        dir.Dispose();
    }
}