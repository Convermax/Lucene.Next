using Lucene.Documents;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestCrash : LuceneTestCase
{
    private IndexWriter InitIndex(Random random, bool initialCommit)
    {
        return InitIndex(random, NewMockDirectory(random, NoLockFactory.Instance), initialCommit, true);
    }

    private IndexWriter InitIndex(Random random, MockDirectoryWrapper dir, bool initialCommit, bool commitOnClose)
    {
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(random));
        iwc.MaxBufferedDocs = 10;
        iwc.MergeScheduler = new ConcurrentMergeScheduler();
        iwc.CommitOnClose = commitOnClose;
        IndexWriter writer = new IndexWriter(dir, iwc);
        ((ConcurrentMergeScheduler)writer.Config.MergeScheduler).SetSuppressExceptions();
        if (initialCommit)
        {
            writer.Commit();
        }

        Document doc = new Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.No));
        doc.Add(NewTextField("id", "0", Field.Store.No));
        for (int i = 0; i < 157; i++)
            writer.AddDocument(doc);
        return writer;
    }

    private void Crash(IndexWriter writer)
    {
        MockDirectoryWrapper dir = (MockDirectoryWrapper)writer.Directory;
        ConcurrentMergeScheduler cms = (ConcurrentMergeScheduler)writer.Config.MergeScheduler;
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
        IndexWriter writer = InitIndex(Random(), true);
        MockDirectoryWrapper dir = (MockDirectoryWrapper)writer.Directory;
        // We create leftover files because merging could be
        // running when we crash:
        dir.SetAssertNoUnrefencedFilesOnClose(false);
        Crash(writer);
        IndexReader reader = DirectoryReader.Open(dir);
        AssertTrue(reader.NumDocs < 157);
        reader.Dispose();
        // Make a new dir, copying from the crashed dir, and
        // open IW on it, to confirm IW "recovers" after a
        // crash:
        Directory dir2 = NewDirectory(dir);
        dir.Dispose();
        new RandomIndexWriter(Random(), dir2).Dispose();
        dir2.Dispose();
    }

    public virtual void TestWriterAfterCrash()
    {
        // This test relies on being able to open a reader before any commit
        // happened, so we must create an initial commit just to allow that, but
        // before any documents were added.
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: initIndex");
        }

        IndexWriter writer = InitIndex(Random(), true);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: done initIndex");
        }

        MockDirectoryWrapper dir = (MockDirectoryWrapper)writer.Directory;
        // We create leftover files because merging could be
        // running / store files could be open when we crash:
        dir.SetAssertNoUnrefencedFilesOnClose(false);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now crash");
        }

        Crash(writer);
        writer = InitIndex(Random(), dir, false, true);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertTrue(reader.NumDocs < 314);
        reader.Dispose();
        // Make a new dir, copying from the crashed dir, and
        // open IW on it, to confirm IW "recovers" after a
        // crash:
        Directory dir2 = NewDirectory(dir);
        dir.Dispose();
        new RandomIndexWriter(Random(), dir2).Dispose();
        dir2.Dispose();
    }

    public virtual void TestCrashAfterReopen()
    {
        IndexWriter writer = InitIndex(Random(), false);
        MockDirectoryWrapper dir = (MockDirectoryWrapper)writer.Directory;
        // We create leftover files because merging could be
        // running when we crash:
        dir.SetAssertNoUnrefencedFilesOnClose(false);
        writer.Dispose();
        writer = InitIndex(Random(), dir, false, true);
        AssertEquals(314, writer.GetDocStats().MaxDoc);
        Crash(writer);
        IndexReader reader = DirectoryReader.Open(dir);
        AssertTrue(reader.NumDocs >= 157);
        reader.Dispose();
        // Make a new dir, copying from the crashed dir, and
        // open IW on it, to confirm IW "recovers" after a
        // crash:
        Directory dir2 = NewDirectory(dir);
        dir.Dispose();
        new RandomIndexWriter(Random(), dir2).Dispose();
        dir2.Dispose();
    }

    public virtual void TestCrashAfterClose()
    {
        IndexWriter writer = InitIndex(Random(), false);
        MockDirectoryWrapper dir = (MockDirectoryWrapper)writer.Directory;
        writer.Dispose();
        dir.Crash();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(157, reader.NumDocs);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestCrashAfterCloseNoWait()
    {
        Random random = Random();
        MockDirectoryWrapper dir = NewMockDirectory(random, NoLockFactory.Instance);
        IndexWriter writer = InitIndex(random, dir, false, false);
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
         Arrays.sort(l);
         for(int i=0;i<l.length;i++)
         System.out.println("file " + i + " = " + l[i] + " " + dir.fileLength(l[i]) + " bytes");
         */
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(157, reader.NumDocs);
        reader.Dispose();
        dir.Dispose();
    }
}
