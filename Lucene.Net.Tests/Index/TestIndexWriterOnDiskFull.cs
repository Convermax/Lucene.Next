using Lucene.Codecs;
using Lucene.Document;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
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

namespace Lucene.Index;
public class TestIndexWriterOnDiskFull : LuceneTestCase
{
    /*
     * Make sure IndexWriter cleans up on hitting a disk
     * full exception in addDocument.
     * TODO: how to do this on windows with FSDirectory?
     */
    public virtual void TestAddDocumentOnDiskFull()
    {
        for (int pass = 0; pass < 2; pass++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: pass=" + pass);
            }

            bool doAbort = pass == 1;
            long diskFree = TestUtil.NextInt(Random(), 100, 300);
            bool indexExists = false;
            while (true)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: cycle: diskFree=" + diskFree);
                }

                MockDirectoryWrapper dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
                dir.SetMaxSizeInBytes(diskFree);
                Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
                MergeScheduler ms = writer.GetConfig().GetMergeScheduler();
                if (ms is ConcurrentMergeScheduler)
                {
                    // This test intentionally produces exceptions
                    // in the threads that CMS launches; we don't
                    // want to pollute test output with these.
                    ((ConcurrentMergeScheduler)(ms)).SetSuppressExceptions();
                }

                bool hitError = false;
                try
                {
                    for (int i = 0; i < 200; i++)
                    {
                        AddDoc(writer);
                    }

                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: done adding docs; now commit");
                    }

                    try
                    {
                        // when calling commit(), if the writer is asynchronously closed
                        // by a fatal tragedy (e.g. from disk-full-on-merge with CMS),
                        // then we may receive either AlreadyClosedException OR IllegalStateException,
                        // depending on when it happens.
                        writer.Commit();
                        indexExists = true;
                    }
                    catch (System.IO.IOException e)
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("TEST: exception on commit");
                            e.PrintStackTrace(DummySystem.@out);
                        }

                        hitError = true;
                    }
                    catch (InvalidOperationException e)
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("TEST: exception on commit");
                            e.PrintStackTrace(DummySystem.@out);
                        }

                        hitError = true;
                    }
                }
                catch (System.IO.IOException e)
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: exception on addDoc");
                        e.PrintStackTrace(DummySystem.@out);
                    }

                    hitError = true;
                }

                if (hitError)
                {
                    if (doAbort)
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("TEST: now rollback");
                        }

                        writer.Rollback();
                    }
                    else
                    {
                        try
                        {
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println("TEST: now close");
                            }

                            writer.Dispose();
                        }
                        catch (System.IO.IOException e)
                        {
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println("TEST: exception on close; retry w/ no disk space limit");
                                e.PrintStackTrace(DummySystem.@out);
                            }

                            dir.SetMaxSizeInBytes(0);
                            try
                            {
                                writer.Dispose();
                            }
                            catch (ObjectDisposedException _)
                            {
                            }
                        }
                        catch (InvalidOperationException e)
                        {
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println("TEST: exception on close; retry w/ no disk space limit");
                                e.PrintStackTrace(DummySystem.@out);
                            }

                            dir.SetMaxSizeInBytes(0);
                            try
                            {
                                writer.Dispose();
                            }
                            catch (ObjectDisposedException _)
                            {
                            }
                        }
                    }

                    if (indexExists)
                    {
                        // Make sure reader can open the index:
                        DirectoryReader.Open(dir).Dispose();
                    }

                    dir.Dispose();
                    diskFree += TEST_NIGHTLY ? TestUtil.NextInt(Random(), 400, 600) : TestUtil.NextInt(Random(), 3000, 5000);
                }
                else
                {
                    // _TestUtil.syncConcurrentMerges(writer);
                    dir.SetMaxSizeInBytes(0);
                    writer.Dispose();
                    dir.Dispose();
                    break;
                }
            }
        }
    }

    // TODO: make @Nightly variant that provokes more disk
    // fulls
    // TODO: have test fail if on any given top
    // iter there was not a single IOE hit
    /*
     Test: make sure when we run out of disk space or hit
     random IOExceptions in any of the addIndexes(*) calls
     that 1) index is not corrupt (searcher can open/search
     it) and 2) transactional semantics are followed:
     either all or none of the incoming documents were in
     fact added.
     */
    public virtual void TestAddIndexOnDiskFull()
    {
        int START_COUNT = 57;
        int NUM_DIR = TEST_NIGHTLY ? 50 : 5;
        int END_COUNT = START_COUNT + NUM_DIR * (TEST_NIGHTLY ? 25 : 5);
        // Build up a bunch of dirs that have indexes which we
        // will then merge together by calling addIndexes(*):
        Lucene.Store.Directory[] dirs = new Lucene.Store.Directory[NUM_DIR];
        long inputDiskUsage = 0;
        for (int i = 0; i < NUM_DIR; i++)
        {
            dirs[i] = NewDirectory();
            Lucene.Index.IndexWriter subwriter = new Lucene.Index.IndexWriter(dirs[i], NewIndexWriterConfig(new MockAnalyzer(Random())));
            for (int j = 0; j < 25; j++)
            {
                AddDocWithIndex(subwriter, 25 * i + j);
            }

            subwriter.Dispose();
            string[] subfiles = dirs[i].ListAll();
            for (int j = 0; j < subfiles.Length; j++)
            {
                inputDiskUsage += dirs[i].FileLength(subfiles[j]);
            }
        }

        // Now, build a starting index that has START_COUNT docs.  We
        // will then try to addIndexes into a copy of this:
        MockDirectoryWrapper startDir = NewMockDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(startDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int j = 0; j < START_COUNT; j++)
        {
            AddDocWithIndex(writer, j);
        }

        writer.Dispose();
        // Make sure starting index seems to be working properly:
        Term searchTerm = new Term("content", "aaa");
        IndexReader reader = DirectoryReader.Open(startDir);
        AssertEquals("first docFreq", 57, reader.DocFreq(searchTerm));
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
        AssertEquals("first number of hits", 57, hits.Length);
        reader.Dispose();
        // Iterate with larger and larger amounts of free
        // disk space.  With little free disk space,
        // addIndexes will certainly run out of space &
        // fail.  Verify that when this happens, index is
        // not corrupt and index in fact has added no
        // documents.  Then, we increase disk space by 2000
        // bytes each iteration.  At some point there is
        // enough free disk space and addIndexes should
        // succeed and index should show all documents were
        // added.
        // String[] files = startDir.listAll();
        long diskUsage = startDir.SizeInBytes();
        long startDiskUsage = 0;
        string[] files = startDir.ListAll();
        for (int i = 0; i < files.Length; i++)
        {
            startDiskUsage += startDir.FileLength(files[i]);
        }

        for (int iter = 0; iter < 3; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: iter=" + iter);
            }

            // Start with 100 bytes more than we are currently using:
            long diskFree = diskUsage + TestUtil.NextInt(Random(), 50, 200);
            int method = iter;
            bool success = false;
            bool done = false;
            string methodName;
            if (0 == method)
            {
                methodName = "addIndexes(Directory[]) + forceMerge(1)";
            }
            else if (1 == method)
            {
                methodName = "addIndexes(IndexReader[])";
            }
            else
            {
                methodName = "addIndexes(Directory[])";
            }

            while (!done)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: cycle...");
                }

                // Make a new dir that will enforce disk usage:
                MockDirectoryWrapper dir = new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(startDir));
                Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMergePolicy(NewLogMergePolicy());
                iwc.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
                writer = new Lucene.Index.IndexWriter(dir, iwc);
                Exception err = null;
                for (int x = 0; x < 2; x++)
                {
                    MergeScheduler ms = writer.GetConfig().GetMergeScheduler();
                    if (ms is ConcurrentMergeScheduler)
                    {
                        // This test intentionally produces exceptions
                        // in the threads that CMS launches; we don't
                        // want to pollute test output with these.
                        if (0 == x)
                        {
                            ((ConcurrentMergeScheduler)(ms)).SetSuppressExceptions();
                        }
                        else
                        {
                            ((ConcurrentMergeScheduler)(ms)).ClearSuppressExceptions();
                        }
                    }

                    double rate = 0.05;
                    double diskRatio = ((double)(diskFree)) / diskUsage;
                    long thisDiskFree;
                    string testName = null;
                    if (0 == x)
                    {
                        dir.SetRandomIOExceptionRateOnOpen(Random().NextDouble() * 0.01);
                        thisDiskFree = diskFree;
                        if (diskRatio >= 2.0)
                        {
                            rate /= 2;
                        }

                        if (diskRatio >= 4.0)
                        {
                            rate /= 2;
                        }

                        if (diskRatio >= 6.0)
                        {
                            rate = 0.0;
                        }

                        if (VERBOSE)
                        {
                            testName = "disk full test " + methodName + " with disk full at " + diskFree + " bytes";
                        }
                    }
                    else
                    {
                        dir.SetRandomIOExceptionRateOnOpen(0.0);
                        thisDiskFree = 0;
                        rate = 0.0;
                        if (VERBOSE)
                        {
                            testName = "disk full test " + methodName + " with unlimited disk space";
                        }
                    }

                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("\ncycle: " + testName);
                    }

                    dir.SetTrackDiskUsage(true);
                    dir.SetMaxSizeInBytes(thisDiskFree);
                    dir.SetRandomIOExceptionRate(rate);
                    try
                    {
                        if (0 == method)
                        {
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println("TEST: now addIndexes count=" + dirs.Length);
                            }

                            writer.AddIndexes(dirs);
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println("TEST: now forceMerge");
                            }

                            writer.ForceMerge(1);
                        }
                        else if (1 == method)
                        {
                            Lucene.Index.DirectoryReader[] readers = new Lucene.Index.DirectoryReader[dirs.Length];
                            for (int i = 0; i < dirs.Length; i++)
                            {
                                readers[i] = DirectoryReader.Open(dirs[i]);
                            }

                            try
                            {
                                TestUtil.AddIndexesSlowly(writer, readers);
                            }
                            finally
                            {
                                for (int i = 0; i < dirs.Length; i++)
                                {
                                    readers[i].Dispose();
                                }
                            }
                        }
                        else
                        {
                            writer.AddIndexes(dirs);
                        }

                        success = true;
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  success!");
                        }

                        if (0 == x)
                        {
                            done = true;
                        }
                    }
                    catch (InvalidOperationException e)
                    {
                        success = false;
                        err = e;
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  hit Exception: " + e);
                            e.PrintStackTrace(DummySystem.@out);
                        }

                        if (1 == x && (e is MergePolicy.MergeException == false))
                        {
                            e.PrintStackTrace(DummySystem.@out);
                            Fail(methodName + " hit IOException after disk space was freed up");
                        }
                    }
                    catch (System.IO.IOException e)
                    {
                        success = false;
                        err = e;
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  hit Exception: " + e);
                            e.PrintStackTrace(DummySystem.@out);
                        }

                        if (1 == x && (e is MergePolicy.MergeException == false))
                        {
                            e.PrintStackTrace(DummySystem.@out);
                            Fail(methodName + " hit IOException after disk space was freed up");
                        }
                    }
                    catch (MergePolicy.MergeException e)
                    {
                        success = false;
                        err = e;
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  hit Exception: " + e);
                            e.PrintStackTrace(DummySystem.@out);
                        }

                        if (1 == x && (e is MergePolicy.MergeException == false))
                        {
                            e.PrintStackTrace(DummySystem.@out);
                            Fail(methodName + " hit IOException after disk space was freed up");
                        }
                    }

                    if (x == 1)
                    {
                        // Make sure all threads from ConcurrentMergeScheduler are done
                        TestUtil.SyncConcurrentMerges(writer);
                    }
                    else
                    {
                        dir.SetRandomIOExceptionRateOnOpen(0.0);
                        writer.Rollback();
                        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMergePolicy(NewLogMergePolicy()));
                        writer.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
                    }

                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  now test readers");
                    }

                    // Finally, verify index is not corrupt, and, if
                    // we succeeded, we see all docs added, and if we
                    // failed, we see either all docs or no docs added
                    // (transactional semantics):
                    dir.SetRandomIOExceptionRateOnOpen(0.0);
                    try
                    {
                        reader = DirectoryReader.Open(dir);
                    }
                    catch (System.IO.IOException e)
                    {
                        e.PrintStackTrace(DummySystem.@out);
                        Fail(testName + ": exception when creating IndexReader: " + e);
                    }

                    int result = reader.DocFreq(searchTerm);
                    if (success)
                    {
                        if (result != START_COUNT)
                        {
                            Fail(testName + ": method did not throw exception but docFreq('aaa') is " + result + " instead of expected " + START_COUNT);
                        }
                    }
                    else
                    {
                        // On hitting exception we still may have added
                        // all docs:
                        if (result != START_COUNT && result != END_COUNT)
                        {
                            err.PrintStackTrace(DummySystem.@out);
                            Fail(testName + ": method did throw exception but docFreq('aaa') is " + result + " instead of expected " + START_COUNT + " or " + END_COUNT);
                        }
                    }

                    searcher = NewSearcher(reader);
                    try
                    {
                        hits = searcher.Search(new TermQuery(searchTerm), END_COUNT).scoreDocs;
                    }
                    catch (System.IO.IOException e)
                    {
                        e.PrintStackTrace(DummySystem.@out);
                        Fail(testName + ": exception when searching: " + e);
                    }

                    int result2 = hits.Length;
                    if (success)
                    {
                        if (result2 != result)
                        {
                            Fail(testName + ": method did not throw exception but hits.length for search on term 'aaa' is " + result2 + " instead of expected " + result);
                        }
                    }
                    else
                    {
                        // On hitting exception we still may have added
                        // all docs:
                        if (result2 != result)
                        {
                            err.PrintStackTrace(DummySystem.@out);
                            Fail(testName + ": method did throw exception but hits.length for search on term 'aaa' is " + result2 + " instead of expected " + result);
                        }
                    }

                    reader.Dispose();
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  count is " + result);
                    }

                    if (done || result == END_COUNT)
                    {
                        break;
                    }
                }

                if (VERBOSE)
                {
                    DummySystem.@out.Println("  start disk = " + startDiskUsage + "; input disk = " + inputDiskUsage + "; max used = " + dir.GetMaxUsedSizeInBytes());
                }

                if (done)
                {
                    // Javadocs state that temp free Directory space
                    // required is at most 2X total input size of
                    // indices so let's make sure:
                    AssertTrue("max free Directory space required exceeded 1X the total input index sizes during " + methodName + ": max temp usage = " + (dir.GetMaxUsedSizeInBytes() - startDiskUsage) + " bytes vs limit=" + (2 * (startDiskUsage + inputDiskUsage)) + "; starting disk usage = " + startDiskUsage + " bytes; " + "input index disk usage = " + inputDiskUsage + " bytes", (dir.GetMaxUsedSizeInBytes() - startDiskUsage) < 2 * (startDiskUsage + inputDiskUsage));
                }

                // Make sure we don't hit disk full during close below:
                dir.SetMaxSizeInBytes(0);
                dir.SetRandomIOExceptionRate(0.0);
                dir.SetRandomIOExceptionRateOnOpen(0.0);
                writer.Dispose();
                dir.Dispose();
                // Try again with more free space:
                diskFree += TEST_NIGHTLY ? TestUtil.NextInt(Random(), 4000, 8000) : TestUtil.NextInt(Random(), 40000, 80000);
            }
        }

        startDir.Dispose();
        foreach (Lucene.Store.Directory dir in dirs)
            dir.Dispose();
    }

    private class FailTwiceDuringMerge : MockDirectoryWrapper.Failure
    {
        public bool didFail1;
        public bool didFail2;
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (!doFail)
            {
                return;
            }

            if (CallStackContains(typeof(SegmentMerger), "mergeTerms") && !didFail1)
            {
                didFail1 = true;
                throw new System.IO.IOException("fake disk full during mergeTerms");
            }

            if (CallStackContains(typeof(LiveDocsFormat), "writeLiveDocs") && !didFail2)
            {
                didFail2 = true;
                throw new System.IO.IOException("fake disk full while writing LiveDocs");
            }
        }
    }

    // LUCENE-2593
    public virtual void TestCorruptionAfterDiskFullDuringMerge()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        // IndexWriter w = new IndexWriter(dir, newIndexWriterConfig(new
        // MockAnalyzer(random)).setReaderPooling(true));
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.SetMergeFactor(2);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new SerialMergeScheduler()).SetReaderPooling(true).SetMergePolicy(new AnonymousFilterMergePolicy(mp)));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("f", "doctor who", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        w.DeleteDocuments(new Term("f", "who"));
        w.AddDocument(doc);
        // disk fills up!
        FailTwiceDuringMerge ftdm = new FailTwiceDuringMerge();
        ftdm.SetDoFail();
        dir.FailOn(ftdm);
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            w.Commit();
        }));
        AssertTrue(ftdm.didFail1 || ftdm.didFail2);
        TestUtil.CheckIndex(dir);
        ftdm.ClearDoFail();
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            w.AddDocument(doc);
        }));
        dir.Dispose();
    }

    private sealed class AnonymousFilterMergePolicy : FilterMergePolicy
    {
        public AnonymousFilterMergePolicy(MergePolicy @in) : base(@in)
        {
        }

        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            // we can do this because we add/delete/add (and dont merge to "nothing")
            return true;
        }
    }

    // LUCENE-1130: make sure immediate disk full on creating
    // an IndexWriter (hit during DWPT#updateDocuments()) is
    // OK:
    public virtual void TestImmediateDiskFull()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergeScheduler(new ConcurrentMergeScheduler()).SetCommitOnClose(false));
        // empty commit, to not create confusing situation with first commit
        writer.Commit();
        dir.SetMaxSizeInBytes(Math.Max(1, dir.SizeInBytes()));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        doc.Add(NewField("field", "aaa bbb ccc ddd eee fff ggg hhh iii jjj", customType));
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            writer.AddDocument(doc);
        }));
        AssertTrue(writer.IsDeleterClosed());
        AssertTrue(writer.IsClosed());
        dir.Dispose();
    }

    // TODO: these are also in TestIndexWriter... add a simple doc-writing method
    // like this to LuceneTestCase?
    private void AddDoc(Lucene.Index.IndexWriter writer)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        doc.Add(new NumericDocValuesField("numericdv", 1));
        doc.Add(new IntPoint("point", 1));
        doc.Add(new IntPoint("point2d", 1, 1));
        writer.AddDocument(doc);
    }

    private void AddDocWithIndex(Lucene.Index.IndexWriter writer, int index)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa " + index, Field.Store.NO));
        doc.Add(NewTextField("id", "" + index, Field.Store.NO));
        doc.Add(new NumericDocValuesField("numericdv", 1));
        doc.Add(new IntPoint("point", 1));
        doc.Add(new IntPoint("point2d", 1, 1));
        writer.AddDocument(doc);
    }
}