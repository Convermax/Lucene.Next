using Lucene.Document;
using static Lucene.Index.IndexWriterConfig;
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

namespace Lucene.Index;
public class TestIndexWriterMerging : LuceneTestCase
{
    /// <summary>
    /// Tests that index merging (specifically addIndexes(Directory...)) doesn't change the index order
    /// of documents.
    /// </summary>
    public virtual void TestLucene()
    {
        int num = 100;
        Lucene.Store.Directory indexA = NewDirectory();
        Lucene.Store.Directory indexB = NewDirectory();
        FillIndex(Random(), indexA, 0, num);
        bool fail = VerifyIndex(indexA, 0);
        if (fail)
        {
            Fail("Index a is invalid");
        }

        FillIndex(Random(), indexB, num, num);
        fail = VerifyIndex(indexB, num);
        if (fail)
        {
            Fail("Index b is invalid");
        }

        Lucene.Store.Directory merged = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(merged, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(2)));
        writer.AddIndexes(indexA, indexB);
        writer.ForceMerge(1);
        writer.Dispose();
        fail = VerifyIndex(merged, 0);
        AssertFalse("The merged index is invalid", fail);
        indexA.Dispose();
        indexB.Dispose();
        merged.Dispose();
    }

    private bool VerifyIndex(Lucene.Store.Directory directory, int startAt)
    {
        bool fail = false;
        IndexReader reader = DirectoryReader.Open(directory);
        int max = reader.MaxDoc();
        StoredFields storedFields = reader.StoredFields();
        for (int i = 0; i < max; i++)
        {
            Lucene.Document.Document temp = storedFields.Document(i);
            // System.out.println("doc "+i+"="+temp.getField("count").stringValue());
            // compare the index doc number to the value that it should be
            if (!temp.GetField("count").StringValue().Equals((i + startAt) + ""))
            {
                fail = true;
                DummySystem.@out.Println("Document " + (i + startAt) + " is returning document " + temp.GetField("count").StringValue());
            }
        }

        reader.Dispose();
        return fail;
    }

    private void FillIndex(Random random, Lucene.Store.Directory dir, int start, int numDocs)
    {
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(random)).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(2)));
        for (int i = start; i < (start + numDocs); i++)
        {
            Lucene.Document.Document temp = new Lucene.Document.Document();
            temp.Add(NewStringField("count", ("" + i), Field.Store.YES));
            writer.AddDocument(temp);
        }

        writer.Dispose();
    }

    // LUCENE-325: test forceMergeDeletes, when 2 singular merges
    // are required
    public virtual void TestForceMergeDeletes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        Lucene.Document.Document document = new Lucene.Document.Document();
        FieldType customType = new FieldType();
        customType.SetStored(true);
        FieldType customType1 = new FieldType(TextField.TYPE_STORED);
        customType1.SetTokenized(false);
        customType1.SetStoreTermVectors(true);
        customType1.SetStoreTermVectorPositions(true);
        customType1.SetStoreTermVectorOffsets(true);
        Lucene.Document.Field idField = NewStringField("id", "", Field.Store.NO);
        document.Add(idField);
        Lucene.Document.Field storedField = NewField("stored", "stored", customType);
        document.Add(storedField);
        Lucene.Document.Field termVectorField = NewField("termVector", "termVector", customType1);
        document.Add(termVectorField);
        for (int i = 0; i < 10; i++)
        {
            idField.SetStringValue("" + i);
            writer.AddDocument(document);
        }

        writer.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        AssertEquals(10, ir.MaxDoc());
        AssertEquals(10, ir.NumDocs());
        ir.Dispose();
        Lucene.Index.IndexWriterConfig dontMergeConfig = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        writer = new Lucene.Index.IndexWriter(dir, dontMergeConfig);
        writer.DeleteDocuments(new Term("id", "0"));
        writer.DeleteDocuments(new Term("id", "7"));
        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(8, ir.NumDocs());
        ir.Dispose();
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        AssertEquals(8, writer.GetDocStats().numDocs);
        AssertEquals(10, writer.GetDocStats().maxDoc);
        writer.ForceMergeDeletes();
        AssertEquals(8, writer.GetDocStats().numDocs);
        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(8, ir.MaxDoc());
        AssertEquals(8, ir.NumDocs());
        ir.Dispose();
        dir.Dispose();
    }

    // LUCENE-325: test forceMergeDeletes, when many adjacent merges are required
    public virtual void TestForceMergeDeletes2()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NewLogMergePolicy(50)));
        Lucene.Document.Document document = new Lucene.Document.Document();
        FieldType customType = new FieldType();
        customType.SetStored(true);
        FieldType customType1 = new FieldType(TextField.TYPE_NOT_STORED);
        customType1.SetTokenized(false);
        customType1.SetStoreTermVectors(true);
        customType1.SetStoreTermVectorPositions(true);
        customType1.SetStoreTermVectorOffsets(true);
        Lucene.Document.Field storedField = NewField("stored", "stored", customType);
        document.Add(storedField);
        Lucene.Document.Field termVectorField = NewField("termVector", "termVector", customType1);
        document.Add(termVectorField);
        Lucene.Document.Field idField = NewStringField("id", "", Field.Store.NO);
        document.Add(idField);
        for (int i = 0; i < 98; i++)
        {
            idField.SetStringValue("" + i);
            writer.AddDocument(document);
        }

        writer.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        AssertEquals(98, ir.MaxDoc());
        AssertEquals(98, ir.NumDocs());
        ir.Dispose();
        Lucene.Index.IndexWriterConfig dontMergeConfig = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        writer = new Lucene.Index.IndexWriter(dir, dontMergeConfig);
        for (int i = 0; i < 98; i += 2)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(49, ir.NumDocs());
        ir.Dispose();
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(3)));
        AssertEquals(49, writer.GetDocStats().numDocs);
        writer.ForceMergeDeletes();
        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(49, ir.MaxDoc());
        AssertEquals(49, ir.NumDocs());
        ir.Dispose();
        dir.Dispose();
    }

    // LUCENE-325: test forceMergeDeletes without waiting, when
    // many adjacent merges are required
    public virtual void TestForceMergeDeletes3()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NewLogMergePolicy(50)));
        FieldType customType = new FieldType();
        customType.SetStored(true);
        FieldType customType1 = new FieldType(TextField.TYPE_NOT_STORED);
        customType1.SetTokenized(false);
        customType1.SetStoreTermVectors(true);
        customType1.SetStoreTermVectorPositions(true);
        customType1.SetStoreTermVectorOffsets(true);
        Lucene.Document.Document document = new Lucene.Document.Document();
        Lucene.Document.Field storedField = NewField("stored", "stored", customType);
        document.Add(storedField);
        Lucene.Document.Field termVectorField = NewField("termVector", "termVector", customType1);
        document.Add(termVectorField);
        Lucene.Document.Field idField = NewStringField("id", "", Field.Store.NO);
        document.Add(idField);
        for (int i = 0; i < 98; i++)
        {
            idField.SetStringValue("" + i);
            writer.AddDocument(document);
        }

        writer.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        AssertEquals(98, ir.MaxDoc());
        AssertEquals(98, ir.NumDocs());
        ir.Dispose();
        Lucene.Index.IndexWriterConfig dontMergeConfig = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        writer = new Lucene.Index.IndexWriter(dir, dontMergeConfig);
        for (int i = 0; i < 98; i += 2)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(49, ir.NumDocs());
        ir.Dispose();
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(3)));
        writer.ForceMergeDeletes(false);
        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(49, ir.MaxDoc());
        AssertEquals(49, ir.NumDocs());
        ir.Dispose();
        dir.Dispose();
    }

    // Just intercepts all merges & verifies that we are never
    // merging a segment with >= 20 (maxMergeDocs) docs
    private class MyMergeScheduler : MergeScheduler
    {
        public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
        {
            lock (this)
            {
                while (true)
                {
                    MergePolicy.OneMerge merge = mergeSource.GetNextMerge();
                    if (merge == null)
                    {
                        break;
                    }

                    int numDocs = 0;
                    for (int i = 0; i < merge.segments.Count; i++)
                    {
                        int maxDoc = merge.segments[i].info.MaxDoc();
                        numDocs += maxDoc;
                        AssertTrue(maxDoc < 20);
                    }

                    mergeSource.Merge(merge);
                    AssertEquals(numDocs, merge.GetMergeInfo().info.MaxDoc());
                }
            }
        }

        public override void Dispose()
        {
        }
    }

    public virtual void TestForceMergeDeletesWithObserver()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter indexer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            Lucene.Document.Field idField = NewStringField("id", "" + i, Field.Store.NO);
            doc.Add(idField);
            indexer.AddDocument(doc);
        }

        indexer.Dispose();
        IndexReader beforeDeleteReader = DirectoryReader.Open(dir);
        AssertEquals(10, beforeDeleteReader.MaxDoc());
        AssertEquals(10, beforeDeleteReader.NumDocs());
        beforeDeleteReader.Dispose();
        Lucene.Index.IndexWriter deleter = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        for (int i = 0; i < 10; i++)
        {
            if (i % 2 == 0)
            {
                deleter.DeleteDocuments(new Term("id", "" + i));
            }
        }

        deleter.Dispose();
        IndexReader afterDeleteReader = DirectoryReader.Open(dir);
        AssertEquals(10, afterDeleteReader.MaxDoc());
        AssertEquals(5, afterDeleteReader.NumDocs());
        afterDeleteReader.Dispose();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        AssertEquals(10, iw.GetDocStats().maxDoc);
        AssertEquals(5, iw.GetDocStats().numDocs);
        MergePolicy.MergeObserver observer = iw.ForceMergeDeletes(false);
        AssertTrue("Should have scheduled merges", observer.NumMerges() > 0);
        AssertTrue("Merges should complete within 30 seconds", observer.Await(30000, TimeUnit.MILLISECONDS));
        AssertEquals("All merges should be completed after await() returns true", observer.NumMerges(), observer.NumCompletedMerges());
        AssertEquals(5, iw.GetDocStats().maxDoc);
        AssertEquals(5, iw.GetDocStats().numDocs);
        iw.WaitForMerges();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestMergeObserverNoMerges()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "1", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Commit();
        MergePolicy.MergeObserver observer = writer.ForceMergeDeletes(false);
        AssertEquals("Should have zero merges", 0, observer.NumMerges());
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestMergeObserverAwaitWithTimeout()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            iw.AddDocument(doc);
        }

        iw.Commit();
        iw.DeleteDocuments(new Term("id", "0"));
        iw.DeleteDocuments(new Term("id", "1"));
        iw.DeleteDocuments(new Term("id", "2"));
        iw.Commit();
        MergePolicy.MergeObserver observer = iw.ForceMergeDeletes(false);
        AssertTrue("Merges should complete within 30 seconds", observer.Await(30000, TimeUnit.MILLISECONDS));
        AssertEquals("All merges should be completed after await() returns true", observer.NumMerges(), observer.NumCompletedMerges());
        iw.WaitForMerges();
        iw.Dispose();
        dir.Dispose();
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestMergeObserverAwaitTimeout()
    {
        Lucene.Store.Directory dir = NewDirectory();
        CountDownLatch mergeStarted = new CountDownLatch(1);
        CountDownLatch allowMergeToFinish = new CountDownLatch(1);
        ConcurrentMergeScheduler mergeScheduler = new AnonymousConcurrentMergeScheduler(mergeStarted, allowMergeToFinish);
        Lucene.Index.IndexWriter indexer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()).SetMergeScheduler(mergeScheduler));
        for (int i = 0; i < 20; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.NO));
            indexer.AddDocument(doc);
        }

        indexer.Commit();
        for (int i = 0; i < 10; i++)
        {
            indexer.DeleteDocuments(new Term("id", "" + i));
        }

        indexer.Commit();
        MergePolicy.MergeObserver observer = indexer.ForceMergeDeletes(false);
        if (observer.NumMerges() > 0)
        {
            mergeStarted.Await();
            AssertFalse("await should timeout", observer.Await(10, TimeUnit.MILLISECONDS));
            allowMergeToFinish.CountDown();
        }

        indexer.WaitForMerges();
        indexer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousConcurrentMergeScheduler : ConcurrentMergeScheduler
    {
        protected override void DoMerge(MergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            try
            {
                mergeStarted.CountDown();
                // Block until test allows completion
                allowMergeToFinish.Await();
                base.DoMerge(mergeSource, merge);
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                Thread.CurrentThread.Interrupt();
                throw new System.IO.IOException(e.Message, e);
            }
        }

        private readonly CountDownLatch mergeStarted;
        private readonly CountDownLatch allowMergeToFinish;
        public AnonymousConcurrentMergeScheduler(CountDownLatch mergeStarted, CountDownLatch allowMergeToFinish)
        {
            this.mergeStarted = mergeStarted;
            this.allowMergeToFinish = allowMergeToFinish;
        }
    }

    public virtual void TestForceMergeDeletesBlockingWithObserver()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter indexer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            Lucene.Document.Field idField = NewStringField("id", "" + i, Field.Store.NO);
            doc.Add(idField);
            indexer.AddDocument(doc);
        }

        indexer.Dispose();
        Lucene.Index.IndexWriter deleter = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        for (int i = 0; i < 10; i++)
        {
            if (i % 2 == 0)
            {
                deleter.DeleteDocuments(new Term("id", "" + i));
            }
        }

        deleter.Dispose();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        AssertEquals(10, iw.GetDocStats().maxDoc);
        AssertEquals(5, iw.GetDocStats().numDocs);
        MergePolicy.MergeObserver observer = iw.ForceMergeDeletes(true);
        AssertTrue("Should have completed merges", observer.NumMerges() > 0);
        AssertTrue("await should return true immediately", observer.Await());
        AssertEquals(5, iw.GetDocStats().maxDoc);
        AssertEquals(5, iw.GetDocStats().numDocs);
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestBlockingModeWithNoMerges()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "1", Field.Store.NO));
        iw.AddDocument(doc);
        iw.Commit();
        MergePolicy.MergeObserver observer = iw.ForceMergeDeletes(true);
        AssertEquals("Should have zero merges", 0, observer.NumMerges());
        AssertTrue("await with timeout should return true", observer.Await(1, TimeUnit.SECONDS));
        AssertTrue("await should return true", observer.Await());
        CompletableFuture<DummyVoid> future = observer.AwaitAsync();
        AssertTrue("Future should be done", future.IsDone());
        AssertFalse("Future should not be exceptional", future.IsCompletedExceptionally());
        iw.Dispose();
        dir.Dispose();
    }

    // LUCENE-1013
    public virtual void TestSetMaxMergeDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new MyMergeScheduler()).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy());
        LogMergePolicy lmp = (LogMergePolicy)(conf.GetMergePolicy());
        lmp.SetMaxMergeDocs(20);
        lmp.SetMergeFactor(2);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, conf);
        Lucene.Document.Document document = new Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        document.Add(NewField("tvtest", "a b c", customType));
        for (int i = 0; i < 177; i++)
            iw.AddDocument(document);
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestNoWaitClose()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetTokenized(false);
        Lucene.Document.Field idField = NewField("id", "", customType);
        doc.Add(idField);
        for (int pass = 0; pass < 2; pass++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: pass=" + pass);
            }

            Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy()).SetCommitOnClose(false);
            if (pass == 2)
            {
                conf.SetMergeScheduler(new SerialMergeScheduler());
            }

            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, conf);
            ((LogMergePolicy)(writer.GetConfig().GetMergePolicy())).SetMergeFactor(100);
            for (int iter = 0; iter < AtLeast(3); iter++)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: iter=" + iter);
                }

                for (int j = 0; j < 199; j++)
                {
                    idField.SetStringValue(Convert.ToString(iter * 201 + j));
                    writer.AddDocument(doc);
                }

                int delID = iter * 199;
                for (int j = 0; j < 20; j++)
                {
                    writer.DeleteDocuments(new Term("id", Convert.ToString(delID)));
                    delID += 5;
                }

                writer.Commit();
                // Force a bunch of merge threads to kick off so we
                // stress out aborting them on close:
                ((LogMergePolicy)(writer.GetConfig().GetMergePolicy())).SetMergeFactor(2);
                Lucene.Index.IndexWriter finalWriter = writer;
                AtomicReference<Exception> failure = new AtomicReference<Exception>();
                ThreadWrapper t1 = new AnonymousThreadWrapper(finalWriter, doc, failure);
                t1.Start();
                writer.Dispose();
                t1.Join();
                if (failure.Get() != null)
                {
                    throw failure.Get();
                }

                // Make sure reader can read
                IndexReader reader = DirectoryReader.Open(directory);
                reader.Dispose();
                // Reopen
                writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMergePolicy(NewLogMergePolicy()).SetCommitOnClose(false));
            }

            writer.Dispose();
        }

        directory.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            bool done = false;
            while (!done)
            {
                for (int i = 0; i < 100; i++)
                {
                    try
                    {
                        finalWriter.AddDocument(doc);
                    }
                    catch (ObjectDisposedException _)
                    {
                        done = true;
                        break;
                    }
                    catch (NullReferenceException _)
                    {
                        done = true;
                        break;
                    }
                    catch (Exception e)
                    {
                        e.PrintStackTrace(DummySystem.@out);
                        failure.Set(e);
                        done = true;
                        break;
                    }
                }

                Thread.Yield();
            }
        }

        private readonly Lucene.Index.IndexWriter finalWriter;
        private readonly Lucene.Document.Document doc;
        private readonly AtomicReference<Exception> failure;
        public AnonymousThreadWrapper(Lucene.Index.IndexWriter finalWriter, Lucene.Document.Document doc, AtomicReference<Exception> failure)
        {
            this.finalWriter = finalWriter;
            this.doc = doc;
            this.failure = failure;
        }
    }

    public virtual void TestAddEstimatedBytesToMerge()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("field", "content", Field.Store.YES));
            for (int i = 0; i < 10; i++)
            {
                writer.AddDocument(doc);
            }

            writer.Flush();
            // Create a merge with the segments
            SegmentInfos segmentInfos = writer.CloneSegmentInfos();
            MergePolicy.OneMerge merge = new MergePolicy.OneMerge(segmentInfos.AsList());
            writer.AddEstimatedBytesToMerge(merge);
            AssertTrue(merge.estimatedMergeBytes > 0);
            AssertTrue(merge.totalMergeBytes > 0);
            AssertTrue(merge.estimatedMergeBytes <= merge.totalMergeBytes);
        }
    }
}