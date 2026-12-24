using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Index.IndexWriterConfig;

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
        Directory indexA = NewDirectory();
        Directory indexB = NewDirectory();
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

        Directory merged = NewDirectory();
        IndexWriter writer = new IndexWriter(merged, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(2)));
        writer.AddIndexes(indexA, indexB);
        writer.ForceMerge(1);
        writer.Dispose();
        fail = VerifyIndex(merged, 0);
        AssertFalse("The merged index is invalid", fail);
        indexA.Dispose();
        indexB.Dispose();
        merged.Dispose();
    }

    private bool VerifyIndex(Directory directory, int startAt)
    {
        bool fail = false;
        IndexReader reader = DirectoryReader.Open(directory);
        int max = reader.MaxDoc();
        StoredFields storedFields = reader.StoredFields();
        for (int i = 0; i < max; i++)
        {
            Document temp = storedFields.Document(i);
            // System.out.println("doc "+i+"="+temp.getField("count").stringValue());
            // compare the index doc number to the value that it should be
            if (!temp.GetField("count").StringValue().Equals((i + startAt) + ""))
            {
                fail = true;
                JavaSystem.@out.Println("Document " + (i + startAt) + " is returning document " + temp.GetField("count").StringValue());
            }
        }

        reader.Dispose();
        return fail;
    }

    private void FillIndex(Random random, Directory dir, int start, int numDocs)
    {
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(random)).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(2)));
        for (int i = start; i < (start + numDocs); i++)
        {
            Document temp = new Document();
            temp.Add(NewStringField("count", ("" + i), Field.Store.YES));
            writer.AddDocument(temp);
        }

        writer.Dispose();
    }

    // LUCENE-325: test forceMergeDeletes, when 2 singular merges
    // are required
    public virtual void TestForceMergeDeletes()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        Document document = new Document();
        FieldType customType = new FieldType();
        customType.SetStored(true);
        FieldType customType1 = new FieldType(TextField.TYPE_STORED);
        customType1.SetTokenized(false);
        customType1.SetStoreTermVectors(true);
        customType1.SetStoreTermVectorPositions(true);
        customType1.SetStoreTermVectorOffsets(true);
        Field idField = NewStringField("id", "", Field.Store.NO);
        document.Add(idField);
        Field storedField = NewField("stored", "stored", customType);
        document.Add(storedField);
        Field termVectorField = NewField("termVector", "termVector", customType1);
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
        IndexWriterConfig dontMergeConfig = new IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        writer = new IndexWriter(dir, dontMergeConfig);
        writer.DeleteDocuments(new Term("id", "0"));
        writer.DeleteDocuments(new Term("id", "7"));
        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(8, ir.NumDocs());
        ir.Dispose();
        writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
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
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NewLogMergePolicy(50)));
        Document document = new Document();
        FieldType customType = new FieldType();
        customType.SetStored(true);
        FieldType customType1 = new FieldType(TextField.TYPE_NOT_STORED);
        customType1.SetTokenized(false);
        customType1.SetStoreTermVectors(true);
        customType1.SetStoreTermVectorPositions(true);
        customType1.SetStoreTermVectorOffsets(true);
        Field storedField = NewField("stored", "stored", customType);
        document.Add(storedField);
        Field termVectorField = NewField("termVector", "termVector", customType1);
        document.Add(termVectorField);
        Field idField = NewStringField("id", "", Field.Store.NO);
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
        IndexWriterConfig dontMergeConfig = new IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        writer = new IndexWriter(dir, dontMergeConfig);
        for (int i = 0; i < 98; i += 2)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(49, ir.NumDocs());
        ir.Dispose();
        writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(3)));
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
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NewLogMergePolicy(50)));
        FieldType customType = new FieldType();
        customType.SetStored(true);
        FieldType customType1 = new FieldType(TextField.TYPE_NOT_STORED);
        customType1.SetTokenized(false);
        customType1.SetStoreTermVectors(true);
        customType1.SetStoreTermVectorPositions(true);
        customType1.SetStoreTermVectorOffsets(true);
        Document document = new Document();
        Field storedField = NewField("stored", "stored", customType);
        document.Add(storedField);
        Field termVectorField = NewField("termVector", "termVector", customType1);
        document.Add(termVectorField);
        Field idField = NewStringField("id", "", Field.Store.NO);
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
        IndexWriterConfig dontMergeConfig = new IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        writer = new IndexWriter(dir, dontMergeConfig);
        for (int i = 0; i < 98; i += 2)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(49, ir.NumDocs());
        ir.Dispose();
        writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(3)));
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
        Directory dir = NewDirectory();
        IndexWriter indexer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        for (int i = 0; i < 10; i++)
        {
            Document doc = new Document();
            Field idField = NewStringField("id", "" + i, Field.Store.NO);
            doc.Add(idField);
            indexer.AddDocument(doc);
        }

        indexer.Dispose();
        IndexReader beforeDeleteReader = DirectoryReader.Open(dir);
        AssertEquals(10, beforeDeleteReader.MaxDoc());
        AssertEquals(10, beforeDeleteReader.NumDocs());
        beforeDeleteReader.Dispose();
        IndexWriter deleter = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.INSTANCE));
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
        IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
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
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.INSTANCE));
        Document doc = new Document();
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
        Directory dir = NewDirectory();
        IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        for (int i = 0; i < 10; i++)
        {
            Document doc = new Document();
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
        Directory dir = NewDirectory();
        CountDownLatch mergeStarted = new CountDownLatch(1);
        CountDownLatch allowMergeToFinish = new CountDownLatch(1);
        ConcurrentMergeScheduler mergeScheduler = new AnonymousConcurrentMergeScheduler(mergeStarted, allowMergeToFinish);
        IndexWriter indexer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()).SetMergeScheduler(mergeScheduler));
        for (int i = 0; i < 20; i++)
        {
            Document doc = new Document();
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
                throw new IOException(e.Message, e);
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
        Directory dir = NewDirectory();
        IndexWriter indexer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        for (int i = 0; i < 10; i++)
        {
            Document doc = new Document();
            Field idField = NewStringField("id", "" + i, Field.Store.NO);
            doc.Add(idField);
            indexer.AddDocument(doc);
        }

        indexer.Dispose();
        IndexWriter deleter = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.INSTANCE));
        for (int i = 0; i < 10; i++)
        {
            if (i % 2 == 0)
            {
                deleter.DeleteDocuments(new Term("id", "" + i));
            }
        }

        deleter.Dispose();
        IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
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
        Directory dir = NewDirectory();
        IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.INSTANCE));
        Document doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.NO));
        iw.AddDocument(doc);
        iw.Commit();
        MergePolicy.MergeObserver observer = iw.ForceMergeDeletes(true);
        AssertEquals("Should have zero merges", 0, observer.NumMerges());
        AssertTrue("await with timeout should return true", observer.Await(1, TimeUnit.SECONDS));
        AssertTrue("await should return true", observer.Await());
        CompletableFuture<JavaVoid> future = observer.AwaitAsync();
        AssertTrue("Future should be done", future.IsDone());
        AssertFalse("Future should not be exceptional", future.IsCompletedExceptionally());
        iw.Dispose();
        dir.Dispose();
    }

    // LUCENE-1013
    public virtual void TestSetMaxMergeDocs()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new MyMergeScheduler()).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy());
        LogMergePolicy lmp = (LogMergePolicy)(conf.GetMergePolicy());
        lmp.SetMaxMergeDocs(20);
        lmp.SetMergeFactor(2);
        IndexWriter iw = new IndexWriter(dir, conf);
        Document document = new Document();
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
        Directory directory = NewDirectory();
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetTokenized(false);
        Field idField = NewField("id", "", customType);
        doc.Add(idField);
        for (int pass = 0; pass < 2; pass++)
        {
            if (VERBOSE)
            {
                JavaSystem.@out.Println("TEST: pass=" + pass);
            }

            IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy()).SetCommitOnClose(false);
            if (pass == 2)
            {
                conf.SetMergeScheduler(new SerialMergeScheduler());
            }

            IndexWriter writer = new IndexWriter(directory, conf);
            ((LogMergePolicy)(writer.GetConfig().GetMergePolicy())).SetMergeFactor(100);
            for (int iter = 0; iter < AtLeast(3); iter++)
            {
                if (VERBOSE)
                {
                    JavaSystem.@out.Println("TEST: iter=" + iter);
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
                IndexWriter finalWriter = writer;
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
                writer = new IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMergePolicy(NewLogMergePolicy()).SetCommitOnClose(false));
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
                        e.PrintStackTrace(JavaSystem.@out);
                        failure.Set(e);
                        done = true;
                        break;
                    }
                }

                Thread.Yield();
            }
        }

        private readonly IndexWriter finalWriter;
        private readonly Document doc;
        private readonly AtomicReference<Exception> failure;
        public AnonymousThreadWrapper(IndexWriter finalWriter, Document doc, AtomicReference<Exception> failure)
        {
            this.finalWriter = finalWriter;
            this.doc = doc;
            this.failure = failure;
        }
    }

    public virtual void TestAddEstimatedBytesToMerge()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.INSTANCE)))
        {
            Document doc = new Document();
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
