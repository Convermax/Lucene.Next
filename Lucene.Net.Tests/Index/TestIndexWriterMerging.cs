using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestIndexWriterMerging : LuceneTestCase
{
    /// <summary>
    /// Tests that index merging (specifically addIndexes(Directory...)) doesn't change the index order
    /// of documents.
    /// </summary>
    public virtual void TestLucene()
    {
        int num = 100;
        Org.Apache.Lucene.Store.Directory indexA = NewDirectory();
        Org.Apache.Lucene.Store.Directory indexB = NewDirectory();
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

        Org.Apache.Lucene.Store.Directory merged = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(merged, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(2)));
        writer.AddIndexes(indexA, indexB);
        writer.ForceMerge(1);
        writer.Dispose();
        fail = VerifyIndex(merged, 0);
        AssertFalse("The merged index is invalid", fail);
        indexA.Dispose();
        indexB.Dispose();
        merged.Dispose();
    }

    private bool VerifyIndex(Org.Apache.Lucene.Store.Directory directory, int startAt)
    {
        bool fail = false;
        IndexReader reader = DirectoryReader.Open(directory);
        int max = reader.MaxDoc();
        StoredFields storedFields = reader.StoredFields();
        for (int i = 0; i < max; i++)
        {
            Org.Apache.Lucene.Document.Document temp = storedFields.Document(i);
            // System.out.println("doc "+i+"="+temp.getField("count").stringValue());
            // compare the index doc number to the value that it should be
            if (!temp.GetField("count").StringValue().Equals((i + startAt) + ""))
            {
                fail = true;
                System.@out.Println("Document " + (i + startAt) + " is returning document " + temp.GetField("count").StringValue());
            }
        }

        reader.Dispose();
        return fail;
    }

    private void FillIndex(Random random, Org.Apache.Lucene.Store.Directory dir, int start, int numDocs)
    {
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(random)).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(2)));
        for (int i = start; i < (start + numDocs); i++)
        {
            Org.Apache.Lucene.Document.Document temp = new Org.Apache.Lucene.Document.Document();
            temp.Add(NewStringField("count", ("" + i), Field.Store.YES));
            writer.AddDocument(temp);
        }

        writer.Dispose();
    }

    // LUCENE-325: test forceMergeDeletes, when 2 singular merges
    // are required
    public virtual void TestForceMergeDeletes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType();
        customType.SetStored(true);
        FieldType customType1 = new FieldType(TextField.TYPE_STORED);
        customType1.SetTokenized(false);
        customType1.SetStoreTermVectors(true);
        customType1.SetStoreTermVectorPositions(true);
        customType1.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field idField = NewStringField("id", "", Field.Store.NO);
        document.Add(idField);
        Org.Apache.Lucene.Document.Field storedField = NewField("stored", "stored", customType);
        document.Add(storedField);
        Org.Apache.Lucene.Document.Field termVectorField = NewField("termVector", "termVector", customType1);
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
        Org.Apache.Lucene.Index.IndexWriterConfig dontMergeConfig = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, dontMergeConfig);
        writer.DeleteDocuments(new Term("id", "0"));
        writer.DeleteDocuments(new Term("id", "7"));
        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(8, ir.NumDocs());
        ir.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NewLogMergePolicy(50)));
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType();
        customType.SetStored(true);
        FieldType customType1 = new FieldType(TextField.TYPE_NOT_STORED);
        customType1.SetTokenized(false);
        customType1.SetStoreTermVectors(true);
        customType1.SetStoreTermVectorPositions(true);
        customType1.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field storedField = NewField("stored", "stored", customType);
        document.Add(storedField);
        Org.Apache.Lucene.Document.Field termVectorField = NewField("termVector", "termVector", customType1);
        document.Add(termVectorField);
        Org.Apache.Lucene.Document.Field idField = NewStringField("id", "", Field.Store.NO);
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
        Org.Apache.Lucene.Index.IndexWriterConfig dontMergeConfig = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, dontMergeConfig);
        for (int i = 0; i < 98; i += 2)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(49, ir.NumDocs());
        ir.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(3)));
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NewLogMergePolicy(50)));
        FieldType customType = new FieldType();
        customType.SetStored(true);
        FieldType customType1 = new FieldType(TextField.TYPE_NOT_STORED);
        customType1.SetTokenized(false);
        customType1.SetStoreTermVectors(true);
        customType1.SetStoreTermVectorPositions(true);
        customType1.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field storedField = NewField("stored", "stored", customType);
        document.Add(storedField);
        Org.Apache.Lucene.Document.Field termVectorField = NewField("termVector", "termVector", customType1);
        document.Add(termVectorField);
        Org.Apache.Lucene.Document.Field idField = NewStringField("id", "", Field.Store.NO);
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
        Org.Apache.Lucene.Index.IndexWriterConfig dontMergeConfig = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, dontMergeConfig);
        for (int i = 0; i < 98; i += 2)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertEquals(49, ir.NumDocs());
        ir.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(3)));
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

    // LUCENE-1013
    public virtual void TestSetMaxMergeDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new MyMergeScheduler()).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy());
        LogMergePolicy lmp = (LogMergePolicy)(conf.GetMergePolicy());
        lmp.SetMaxMergeDocs(20);
        lmp.SetMergeFactor(2);
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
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
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetTokenized(false);
        Org.Apache.Lucene.Document.Field idField = NewField("id", "", customType);
        doc.Add(idField);
        for (int pass = 0; pass < 2; pass++)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: pass=" + pass);
            }

            Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy()).SetCommitOnClose(false);
            if (pass == 2)
            {
                conf.SetMergeScheduler(new SerialMergeScheduler());
            }

            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, conf);
            ((LogMergePolicy)(writer.GetConfig().GetMergePolicy())).SetMergeFactor(100);
            for (int iter = 0; iter < AtLeast(3); iter++)
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: iter=" + iter);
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
                Org.Apache.Lucene.Index.IndexWriter finalWriter = writer;
                AtomicReference<Exception> failure = new AtomicReference();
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
                writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMergePolicy(NewLogMergePolicy()).SetCommitOnClose(false));
            }

            writer.Dispose();
        }

        directory.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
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
                    catch (ObjectDisposedException e)
                    {
                        done = true;
                        break;
                    }
                    catch (NullReferenceException e)
                    {
                        done = true;
                        break;
                    }
                    catch (Exception e)
                    {
                        e.PrintStackTrace(System.@out);
                        failure.Set(e);
                        done = true;
                        break;
                    }
                }

                Thread.Yield();
            }
        }

        private readonly Org.Apache.Lucene.Index.IndexWriter finalWriter;
        private readonly Org.Apache.Lucene.Document.Document doc;
        private readonly AtomicReference<Exception> failure;
        public AnonymousThreadWrapper(Org.Apache.Lucene.Index.IndexWriter finalWriter, Org.Apache.Lucene.Document.Document doc, AtomicReference<Exception> failure)
        {
            this.finalWriter = finalWriter;
            this.doc = doc;
            this.failure = failure;
        }
    }
}