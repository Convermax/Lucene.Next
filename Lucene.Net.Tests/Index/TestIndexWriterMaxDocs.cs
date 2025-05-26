using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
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
[SuppressCodecs("SimpleText", "Direct")]
[TimeoutSuite(millis: 24 * TimeUnits.HOUR)]
public class TestIndexWriterMaxDocs : LuceneTestCase
{
    // The two hour time was achieved on a Linux 3.13 system with these specs:
    // 3-core AMD at 2.5Ghz, 12 GB RAM, 5GB test heap, 2 test JVMs, 2TB SATA.
    [Monster("takes over two hours")]
    public virtual void TestExactlyAtTrueLimit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("2BDocs3"));
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("field", "text", Field.Store.NO));
        for (int i = 0; i < IndexWriter.MAX_DOCS; i++)
        {
            iw.AddDocument(doc); /*
      if (i%1000000 == 0) {
        System.out.println((i/1000000) + " M docs...");
      }
      */
        }

        iw.Commit();
        // First unoptimized, then optimized:
        for (int i = 0; i < 2; i++)
        {
            Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
            AssertEquals(IndexWriter.MAX_DOCS, ir.MaxDoc());
            AssertEquals(IndexWriter.MAX_DOCS, ir.NumDocs());
            IndexSearcher searcher = new IndexSearcher(ir);
            TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(10, null, int.MaxValue, true);
            TopDocs hits = searcher.Search(new TermQuery(new Term("field", "text")), collectorManager);
            AssertEquals(IndexWriter.MAX_DOCS, hits.totalHits.Value());
            // Sort by docID reversed:
            hits = searcher.Search(new TermQuery(new Term("field", "text")), 10, new Sort(new SortField(null, SortField.Type.DOC, true)));
            AssertEquals(IndexWriter.MAX_DOCS, hits.totalHits.Value());
            AssertEquals(10, hits.scoreDocs.Length);
            AssertEquals(IndexWriter.MAX_DOCS - 1, hits.scoreDocs[0].doc);
            ir.Dispose();
            iw.ForceMerge(1);
        }

        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestAddDocument()
    {
        SetIndexWriterMaxDocs(10);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            for (int i = 0; i < 10; i++)
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }

            // 11th document should fail:
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    public virtual void TestAddDocuments()
    {
        SetIndexWriterMaxDocs(10);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            for (int i = 0; i < 10; i++)
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }

            // 11th document should fail:
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocuments(Collections.SingletonList(new Org.Apache.Lucene.Document.Document()));
            }));
            w.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    public virtual void TestUpdateDocument()
    {
        SetIndexWriterMaxDocs(10);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            for (int i = 0; i < 10; i++)
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }

            // 11th document should fail:
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.UpdateDocument(new Term("field", "foo"), new Org.Apache.Lucene.Document.Document());
            }));
            w.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    public virtual void TestUpdateDocuments()
    {
        SetIndexWriterMaxDocs(10);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            for (int i = 0; i < 10; i++)
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }

            // 11th document should fail:
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.UpdateDocuments(new Term("field", "foo"), Collections.SingletonList(new Org.Apache.Lucene.Document.Document()));
            }));
            w.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    public virtual void TestReclaimedDeletes()
    {
        SetIndexWriterMaxDocs(10);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            for (int i = 0; i < 10; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewStringField("id", "" + i, Field.Store.NO));
                w.AddDocument(doc);
            }

            // Delete 5 of them:
            for (int i = 0; i < 5; i++)
            {
                w.DeleteDocuments(new Term("id", "" + i));
            }

            w.ForceMerge(1);
            AssertEquals(5, w.GetDocStats().maxDoc);
            // Add 5 more docs
            for (int i = 0; i < 5; i++)
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }

            // 11th document should fail:
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    // Tests that 100% deleted segments (which IW "specializes" by dropping entirely) are not
    // mis-counted
    public virtual void TestReclaimedDeletesWholeSegments()
    {
        SetIndexWriterMaxDocs(10);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
            iwc.SetMergePolicy(NoMergePolicy.INSTANCE);
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
            for (int i = 0; i < 10; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewStringField("id", "" + i, Field.Store.NO));
                w.AddDocument(doc);
                if (i % 2 == 0)
                {
                    // Make a new segment every 2 docs:
                    w.Commit();
                }
            }

            // Delete 5 of them:
            for (int i = 0; i < 5; i++)
            {
                w.DeleteDocuments(new Term("id", "" + i));
            }

            w.ForceMerge(1);
            AssertEquals(5, w.GetDocStats().maxDoc);
            // Add 5 more docs
            for (int i = 0; i < 5; i++)
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }

            // 11th document should fail:
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    public virtual void TestAddIndexes()
    {
        SetIndexWriterMaxDocs(10);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            for (int i = 0; i < 10; i++)
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }

            w.Dispose();
            Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            w2.AddDocument(new Org.Apache.Lucene.Document.Document());
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w2.AddIndexes(new Org.Apache.Lucene.Store.Directory[] { dir });
            }));
            AssertEquals(1, w2.GetDocStats().maxDoc);
            Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                TestUtil.AddIndexesSlowly(w2, ir);
            }));
            w2.Dispose();
            ir.Dispose();
            dir.Dispose();
            dir2.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    // Make sure MultiReader lets you search exactly the limit number of docs:
    public virtual void TestMultiReaderExactLimit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        for (int i = 0; i < 100000; i++)
        {
            w.AddDocument(doc);
        }

        w.Dispose();
        int remainder = IndexWriter.MAX_DOCS % 100000;
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        w = new Org.Apache.Lucene.Index.IndexWriter(dir2, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        for (int i = 0; i < remainder; i++)
        {
            w.AddDocument(doc);
        }

        w.Dispose();
        int copies = IndexWriter.MAX_DOCS / 100000;
        Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.DirectoryReader ir2 = DirectoryReader.Open(dir2);
        IndexReader[] subReaders = new IndexReader[copies + 1];
        DummyArrays.Fill(subReaders, ir);
        subReaders[subReaders.Length - 1] = ir2;
        MultiReader mr = new MultiReader(subReaders);
        AssertEquals(IndexWriter.MAX_DOCS, mr.MaxDoc());
        AssertEquals(IndexWriter.MAX_DOCS, mr.NumDocs());
        ir.Dispose();
        ir2.Dispose();
        dir.Dispose();
        dir2.Dispose();
    }

    // Make sure MultiReader is upset if you exceed the limit
    public virtual void TestMultiReaderBeyondLimit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        for (int i = 0; i < 100000; i++)
        {
            w.AddDocument(doc);
        }

        w.Dispose();
        int remainder = IndexWriter.MAX_DOCS % 100000;
        // One too many:
        remainder++;
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        w = new Org.Apache.Lucene.Index.IndexWriter(dir2, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        for (int i = 0; i < remainder; i++)
        {
            w.AddDocument(doc);
        }

        w.Dispose();
        int copies = IndexWriter.MAX_DOCS / 100000;
        Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.DirectoryReader ir2 = DirectoryReader.Open(dir2);
        IndexReader[] subReaders = new IndexReader[copies + 1];
        DummyArrays.Fill(subReaders, ir);
        subReaders[subReaders.Length - 1] = ir2;
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new MultiReader(subReaders);
        }));
        ir.Dispose();
        ir2.Dispose();
        dir.Dispose();
        dir2.Dispose();
    }

    /// <summary>
    /// LUCENE-6299: Test if addindexes(Dir[]) prevents exceeding max docs.
    /// </summary>
     // TODO: can we use the setter to lower the amount of docs to be written here?
    public virtual void TestAddTooManyIndexesDir()
    {
        // we cheat and add the same one over again... IW wants a write lock on each
        Org.Apache.Lucene.Store.Directory dir = NewDirectory(Random(), NoLockFactory.INSTANCE);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        for (int i = 0; i < 100000; i++)
        {
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Commit();
        w.Dispose();
        // wrap this with disk full, so test fails faster and doesn't fill up real disks.
        MockDirectoryWrapper dir2 = NewMockDirectory();
        w = new Org.Apache.Lucene.Index.IndexWriter(dir2, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        // don't confuse checkindex
        w.Commit();
        // 64KB
        dir2.SetMaxSizeInBytes(dir2.SizeInBytes() + 65536);
        Org.Apache.Lucene.Store.Directory[] dirs = new Org.Apache.Lucene.Store.Directory[1 + (IndexWriter.MAX_DOCS / 100000)];
        for (int i = 0; i < dirs.Length; i++)
        {
            // bypass iw check for duplicate dirs
            dirs[i] = new FilterDirectory(dir);
        }

        try
        {
            w.AddIndexes(dirs);
            Fail("didn't get expected exception");
        }
        catch (ArgumentException expected)
        {
        }
        catch (System.IO.IOException fakeDiskFull)
        {
            Exception e;
            if (fakeDiskFull.GetMessage() != null && fakeDiskFull.GetMessage().StartsWith("fake disk full"))
            {
                e = new Exception("test failed: IW checks aren't working and we are executing addIndexes");
                e.AddSuppressed(fakeDiskFull);
            }
            else
            {
                e = fakeDiskFull;
            }

            throw e;
        }

        w.Dispose();
        dir.Dispose();
        dir2.Dispose();
    }

    /// <summary>
    /// LUCENE-6299: Test if addindexes(CodecReader[]) prevents exceeding max docs.
    /// </summary>
    public virtual void TestAddTooManyIndexesCodecReader()
    {
        // we cheat and add the same one over again... IW wants a write lock on each
        Org.Apache.Lucene.Store.Directory dir = NewDirectory(Random(), NoLockFactory.INSTANCE);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        for (int i = 0; i < 100000; i++)
        {
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Commit();
        w.Dispose();
        // wrap this with disk full, so test fails faster and doesn't fill up real disks.
        MockDirectoryWrapper dir2 = NewMockDirectory();
        w = new Org.Apache.Lucene.Index.IndexWriter(dir2, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        // don't confuse checkindex
        w.Commit();
        // 64KB
        dir2.SetMaxSizeInBytes(dir2.SizeInBytes() + 65536);
        IndexReader r = DirectoryReader.Open(dir);
        CodecReader segReader = (CodecReader)(r.Leaves()[0].Reader());
        CodecReader[] readers = new CodecReader[1 + (IndexWriter.MAX_DOCS / 100000)];
        for (int i = 0; i < readers.Length; i++)
        {
            readers[i] = segReader;
        }

        try
        {
            w.AddIndexes(readers);
            Fail("didn't get expected exception");
        }
        catch (ArgumentException expected)
        {
        }
        catch (System.IO.IOException fakeDiskFull)
        {
            Exception e;
            if (fakeDiskFull.GetMessage() != null && fakeDiskFull.GetMessage().StartsWith("fake disk full"))
            {
                e = new Exception("test failed: IW checks aren't working and we are executing addIndexes");
                e.AddSuppressed(fakeDiskFull);
            }
            else
            {
                e = fakeDiskFull;
            }

            throw e;
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
        dir2.Dispose();
    }

    public virtual void TestTooLargeMaxDocs()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            IndexWriter.SetMaxDocs(int.MaxValue);
        }));
    }

    // LUCENE-6299
    public virtual void TestDeleteAll()
    {
        SetIndexWriterMaxDocs(1);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w.DeleteAll();
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    // LUCENE-6299
    public virtual void TestDeleteAllAfterFlush()
    {
        SetIndexWriterMaxDocs(2);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            DirectoryReader.Open(w).Dispose();
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w.DeleteAll();
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    // LUCENE-6299
    public virtual void TestDeleteAllAfterCommit()
    {
        SetIndexWriterMaxDocs(2);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            w.Commit();
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w.DeleteAll();
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    // LUCENE-6299
    public virtual void TestDeleteAllMultipleThreads()
    {
        int limit = TestUtil.NextInt(Random(), 2, 10);
        SetIndexWriterMaxDocs(limit);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            CountDownLatch startingGun = new CountDownLatch(1);
            ThreadWrapper[] threads = new ThreadWrapper[limit];
            for (int i = 0; i < limit; i++)
            {
                threads[i] = new AnonymousThreadWrapper(startingGun, w);
                threads[i].Start();
            }

            startingGun.CountDown();
            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }

            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w.DeleteAll();
            for (int i = 0; i < limit; i++)
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }

            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                startingGun.Await();
                w.AddDocument(new Org.Apache.Lucene.Document.Document());
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly Org.Apache.Lucene.Index.IndexWriter w;
        public AnonymousThreadWrapper(CountDownLatch startingGun, Org.Apache.Lucene.Index.IndexWriter w)
        {
            this.startingGun = startingGun;
            this.w = w;
        }
    }

    // LUCENE-6299
    public virtual void TestDeleteAllAfterClose()
    {
        SetIndexWriterMaxDocs(2);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            w.Dispose();
            Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            w2.AddDocument(new Org.Apache.Lucene.Document.Document());
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w2.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w2.DeleteAll();
            w2.AddDocument(new Org.Apache.Lucene.Document.Document());
            w2.AddDocument(new Org.Apache.Lucene.Document.Document());
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w2.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w2.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    // LUCENE-6299
    public virtual void TestAcrossTwoIndexWriters()
    {
        SetIndexWriterMaxDocs(1);
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            w.Dispose();
            Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w2.AddDocument(new Org.Apache.Lucene.Document.Document());
            }));
            w2.Dispose();
            dir.Dispose();
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }
    }

    // LUCENE-6299
    public virtual void TestCorruptIndexExceptionTooLarge()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Dispose();
        SetIndexWriterMaxDocs(1);
        try
        {
            ExpectThrows(typeof(Org.Apache.Lucene.Index.CorruptIndexException), (() =>
            {
                DirectoryReader.Open(dir);
            }));
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }

        dir.Dispose();
    }

    // LUCENE-6299
    public virtual void TestCorruptIndexExceptionTooLargeWriter()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Dispose();
        SetIndexWriterMaxDocs(1);
        try
        {
            ExpectThrows(typeof(Org.Apache.Lucene.Index.CorruptIndexException), (() =>
            {
                new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            }));
        }
        finally
        {
            RestoreIndexWriterMaxDocs();
        }

        dir.Dispose();
    }
}