using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Memory;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Codecs.Asserting;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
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
public class TestAddIndexes : LuceneTestCase
{
    public virtual void TestSimpleCase()
    {
        // main directory
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // two auxiliary directories
        Org.Apache.Lucene.Store.Directory aux = NewDirectory();
        Org.Apache.Lucene.Store.Directory aux2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = null;
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE));
        // add 100 documents
        AddDocs(writer, 100);
        AssertEquals(100, writer.GetDocStats().maxDoc);
        writer.Dispose();
        TestUtil.CheckIndex(dir);
        writer = NewWriter(aux, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMergePolicy(NewLogMergePolicy(false)));
        // add 40 documents in separate files
        AddDocs(writer, 40);
        AssertEquals(40, writer.GetDocStats().maxDoc);
        writer.Dispose();
        writer = NewWriter(aux2, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE));
        // add 50 documents in compound files
        AddDocs2(writer, 50);
        AssertEquals(50, writer.GetDocStats().maxDoc);
        writer.Dispose();
        // test doc count before segments are merged
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        AssertEquals(100, writer.GetDocStats().maxDoc);
        writer.AddIndexes(aux, aux2);
        AssertEquals(190, writer.GetDocStats().maxDoc);
        writer.Dispose();
        TestUtil.CheckIndex(dir);
        // make sure the old index is correct
        VerifyNumDocs(aux, 40);
        // make sure the new index is correct
        VerifyNumDocs(dir, 190);
        // now add another set in.
        Org.Apache.Lucene.Store.Directory aux3 = NewDirectory();
        writer = NewWriter(aux3, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // add 40 documents
        AddDocs(writer, 40);
        AssertEquals(40, writer.GetDocStats().maxDoc);
        writer.Dispose();
        // test doc count before segments are merged
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        AssertEquals(190, writer.GetDocStats().maxDoc);
        writer.AddIndexes(aux3);
        AssertEquals(230, writer.GetDocStats().maxDoc);
        writer.Dispose();
        // make sure the new index is correct
        VerifyNumDocs(dir, 230);
        VerifyTermDocs(dir, new Term("content", "aaa"), 180);
        VerifyTermDocs(dir, new Term("content", "bbb"), 50);
        // now fully merge it.
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        writer.ForceMerge(1);
        writer.Dispose();
        // make sure the new index is correct
        VerifyNumDocs(dir, 230);
        VerifyTermDocs(dir, new Term("content", "aaa"), 180);
        VerifyTermDocs(dir, new Term("content", "bbb"), 50);
        // now add a single document
        Org.Apache.Lucene.Store.Directory aux4 = NewDirectory();
        writer = NewWriter(aux4, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AddDocs2(writer, 1);
        writer.Dispose();
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        AssertEquals(230, writer.GetDocStats().maxDoc);
        writer.AddIndexes(aux4);
        AssertEquals(231, writer.GetDocStats().maxDoc);
        writer.Dispose();
        VerifyNumDocs(dir, 231);
        VerifyTermDocs(dir, new Term("content", "bbb"), 51);
        dir.Dispose();
        aux.Dispose();
        aux2.Dispose();
        aux3.Dispose();
        aux4.Dispose();
    }

    public virtual void TestWithPendingDeletes()
    {
        // main directory
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // auxiliary directory
        Org.Apache.Lucene.Store.Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        Org.Apache.Lucene.Index.IndexWriter writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        writer.AddIndexes(aux);
        // Adds 10 docs, then replaces them with another 10
        // docs, so 10 pending deletes:
        for (int i = 0; i < 20; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + (i % 10), Field.Store.NO));
            doc.Add(NewTextField("content", "bbb " + i, Field.Store.NO));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.UpdateDocument(new Term("id", "" + (i % 10)), doc);
        }

        // Deletes one of the 10 added docs, leaving 9:
        PhraseQuery q = new PhraseQuery("content", "bbb", "14");
        writer.DeleteDocuments(q);
        writer.ForceMerge(1);
        writer.Commit();
        VerifyNumDocs(dir, 1039);
        VerifyTermDocs(dir, new Term("content", "aaa"), 1030);
        VerifyTermDocs(dir, new Term("content", "bbb"), 9);
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
    }

    public virtual void TestWithPendingDeletes2()
    {
        // main directory
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // auxiliary directory
        Org.Apache.Lucene.Store.Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        Org.Apache.Lucene.Index.IndexWriter writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        // Adds 10 docs, then replaces them with another 10
        // docs, so 10 pending deletes:
        for (int i = 0; i < 20; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + (i % 10), Field.Store.NO));
            doc.Add(NewTextField("content", "bbb " + i, Field.Store.NO));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.UpdateDocument(new Term("id", "" + (i % 10)), doc);
        }

        writer.AddIndexes(aux);
        // Deletes one of the 10 added docs, leaving 9:
        PhraseQuery q = new PhraseQuery("content", "bbb", "14");
        writer.DeleteDocuments(q);
        writer.ForceMerge(1);
        writer.Commit();
        VerifyNumDocs(dir, 1039);
        VerifyTermDocs(dir, new Term("content", "aaa"), 1030);
        VerifyTermDocs(dir, new Term("content", "bbb"), 9);
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
    }

    public virtual void TestWithPendingDeletes3()
    {
        // main directory
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // auxiliary directory
        Org.Apache.Lucene.Store.Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        Org.Apache.Lucene.Index.IndexWriter writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        // Adds 10 docs, then replaces them with another 10
        // docs, so 10 pending deletes:
        for (int i = 0; i < 20; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + (i % 10), Field.Store.NO));
            doc.Add(NewTextField("content", "bbb " + i, Field.Store.NO));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.UpdateDocument(new Term("id", "" + (i % 10)), doc);
        }

        // Deletes one of the 10 added docs, leaving 9:
        PhraseQuery q = new PhraseQuery("content", "bbb", "14");
        writer.DeleteDocuments(q);
        writer.AddIndexes(aux);
        writer.ForceMerge(1);
        writer.Commit();
        VerifyNumDocs(dir, 1039);
        VerifyTermDocs(dir, new Term("content", "aaa"), 1030);
        VerifyTermDocs(dir, new Term("content", "bbb"), 9);
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
    }

    // case 0: add self or exceed maxMergeDocs, expect exception
    public virtual void TestAddSelf()
    {
        // main directory
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // auxiliary directory
        Org.Apache.Lucene.Store.Directory aux = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = null;
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // add 100 documents
        AddDocs(writer, 100);
        AssertEquals(100, writer.GetDocStats().maxDoc);
        writer.Dispose();
        writer = NewWriter(aux, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(1000).SetMergePolicy(NewLogMergePolicy(false)));
        // add 140 documents in separate files
        AddDocs(writer, 40);
        writer.Dispose();
        writer = NewWriter(aux, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(1000).SetMergePolicy(NewLogMergePolicy(false)));
        AddDocs(writer, 100);
        writer.Dispose();
        // cannot add self
        Org.Apache.Lucene.Index.IndexWriter writer2 = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            writer2.AddIndexes(aux, dir);
        }));
        AssertEquals(100, writer2.GetDocStats().maxDoc);
        writer2.Dispose();
        // make sure the index is correct
        VerifyNumDocs(dir, 100);
        dir.Dispose();
        aux.Dispose();
    }

    // in all the remaining tests, make the doc count of the oldest segment
    // in dir large so that it is never merged in addIndexes()
    // case 1: no tail segments
    public virtual void TestNoTailSegments()
    {
        // main directory
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // auxiliary directory
        Org.Apache.Lucene.Store.Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        Org.Apache.Lucene.Index.IndexWriter writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(10).SetMergePolicy(NewLogMergePolicy(4)));
        AddDocs(writer, 10);
        writer.AddIndexes(aux);
        AssertEquals(1040, writer.GetDocStats().maxDoc);
        AssertEquals(1000, writer.MaxDoc(0));
        writer.Dispose();
        // make sure the index is correct
        VerifyNumDocs(dir, 1040);
        dir.Dispose();
        aux.Dispose();
    }

    // case 2: tail segments, invariants hold, no copy
    public virtual void TestNoCopySegments()
    {
        // main directory
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // auxiliary directory
        Org.Apache.Lucene.Store.Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        Org.Apache.Lucene.Index.IndexWriter writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(9).SetMergePolicy(NewLogMergePolicy(4)));
        AddDocs(writer, 2);
        writer.AddIndexes(aux);
        AssertEquals(1032, writer.GetDocStats().maxDoc);
        AssertEquals(1000, writer.MaxDoc(0));
        writer.Dispose();
        // make sure the index is correct
        VerifyNumDocs(dir, 1032);
        dir.Dispose();
        aux.Dispose();
    }

    // case 3: tail segments, invariants hold, copy, invariants hold
    public virtual void TestNoMergeAfterCopy()
    {
        // main directory
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // auxiliary directory
        Org.Apache.Lucene.Store.Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        Org.Apache.Lucene.Index.IndexWriter writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(10).SetMergePolicy(NewLogMergePolicy(4)));
        writer.AddIndexes(aux, new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(aux)));
        AssertEquals(1060, writer.GetDocStats().maxDoc);
        AssertEquals(1000, writer.MaxDoc(0));
        writer.Dispose();
        // make sure the index is correct
        VerifyNumDocs(dir, 1060);
        dir.Dispose();
        aux.Dispose();
    }

    // case 4: tail segments, invariants hold, copy, invariants not hold
    public virtual void TestMergeAfterCopy()
    {
        // main directory
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // auxiliary directory
        Org.Apache.Lucene.Store.Directory aux = NewDirectory();
        SetUpDirs(dir, aux, true);
        Org.Apache.Lucene.Index.IndexWriterConfig dontMergeConfig = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(aux, dontMergeConfig);
        for (int i = 0; i < 20; i++)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(aux);
        AssertEquals(10, reader.NumDocs());
        reader.Dispose();
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(4).SetMergePolicy(NewLogMergePolicy(4)));
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now addIndexes");
        }

        writer.AddIndexes(aux, new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(aux)));
        AssertEquals(1020, writer.GetDocStats().maxDoc);
        AssertEquals(1000, writer.MaxDoc(0));
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
    }

    // case 5: tail segments, invariants not hold
    public virtual void TestMoreMerges()
    {
        // main directory
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // auxiliary directory
        Org.Apache.Lucene.Store.Directory aux = NewDirectory();
        Org.Apache.Lucene.Store.Directory aux2 = NewDirectory();
        SetUpDirs(dir, aux, true);
        Org.Apache.Lucene.Index.IndexWriter writer = NewWriter(aux2, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(100).SetMergePolicy(NewLogMergePolicy(10)));
        writer.AddIndexes(aux);
        AssertEquals(30, writer.GetDocStats().maxDoc);
        AssertEquals(3, writer.GetSegmentCount());
        writer.Dispose();
        Org.Apache.Lucene.Index.IndexWriterConfig dontMergeConfig = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        writer = new Org.Apache.Lucene.Index.IndexWriter(aux, dontMergeConfig);
        for (int i = 0; i < 27; i++)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(aux);
        AssertEquals(3, reader.NumDocs());
        reader.Dispose();
        dontMergeConfig = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        writer = new Org.Apache.Lucene.Index.IndexWriter(aux2, dontMergeConfig);
        for (int i = 0; i < 8; i++)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        reader = DirectoryReader.Open(aux2);
        AssertEquals(22, reader.NumDocs());
        reader.Dispose();
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(6).SetMergePolicy(NewLogMergePolicy(4)));
        writer.AddIndexes(aux, aux2);
        AssertEquals(1040, writer.GetDocStats().maxDoc);
        AssertEquals(1000, writer.MaxDoc(0));
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
        aux2.Dispose();
    }

    private Org.Apache.Lucene.Index.IndexWriter NewWriter(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig conf)
    {
        conf.SetMergePolicy(new LogDocMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        return writer;
    }

    private void AddDocs(Org.Apache.Lucene.Index.IndexWriter writer, int numDocs)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "aaa", Field.Store.NO));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.AddDocument(doc);
        }
    }

    private void AddDocs2(Org.Apache.Lucene.Index.IndexWriter writer, int numDocs)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "bbb", Field.Store.NO));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.AddDocument(doc);
        }
    }

    private void VerifyNumDocs(Org.Apache.Lucene.Store.Directory dir, int numDocs)
    {
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(numDocs, reader.MaxDoc());
        AssertEquals(numDocs, reader.NumDocs());
        reader.Dispose();
    }

    private void VerifyTermDocs(Org.Apache.Lucene.Store.Directory dir, Term term, int numDocs)
    {
        IndexReader reader = DirectoryReader.Open(dir);
        PostingsEnum postingsEnum = TestUtil.Docs(Random(), reader, term.field, term.bytes, null, PostingsEnum.NONE);
        int count = 0;
        while (postingsEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            count++;
        AssertEquals(numDocs, count);
        reader.Dispose();
    }

    private void SetUpDirs(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Store.Directory aux)
    {
        SetUpDirs(dir, aux, false);
    }

    private void SetUpDirs(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Store.Directory aux, bool withID)
    {
        Org.Apache.Lucene.Index.IndexWriter writer = null;
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(1000));
        // add 1000 documents in 1 segment
        if (withID)
        {
            AddDocsWithID(writer, 1000, 0);
        }
        else
        {
            AddDocs(writer, 1000);
        }

        AssertEquals(1000, writer.GetDocStats().maxDoc);
        AssertEquals(1, writer.GetSegmentCount());
        writer.Dispose();
        writer = NewWriter(aux, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(1000).SetMergePolicy(NewLogMergePolicy(false, 10)));
        // add 30 documents in 3 segments
        for (int i = 0; i < 3; i++)
        {
            if (withID)
            {
                AddDocsWithID(writer, 10, 10 * i);
            }
            else
            {
                AddDocs(writer, 10);
            }

            writer.Dispose();
            writer = NewWriter(aux, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(1000).SetMergePolicy(NewLogMergePolicy(false, 10)));
        }

        AssertEquals(30, writer.GetDocStats().maxDoc);
        AssertEquals(3, writer.GetSegmentCount());
        writer.Dispose();
    }

    // LUCENE-1270
    public virtual void TestHangOnClose()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        LogByteSizeMergePolicy lmp = new LogByteSizeMergePolicy();
        lmp.SetNoCFSRatio(0.0);
        lmp.SetMergeFactor(100);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(5).SetMergePolicy(lmp));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        doc.Add(NewField("content", "aaa bbb ccc ddd eee fff ggg hhh iii", customType));
        for (int i = 0; i < 60; i++)
            writer.AddDocument(doc);
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        FieldType customType2 = new FieldType();
        customType2.SetStored(true);
        doc2.Add(NewField("content", "aaa bbb ccc ddd eee fff ggg hhh iii", customType2));
        doc2.Add(NewField("content", "aaa bbb ccc ddd eee fff ggg hhh iii", customType2));
        doc2.Add(NewField("content", "aaa bbb ccc ddd eee fff ggg hhh iii", customType2));
        doc2.Add(NewField("content", "aaa bbb ccc ddd eee fff ggg hhh iii", customType2));
        for (int i = 0; i < 10; i++)
            writer.AddDocument(doc2);
        writer.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        lmp = new LogByteSizeMergePolicy();
        lmp.SetMinMergeMB(0.0001);
        lmp.SetNoCFSRatio(0.0);
        lmp.SetMergeFactor(4);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new SerialMergeScheduler()).SetMergePolicy(lmp));
        writer.AddIndexes(dir);
        writer.Dispose();
        dir.Dispose();
        dir2.Dispose();
    }

    // TODO: these are also in TestIndexWriter... add a simple doc-writing method
    // like this to LuceneTestCase?
    private void AddDoc(Org.Apache.Lucene.Index.IndexWriter writer)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        writer.AddDocument(doc);
    }

    private class ConcurrentAddIndexesMergePolicy : TieredMergePolicy
    {
        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
        {
            // create a oneMerge for each reader to let them get concurrently processed by addIndexes()
            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification mergeSpec = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
            foreach (CodecReader reader in readers)
            {
                mergeSpec.Add(new Org.Apache.Lucene.Index.MergePolicy.OneMerge(reader));
            }

            if (VERBOSE)
            {
                System.@out.Println("No. of addIndexes merges returned by MergePolicy: " + mergeSpec.merges.Count);
            }

            return mergeSpec;
        }
    }

    private class AddIndexesWithReadersSetup
    {
        internal Org.Apache.Lucene.Store.Directory dir, destDir;
        internal Org.Apache.Lucene.Index.IndexWriter destWriter;
        internal readonly Org.Apache.Lucene.Index.DirectoryReader[] readers;
        internal readonly int ADDED_DOCS_PER_READER = 15;
        internal readonly int INIT_DOCS = 25;
        internal readonly int NUM_READERS = 15;
        public AddIndexesWithReadersSetup(MergeScheduler ms, MergePolicy mp)
        {
            dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
            for (int i = 0; i < ADDED_DOCS_PER_READER; i++)
                this.pclass.AddDoc(writer);
            writer.Dispose();
            destDir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            iwc.SetMergePolicy(mp);
            iwc.SetMergeScheduler(ms);
            destWriter = new Org.Apache.Lucene.Index.IndexWriter(destDir, iwc);
            for (int i = 0; i < INIT_DOCS; i++)
                this.pclass.AddDoc(destWriter);
            destWriter.Commit();
            readers = new Org.Apache.Lucene.Index.DirectoryReader[NUM_READERS];
            for (int i = 0; i < NUM_READERS; i++)
                readers[i] = DirectoryReader.Open(dir);
        }

        public virtual void CloseAll()
        {
            destWriter.Dispose();
            for (int i = 0; i < NUM_READERS; i++)
                readers[i].Dispose();
            destDir.Dispose();
            dir.Dispose();
        }

        private readonly TestAddIndexes pclass;
    }

    public virtual void TestAddIndexesWithConcurrentMerges()
    {
        ConcurrentAddIndexesMergePolicy mp = new ConcurrentAddIndexesMergePolicy();
        AddIndexesWithReadersSetup c = new AddIndexesWithReadersSetup(new ConcurrentMergeScheduler(), mp);
        TestUtil.AddIndexesSlowly(c.destWriter, c.readers);
        c.destWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(c.destDir))
        {
            AssertEquals(c.INIT_DOCS + c.NUM_READERS * c.ADDED_DOCS_PER_READER, reader.NumDocs());
        }

        c.CloseAll();
    }

    private class PartialMergeScheduler : MergeScheduler
    {
        internal int mergesToDo;
        internal int mergesTriggered = 0;
        public PartialMergeScheduler(int mergesToDo)
        {
            this.mergesToDo = mergesToDo;
            if (VERBOSE)
            {
                System.@out.Println("PartialMergeScheduler configured to mark all merges as failed, " + "after triggering [" + mergesToDo + "] merges.");
            }
        }

        public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
        {
            while (true)
            {
                MergePolicy.OneMerge merge = mergeSource.GetNextMerge();
                if (merge == null)
                {
                    break;
                }

                if (mergesTriggered >= mergesToDo)
                {
                    merge.Dispose(false, false, ((mr) =>
                    {
                    }));
                    mergeSource.OnMergeFinished(merge);
                }
                else
                {
                    mergeSource.Merge(merge);
                    mergesTriggered++;
                }
            }
        }

        public override void Dispose()
        {
        }
    }

    public virtual void TestAddIndexesWithPartialMergeFailures()
    {
        IList<MergePolicy.OneMerge> merges = new List();
        ConcurrentAddIndexesMergePolicy mp = new AnonymousConcurrentAddIndexesMergePolicy(merges);
        AddIndexesWithReadersSetup c = new AddIndexesWithReadersSetup(new PartialMergeScheduler(2), mp);
        AssertThrows(typeof(Exception), (() => TestUtil.AddIndexesSlowly(c.destWriter, c.readers)));
        c.destWriter.Commit();
        // verify no docs got added and all interim files from successful merges have been deleted
        using (IndexReader reader = DirectoryReader.Open(c.destDir))
        {
            AssertEquals(c.INIT_DOCS, reader.NumDocs());
        }

        foreach (MergePolicy.OneMerge merge in merges)
        {
            if (merge.GetMergeInfo() != null)
            {
                AssertFalse(Arrays.Stream(c.destDir.ListAll()).Collect(Collectors.ToSet()).ContainsAll(merge.GetMergeInfo().Files()));
            }
        }

        c.CloseAll();
    }

    private sealed class AnonymousConcurrentAddIndexesMergePolicy : ConcurrentAddIndexesMergePolicy
    {
        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
        {
            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec = base.FindMerges(readers);
            merges.AddAll(spec.merges);
            return spec;
        }

        private readonly IList<MergePolicy.OneMerge> merges;
        public AnonymousConcurrentAddIndexesMergePolicy(IList<MergePolicy.OneMerge> merges)
        {
            this.merges = merges;
        }
    }

    public virtual void TestAddIndexesWithNullMergeSpec()
    {
        MergePolicy mp = new AnonymousTieredMergePolicy();
        AddIndexesWithReadersSetup c = new AddIndexesWithReadersSetup(new ConcurrentMergeScheduler(), mp);
        TestUtil.AddIndexesSlowly(c.destWriter, c.readers);
        c.destWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(c.destDir))
        {
            AssertEquals(c.INIT_DOCS, reader.NumDocs());
        }

        c.CloseAll();
    }

    private sealed class AnonymousTieredMergePolicy : TieredMergePolicy
    {
        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
        {
            return null;
        }
    }

    public virtual void TestAddIndexesWithEmptyMergeSpec()
    {
        MergePolicy mp = new AnonymousTieredMergePolicy1();
        AddIndexesWithReadersSetup c = new AddIndexesWithReadersSetup(new ConcurrentMergeScheduler(), mp);
        TestUtil.AddIndexesSlowly(c.destWriter, c.readers);
        c.destWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(c.destDir))
        {
            AssertEquals(c.INIT_DOCS, reader.NumDocs());
        }

        c.CloseAll();
    }

    private sealed class AnonymousTieredMergePolicy1 : TieredMergePolicy
    {
        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
        {
            return new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
        }
    }

    private class CountingSerialMergeScheduler : MergeScheduler
    {
        internal int explicitMerges = 0;
        internal int addIndexesMerges = 0;
        public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
        {
            while (true)
            {
                MergePolicy.OneMerge merge = mergeSource.GetNextMerge();
                if (merge == null)
                {
                    break;
                }

                mergeSource.Merge(merge);
                if (trigger == MergeTrigger.EXPLICIT)
                {
                    explicitMerges++;
                }

                if (trigger == MergeTrigger.ADD_INDEXES)
                {
                    addIndexesMerges++;
                }
            }
        }

        public override void Dispose()
        {
        }
    }

    public virtual void TestAddIndexesWithEmptyReaders()
    {
        Org.Apache.Lucene.Store.Directory destDir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergePolicy(new ConcurrentAddIndexesMergePolicy());
        CountingSerialMergeScheduler ms = new CountingSerialMergeScheduler();
        iwc.SetMergeScheduler(ms);
        Org.Apache.Lucene.Index.IndexWriter destWriter = new Org.Apache.Lucene.Index.IndexWriter(destDir, iwc);
        int initialDocs = 15;
        for (int i = 0; i < initialDocs; i++)
            AddDoc(destWriter);
        destWriter.Commit();
        // create empty readers
        Org.Apache.Lucene.Store.Directory dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        writer.Dispose();
        int numReaders = 20;
        Org.Apache.Lucene.Index.DirectoryReader[] readers = new Org.Apache.Lucene.Index.DirectoryReader[numReaders];
        for (int i = 0; i < numReaders; i++)
            readers[i] = DirectoryReader.Open(dir);
        TestUtil.AddIndexesSlowly(destWriter, readers);
        destWriter.Commit();
        // verify no docs were added
        using (IndexReader reader = DirectoryReader.Open(destDir))
        {
            AssertEquals(initialDocs, reader.NumDocs());
        }

        // verify no merges were triggered
        AssertEquals(0, ms.addIndexesMerges);
        destWriter.Dispose();
        for (int i = 0; i < numReaders; i++)
            readers[i].Dispose();
        destDir.Dispose();
        dir.Dispose();
    }

    public virtual void TestCascadingMergesTriggered()
    {
        ConcurrentAddIndexesMergePolicy mp = new ConcurrentAddIndexesMergePolicy();
        CountingSerialMergeScheduler ms = new CountingSerialMergeScheduler();
        AddIndexesWithReadersSetup c = new AddIndexesWithReadersSetup(ms, mp);
        TestUtil.AddIndexesSlowly(c.destWriter, c.readers);
        AssertTrue(ms.explicitMerges > 0);
        c.CloseAll();
    }

    public virtual void TestAddIndexesHittingMaxDocsLimit()
    {
        int writerMaxDocs = 15;
        IndexWriter.SetMaxDocs(writerMaxDocs);
        // create destination writer
        Org.Apache.Lucene.Store.Directory destDir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergePolicy(new ConcurrentAddIndexesMergePolicy());
        CountingSerialMergeScheduler ms = new CountingSerialMergeScheduler();
        iwc.SetMergeScheduler(ms);
        Org.Apache.Lucene.Index.IndexWriter destWriter = new Org.Apache.Lucene.Index.IndexWriter(destDir, iwc);
        for (int i = 0; i < writerMaxDocs; i++)
            AddDoc(destWriter);
        destWriter.Commit();
        // create readers to add
        Org.Apache.Lucene.Store.Directory dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 10; i++)
            AddDoc(writer);
        writer.Dispose();
        int numReaders = 20;
        Org.Apache.Lucene.Index.DirectoryReader[] readers = new Org.Apache.Lucene.Index.DirectoryReader[numReaders];
        for (int i = 0; i < numReaders; i++)
            readers[i] = DirectoryReader.Open(dir);
        bool success = false;
        try
        {
            TestUtil.AddIndexesSlowly(destWriter, readers);
            success = true;
        }
        catch (ArgumentException e)
        {
            AssertTrue(e.GetMessage().Contains("number of documents in the index cannot exceed " + writerMaxDocs));
        }

        AssertFalse(success);
        // verify no docs were added
        destWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(destDir))
        {
            AssertEquals(writerMaxDocs, reader.NumDocs());
        }

        destWriter.Dispose();
        for (int i = 0; i < numReaders; i++)
            readers[i].Dispose();
        destDir.Dispose();
        dir.Dispose();
    }

    private abstract class RunAddIndexesThreads
    {
        internal Org.Apache.Lucene.Store.Directory dir, dir2;
        internal static readonly int NUM_INIT_DOCS = 17;
        internal Org.Apache.Lucene.Index.IndexWriter writer2;
        internal readonly IList<Exception> failures = new List();
        internal volatile bool didClose;
        internal readonly Org.Apache.Lucene.Index.DirectoryReader[] readers;
        internal readonly int NUM_COPY;
        internal readonly ThreadWrapper[] threads;
        public RunAddIndexesThreads(int numCopy)
        {
            NUM_COPY = numCopy;
            dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
            for (int i = 0; i < NUM_INIT_DOCS; i++)
                this.pclass.AddDoc(writer);
            writer.Dispose();
            dir2 = NewDirectory();
            MergePolicy mp = new ConcurrentAddIndexesMergePolicy();
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            iwc.SetMergePolicy(mp);
            writer2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc);
            writer2.Commit();
            readers = new Org.Apache.Lucene.Index.DirectoryReader[NUM_COPY];
            for (int i = 0; i < NUM_COPY; i++)
                readers[i] = DirectoryReader.Open(dir);
            int numThreads = TEST_NIGHTLY ? 5 : 2;
            threads = new ThreadWrapper[numThreads];
        }

        internal virtual void LaunchThreads(int numIter)
        {
            for (int i = 0; i < threads.Length; i++)
            {
                threads[i] = new AnonymousThreadWrapper(this, numIter);
            }

            foreach (ThreadWrapper thread in threads)
            {
                thread.Start();
            }
        }

        private sealed class AnonymousThreadWrapper : ThreadWrapper
        {
            public void Run()
            {
                try
                {
                    Org.Apache.Lucene.Store.Directory[] dirs = new Org.Apache.Lucene.Store.Directory[this.pclass.NUM_COPY];
                    for (int k = 0; k < this.pclass.NUM_COPY; k++)
                        dirs[k] = new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(this.pclass.dir));
                    int j = 0;
                    while (true)
                    {
                        // System.out.println(Thread.currentThread().getName() + ": iter j=" + j);
                        if (numIter > 0 && j == numIter)
                            break;
                        this.pclass.DoBody(j++, dirs);
                    }
                }
                catch (Exception t)
                {
                    this.pclass.Handle(t);
                }
            }

            private readonly RunAddIndexesThreads pclass;
            private readonly int numIter;
            public AnonymousThreadWrapper(RunAddIndexesThreads pclass, int numIter)
            {
                this.pclass = pclass;
                this.numIter = numIter;
            }
        }

        internal virtual void JoinThreads()
        {
            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }
        }

        internal virtual void Dispose(bool doWait)
        {
            didClose = true;
            if (doWait == false)
            {
                writer2.Rollback();
            }
            else
            {
                writer2.Dispose();
            }
        }

        internal virtual void CloseDir()
        {
            for (int i = 0; i < NUM_COPY; i++)
                readers[i].Dispose();
            dir2.Dispose();
        }

        internal abstract void DoBody(int j, Org.Apache.Lucene.Store.Directory[] dirs);
        internal abstract void Handle(Exception t);
        private readonly TestAddIndexes pclass;
    }

    private class CommitAndAddIndexes : RunAddIndexesThreads
    {
        public CommitAndAddIndexes(int numCopy) : base(numCopy)
        {
        }

        internal override void Handle(Exception t)
        {
            t.PrintStackTrace(System.@out);
            lock (failures)
            {
                failures.Add(t);
            }
        }

        internal override void DoBody(int j, Org.Apache.Lucene.Store.Directory[] dirs)
        {
            switch (j % 5)
            {
                case 0:
                    if (VERBOSE)
                    {
                        System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: addIndexes(Dir[]) then full merge");
                    }

                    writer2.AddIndexes(dirs);
                    try
                    {
                        writer2.ForceMerge(1);
                    }
                    catch (System.IO.IOException ioe)
                    {
                        if (ioe.GetCause() is MergePolicy.MergeAbortedException)
                        {
                        }
                        else
                        {
                            throw ioe;
                        }
                    }

                    break;
                case 1:
                    if (VERBOSE)
                    {
                        System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: addIndexes(Dir[])");
                    }

                    writer2.AddIndexes(dirs);
                    break;
                case 2:
                    if (VERBOSE)
                    {
                        System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: addIndexes(LeafReader[])");
                    }

                    TestUtil.AddIndexesSlowly(writer2, readers);
                    break;
                case 3:
                    if (VERBOSE)
                    {
                        System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: addIndexes(Dir[]) then maybeMerge");
                    }

                    writer2.AddIndexes(dirs);
                    writer2.MaybeMerge();
                    break;
                case 4:
                    if (VERBOSE)
                    {
                        System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: commit");
                    }

                    writer2.Commit();
            }
        }
    }

    // LUCENE-1335: test simultaneous addIndexes & commits
    // from multiple threads
    public virtual void TestAddIndexesWithThreads()
    {
        int NUM_ITER = TEST_NIGHTLY ? 15 : 5;
        int NUM_COPY = 3;
        CommitAndAddIndexes c = new CommitAndAddIndexes(NUM_COPY);
        c.LaunchThreads(NUM_ITER);
        for (int i = 0; i < 100; i++)
            AddDoc(c.writer2);
        c.JoinThreads();
        int expectedNumDocs = 100 + NUM_COPY * (4 * NUM_ITER / 5) * c.threads.Length * RunAddIndexesThreads.NUM_INIT_DOCS;
        AssertEquals("expected num docs don't match - failures: " + c.failures, expectedNumDocs, c.writer2.GetDocStats().numDocs);
        c.Dispose(true);
        AssertTrue("found unexpected failures: " + c.failures, c.failures.IsEmpty());
        IndexReader reader = DirectoryReader.Open(c.dir2);
        AssertEquals(expectedNumDocs, reader.NumDocs());
        reader.Dispose();
        c.CloseDir();
    }

    private class CommitAndAddIndexes2 : CommitAndAddIndexes
    {
        public CommitAndAddIndexes2(int numCopy) : base(numCopy)
        {
        }

        internal override void Handle(Exception t)
        {
            if (!(t is ObjectDisposedException) && !(t is NullReferenceException))
            {
                t.PrintStackTrace(System.@out);
                lock (failures)
                {
                    failures.Add(t);
                }
            }
        }
    }

    // LUCENE-1335: test simultaneous addIndexes & close
    public virtual void TestAddIndexesWithClose()
    {
        int NUM_COPY = 3;
        CommitAndAddIndexes2 c = new CommitAndAddIndexes2(NUM_COPY);
        // c.writer2.setInfoStream(System.out);
        c.LaunchThreads(-1);
        // Close w/o first stopping/joining the threads
        c.Dispose(true);
        c.JoinThreads();
        c.CloseDir();
        AssertTrue(c.failures.Count == 0);
    }

    private class CommitAndAddIndexes3 : RunAddIndexesThreads
    {
        public CommitAndAddIndexes3(int numCopy) : base(numCopy)
        {
        }

        internal override void DoBody(int j, Org.Apache.Lucene.Store.Directory[] dirs)
        {
            switch (j % 5)
            {
                case 0:
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: " + Thread.CurrentThread().GetName() + ": addIndexes + full merge");
                    }

                    writer2.AddIndexes(dirs);
                    writer2.ForceMerge(1);
                    break;
                case 1:
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: " + Thread.CurrentThread().GetName() + ": addIndexes");
                    }

                    writer2.AddIndexes(dirs);
                    break;
                case 2:
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: " + Thread.CurrentThread().GetName() + ": addIndexes(LR[])");
                    }

                    TestUtil.AddIndexesSlowly(writer2, readers);
                    break;
                case 3:
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: " + Thread.CurrentThread().GetName() + ": full merge");
                    }

                    writer2.ForceMerge(1);
                    break;
                case 4:
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: " + Thread.CurrentThread().GetName() + ": commit");
                    }

                    writer2.Commit();
            }
        }

        internal override void Handle(Exception t)
        {
            bool report = true;
            if (t is ObjectDisposedException || t is MergePolicy.MergeAbortedException || t is NullReferenceException)
            {
                report = !didClose;
            }
            else if (t is FileNotFoundException || t is System.IO.FileNotFoundException)
            {
                report = !didClose;
            }
            else if (t is System.IO.IOException)
            {
                Exception t2 = t.GetCause();
                if (t2 is MergePolicy.MergeAbortedException)
                {
                    report = !didClose;
                }
            }

            if (report)
            {
                t.PrintStackTrace(System.@out);
                lock (failures)
                {
                    failures.Add(t);
                }
            }
        }
    }

    // LUCENE-1335: test simultaneous addIndexes & close
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestAddIndexesWithCloseNoWait()
    {
        int NUM_COPY = 50;
        CommitAndAddIndexes3 c = new CommitAndAddIndexes3(NUM_COPY);
        c.LaunchThreads(-1);
        Thread.Sleep(TestUtil.NextInt(Random(), 10, 500));
        // Close w/o first stopping/joining the threads
        if (VERBOSE)
        {
            System.@out.Println("TEST: now close(false)");
        }

        c.Dispose(false);
        c.JoinThreads();
        if (VERBOSE)
        {
            System.@out.Println("TEST: done join threads");
        }

        c.CloseDir();
        AssertTrue(c.failures.Count == 0);
    }

    // LUCENE-1335: test simultaneous addIndexes & close
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestAddIndexesWithRollback()
    {
        int NUM_COPY = TEST_NIGHTLY ? 50 : 5;
        CommitAndAddIndexes3 c = new CommitAndAddIndexes3(NUM_COPY);
        c.LaunchThreads(-1);
        Thread.Sleep(TestUtil.NextInt(Random(), 10, 500));
        // Close w/o first stopping/joining the threads
        if (VERBOSE)
        {
            System.@out.Println("TEST: now force rollback");
        }

        c.didClose = true;
        MergeScheduler ms = c.writer2.GetConfig().GetMergeScheduler();
        c.writer2.Rollback();
        c.JoinThreads();
        if (ms is ConcurrentMergeScheduler)
        {
            AssertEquals(0, ((ConcurrentMergeScheduler)(ms)).MergeThreadCount());
        }

        c.CloseDir();
        AssertTrue(c.failures.Count == 0);
    }

    // LUCENE-2996: tests that addIndexes(IndexReader) applies existing deletes correctly.
    public virtual void TestExistingDeletes()
    {
        Org.Apache.Lucene.Store.Directory[] dirs = new Org.Apache.Lucene.Store.Directory[2];
        for (int i = 0; i < dirs.Length; i++)
        {
            dirs[i] = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dirs[i], conf);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "myid", Field.Store.NO));
            writer.AddDocument(doc);
            writer.Dispose();
        }

        Org.Apache.Lucene.Index.IndexWriterConfig conf = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dirs[0], conf);
        // Now delete the document
        writer.DeleteDocuments(new Term("id", "myid"));
        using (Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dirs[1]))
        {
            TestUtil.AddIndexesSlowly(writer, r);
        }

        writer.Commit();
        AssertEquals("Documents from the incoming index should not have been deleted", 1, writer.GetDocStats().numDocs);
        writer.Dispose();
        foreach (Org.Apache.Lucene.Store.Directory dir in dirs)
        {
            dir.Dispose();
        }
    }

    // just like addDocs but with ID, starting from docStart
    private void AddDocsWithID(Org.Apache.Lucene.Index.IndexWriter writer, int numDocs, int docStart)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "aaa", Field.Store.NO));
            doc.Add(NewTextField("id", "" + (docStart + i), Field.Store.YES));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.AddDocument(doc);
        }
    }

    public virtual void TestSimpleCaseCustomCodec()
    {
        // main directory
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // two auxiliary directories
        Org.Apache.Lucene.Store.Directory aux = NewDirectory();
        Org.Apache.Lucene.Store.Directory aux2 = NewDirectory();
        Codec codec = new CustomPerFieldCodec();
        Org.Apache.Lucene.Index.IndexWriter writer = null;
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetCodec(codec));
        // add 100 documents
        AddDocsWithID(writer, 100, 0);
        AssertEquals(100, writer.GetDocStats().maxDoc);
        writer.Commit();
        writer.Dispose();
        TestUtil.CheckIndex(dir);
        writer = NewWriter(aux, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetCodec(codec).SetMaxBufferedDocs(10).SetMergePolicy(NewLogMergePolicy(false)));
        // add 40 documents in separate files
        AddDocs(writer, 40);
        AssertEquals(40, writer.GetDocStats().maxDoc);
        writer.Commit();
        writer.Dispose();
        writer = NewWriter(aux2, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetCodec(codec));
        // add 40 documents in compound files
        AddDocs2(writer, 50);
        AssertEquals(50, writer.GetDocStats().maxDoc);
        writer.Commit();
        writer.Dispose();
        // test doc count before segments are merged
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetCodec(codec));
        AssertEquals(100, writer.GetDocStats().maxDoc);
        writer.AddIndexes(aux, aux2);
        AssertEquals(190, writer.GetDocStats().maxDoc);
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
        aux2.Dispose();
    }

    private sealed class CustomPerFieldCodec : AssertingCodec
    {
        private readonly PostingsFormat directFormat = PostingsFormat.ForName("Direct");
        private readonly PostingsFormat defaultFormat = TestUtil.GetDefaultPostingsFormat();
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            if (field.Equals("id"))
            {
                return directFormat;
            }
            else
            {
                return defaultFormat;
            }
        }
    }

    // LUCENE-2790: tests that the non CFS files were deleted by addIndexes
    public virtual void TestNonCFSLeftovers()
    {
        Org.Apache.Lucene.Store.Directory[] dirs = new Org.Apache.Lucene.Store.Directory[2];
        for (int i = 0; i < dirs.Length; i++)
        {
            dirs[i] = new ByteBuffersDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dirs[i], new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            FieldType customType = new FieldType(TextField.TYPE_STORED);
            customType.SetStoreTermVectors(true);
            d.Add(new Org.Apache.Lucene.Document.Field("c", "v", customType));
            w.AddDocument(d);
            w.Dispose();
        }

        Org.Apache.Lucene.Index.DirectoryReader[] readers = new Org.Apache.Lucene.Index.DirectoryReader[]
        {
            DirectoryReader.Open(dirs[0]),
            DirectoryReader.Open(dirs[1])
        };
        MockDirectoryWrapper dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        Org.Apache.Lucene.Index.IndexWriterConfig conf = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(true));
        MergePolicy lmp = conf.GetMergePolicy();
        // Force creation of CFS:
        lmp.SetNoCFSRatio(1.0);
        lmp.SetMaxCFSSegmentSizeMB(Double.POSITIVE_INFINITY);
        Org.Apache.Lucene.Index.IndexWriter w3 = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        TestUtil.AddIndexesSlowly(w3, readers);
        w3.Dispose();
        // we should now see segments_X,
        // _Y.cfs,_Y.cfe, _Z.si
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals("Only one compound segment should exist", 1, sis.Count);
        AssertTrue(sis.Info(0).info.GetUseCompoundFile());
        dir.Dispose();
    }

    private sealed class UnRegisteredCodec : FilterCodec
    {
        public UnRegisteredCodec() : base("NotRegistered", TestUtil.GetDefaultCodec())
        {
        }
    }

    /*
     * simple test that ensures we getting expected exceptions
     */
    public virtual void TestAddIndexMissingCodec()
    {
        BaseDirectoryWrapper toAdd = NewDirectory();
        // Disable checkIndex, else we get an exception because
        // of the unregistered codec:
        toAdd.SetCheckIndexOnClose(false);
        {
            Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.SetCodec(new UnRegisteredCodec());
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(toAdd, conf);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            FieldType customType = new FieldType();
            customType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
            doc.Add(NewField("foo", "bar", customType));
            w.AddDocument(doc);
            w.Dispose();
        }

        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.SetCodec(TestUtil.AlwaysPostingsFormat(new DirectPostingsFormat()));
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                w.AddIndexes(toAdd);
            }));
            w.Dispose();
            IndexReader open = DirectoryReader.Open(dir);
            AssertEquals(0, open.NumDocs());
            open.Dispose();
            dir.Dispose();
        }

        ExpectThrows(typeof(ArgumentException), (() =>
        {
            DirectoryReader.Open(toAdd);
        }));
        toAdd.Dispose();
    }

    // LUCENE-3575
    public virtual void TestFieldNamesChanged()
    {
        Org.Apache.Lucene.Store.Directory d1 = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d1);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("f1", "doc1 field1", Field.Store.YES));
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        w.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader r1 = w.GetReader();
        w.Dispose();
        Org.Apache.Lucene.Store.Directory d2 = NewDirectory();
        w = new RandomIndexWriter(Random(), d2);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("f2", "doc2 field2", Field.Store.YES));
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        w.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader r2 = w.GetReader();
        w.Dispose();
        Org.Apache.Lucene.Store.Directory d3 = NewDirectory();
        w = new RandomIndexWriter(Random(), d3);
        TestUtil.AddIndexesSlowly(w.w, r1, r2);
        r1.Dispose();
        d1.Dispose();
        r2.Dispose();
        d2.Dispose();
        IndexReader r3 = w.GetReader();
        w.Dispose();
        AssertEquals(2, r3.NumDocs());
        StoredFields storedFields = r3.StoredFields();
        for (int docID = 0; docID < 2; docID++)
        {
            Org.Apache.Lucene.Document.Document d = storedFields.Document(docID);
            if (d["id"].Equals("1"))
            {
                AssertEquals("doc1 field1", d["f1"]);
            }
            else
            {
                AssertEquals("doc2 field2", d["f2"]);
            }
        }

        r3.Dispose();
        d3.Dispose();
    }

    public virtual void TestAddEmpty()
    {
        Org.Apache.Lucene.Store.Directory d1 = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d1);
        w.AddIndexes(new CodecReader[0]);
        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader dr = DirectoryReader.Open(d1);
        foreach (LeafReaderContext ctx in dr.Leaves())
        {
            AssertTrue("empty segments should be dropped by addIndexes", ctx.Reader().MaxDoc() > 0);
        }

        dr.Dispose();
        d1.Dispose();
    }

    // Currently it's impossible to end up with a segment with all documents
    // deleted, as such segments are dropped. Still, to validate that addIndexes
    // works with such segments, or readers that end up in such state, we fake an
    // all deleted segment.
    public virtual void TestFakeAllDeleted()
    {
        Org.Apache.Lucene.Store.Directory src = NewDirectory(), dest = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), src);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        LeafReader allDeletedReader = new AllDeletedFilterReader(w.GetReader().Leaves()[0].Reader());
        w.Dispose();
        w = new RandomIndexWriter(Random(), dest);
        w.AddIndexes(SlowCodecReaderWrapper.Wrap(allDeletedReader));
        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader dr = DirectoryReader.Open(src);
        foreach (LeafReaderContext ctx in dr.Leaves())
        {
            AssertTrue("empty segments should be dropped by addIndexes", ctx.Reader().MaxDoc() > 0);
        }

        dr.Dispose();
        allDeletedReader.Dispose();
        src.Dispose();
        dest.Dispose();
    }

    /// <summary>
    /// Make sure an open IndexWriter on an incoming Directory causes a LockObtainFailedException
    /// </summary>
    public virtual void TestLocksBlock()
    {
        Org.Apache.Lucene.Store.Directory src = NewDirectory();
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), src);
        w1.AddDocument(new Org.Apache.Lucene.Document.Document());
        w1.Commit();
        Org.Apache.Lucene.Store.Directory dest = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dest, iwc);
        ExpectThrows(typeof(LockObtainFailedException), (() =>
        {
            w2.AddIndexes(src);
        }));
        w1.Dispose();
        w2.Dispose();
        IOUtils.Dispose(src, dest);
    }

    public virtual void TestIllegalIndexSortChange1()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.SetIndexSort(new Sort(new SortField("foo", SortField.Type.INT)));
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), dir1, iwc1);
        w1.AddDocument(new Org.Apache.Lucene.Document.Document());
        w1.Commit();
        w1.AddDocument(new Org.Apache.Lucene.Document.Document());
        w1.Commit();
        // so the index sort is in fact burned into the index:
        w1.ForceMerge(1);
        w1.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.SetIndexSort(new Sort(new SortField("foo", SortField.Type.STRING)));
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dir2, iwc2);
        string message = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w2.AddIndexes(dir1);
        })).GetMessage();
        AssertEquals("cannot change index sort from <int: \"foo\"> to <string: \"foo\">", message);
        IOUtils.Dispose(dir1, w2, dir2);
    }

    public virtual void TestIllegalIndexSortChange2()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.SetIndexSort(new Sort(new SortField("foo", SortField.Type.INT)));
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), dir1, iwc1);
        w1.AddDocument(new Org.Apache.Lucene.Document.Document());
        w1.Commit();
        w1.AddDocument(new Org.Apache.Lucene.Document.Document());
        w1.Commit();
        // so the index sort is in fact burned into the index:
        w1.ForceMerge(1);
        w1.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.SetIndexSort(new Sort(new SortField("foo", SortField.Type.STRING)));
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dir2, iwc2);
        IndexReader r1 = DirectoryReader.Open(dir1);
        string message = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w2.AddIndexes((SegmentReader)(GetOnlyLeafReader(r1)));
        })).GetMessage();
        AssertEquals("cannot change index sort from <int: \"foo\"> to <string: \"foo\">", message);
        IOUtils.Dispose(r1, dir1, w2, dir2);
    }

    public virtual void TestAddIndexesDVUpdateSameSegmentName()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, iwc1);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        w1.AddDocument(doc);
        w1.Flush();
        w1.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField("soft_delete", 1));
        w1.Commit();
        w1.Dispose();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc2);
        w2.AddIndexes(dir1);
        w2.Commit();
        w2.Dispose();
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now open w3");
        }

        Org.Apache.Lucene.Index.IndexWriterConfig iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        if (VERBOSE)
        {
            iwc3.SetInfoStream(System.@out);
        }

        Org.Apache.Lucene.Index.IndexWriter w3 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc3);
        w3.Dispose();
        iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        w3 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc3);
        w3.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestAddIndexesDVUpdateNewSegmentName()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, iwc1);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        w1.AddDocument(doc);
        w1.Flush();
        w1.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField("soft_delete", 1));
        w1.Commit();
        w1.Dispose();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc2);
        w2.AddDocument(new Org.Apache.Lucene.Document.Document());
        w2.Commit();
        w2.AddIndexes(dir1);
        w2.Commit();
        w2.Dispose();
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now open w3");
        }

        Org.Apache.Lucene.Index.IndexWriterConfig iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        if (VERBOSE)
        {
            iwc3.SetInfoStream(System.@out);
        }

        Org.Apache.Lucene.Index.IndexWriter w3 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc3);
        w3.Dispose();
        iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        w3 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc3);
        w3.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestAddIndicesWithSoftDeletes()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random())).SetSoftDeletesField("soft_delete");
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, iwc1);
        for (int i = 0; i < 30; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int docID = Random().NextInt(5);
            doc.Add(new StringField("id", "" + docID, Field.Store.YES));
            writer.SoftUpdateDocument(new Term("id", "" + docID), doc, new NumericDocValuesField("soft_delete", 1));
            if (Random().NextBoolean())
            {
                writer.Flush();
            }
        }

        writer.Commit();
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir1);
        // wrappedReader filters out soft deleted docs
        Org.Apache.Lucene.Index.DirectoryReader wrappedReader = new SoftDeletesDirectoryReaderWrapper(reader, "soft_delete");
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        int numDocs = reader.NumDocs();
        int maxDoc = reader.MaxDoc();
        AssertEquals(numDocs, maxDoc);
        iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random())).SetSoftDeletesField("soft_delete");
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc1);
        CodecReader[] readers = new CodecReader[reader.Leaves().Count];
        for (int i = 0; i < readers.Length; i++)
        {
            readers[i] = (CodecReader)(reader.Leaves()[i].Reader());
        }

        writer.AddIndexes(readers);
        AssertEquals(wrappedReader.NumDocs(), writer.GetDocStats().numDocs);
        AssertEquals(maxDoc, writer.GetDocStats().maxDoc);
        writer.Commit();
        int softDeleteCount = writer.CloneSegmentInfos().AsList().Stream().MapToInt(SegmentCommitInfo.GetSoftDelCount()).Sum();
        AssertEquals(maxDoc - wrappedReader.NumDocs(), softDeleteCount);
        writer.Dispose();
        Org.Apache.Lucene.Store.Directory dir3 = NewDirectory();
        iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random())).SetSoftDeletesField("soft_delete");
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir3, iwc1);
        // Resize as some fully deleted sub-readers might be dropped in the wrappedReader
        readers = new CodecReader[(wrappedReader.Leaves().Count)];
        for (int i = 0; i < readers.Length; i++)
        {
            readers[i] = (CodecReader)(wrappedReader.Leaves()[i].Reader());
        }

        writer.AddIndexes(readers);
        AssertEquals(wrappedReader.NumDocs(), writer.GetDocStats().numDocs);
        // soft deletes got filtered out when wrappedReader(s) were added.
        AssertEquals(wrappedReader.NumDocs(), writer.GetDocStats().maxDoc);
        IOUtils.Dispose(reader, writer, dir3, dir2, dir1);
    }

    public virtual void TestAddIndicesWithBlocks()
    {
        bool[] addHasBlocksPerm = new[]
        {
            true,
            true,
            false,
            false
        };
        bool[] baseHasBlocksPerm = new[]
        {
            true,
            false,
            true,
            false
        };
        for (int perm = 0; perm < addHasBlocksPerm.Length; perm++)
        {
            bool addHasBlocks = addHasBlocksPerm[perm];
            bool baseHasBlocks = baseHasBlocksPerm[perm];
            using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
            {
                using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
                {
                    int numBlocks = Random().NextInt(1, 10);
                    for (int i = 0; i < numBlocks; i++)
                    {
                        int numDocs = baseHasBlocks ? Random().NextInt(2, 10) : 1;
                        IList<Org.Apache.Lucene.Document.Document> docs = new List();
                        for (int j = 0; j < numDocs; j++)
                        {
                            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                            int value = Random().NextInt(5);
                            doc.Add(new StringField("value", "" + value, Field.Store.YES));
                            docs.Add(doc);
                        }

                        writer.AddDocuments(docs);
                    }

                    writer.Commit();
                }

                using (Org.Apache.Lucene.Store.Directory addDir = NewDirectory())
                {
                    int numBlocks = Random().NextInt(1, 10);
                    using (RandomIndexWriter writer = new RandomIndexWriter(Random(), addDir))
                    {
                        for (int i = 0; i < numBlocks; i++)
                        {
                            int numDocs = addHasBlocks ? Random().NextInt(2, 10) : 1;
                            IList<Org.Apache.Lucene.Document.Document> docs = new List();
                            for (int j = 0; j < numDocs; j++)
                            {
                                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                                int value = Random().NextInt(5);
                                doc.Add(new StringField("value", "" + value, Field.Store.YES));
                                docs.Add(doc);
                            }

                            writer.AddDocuments(docs);
                        }

                        writer.Commit();
                    }

                    using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
                    {
                        if (Random().NextBoolean())
                        {
                            writer.AddIndexes(addDir);
                        }
                        else
                        {
                            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(addDir))
                            {
                                CodecReader[] readers = new CodecReader[(reader.Leaves().Count)];
                                for (int i = 0; i < readers.Length; i++)
                                {
                                    readers[i] = (CodecReader)(reader.Leaves()[i].Reader());
                                }

                                writer.AddIndexes(readers);
                            }
                        }

                        writer.ForceMerge(1, true);
                    }

                    using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                    {
                        SegmentReader codecReader = (SegmentReader)(reader.Leaves()[0].Reader());
                        AssertEquals(1, reader.Leaves().Count);
                        if (addHasBlocks || baseHasBlocks)
                        {
                            AssertTrue("addHasBlocks: " + addHasBlocks + " baseHasBlocks: " + baseHasBlocks, codecReader.GetSegmentInfo().info.GetHasBlocks());
                        }
                        else
                        {
                            AssertFalse(codecReader.GetSegmentInfo().info.GetHasBlocks());
                        }
                    }
                }
            }
        }
    }

    public virtual void TestSetDiagnostics()
    {
        MergePolicy myMergePolicy = new AnonymousFilterMergePolicy(NewLogMergePolicy(4));
        Org.Apache.Lucene.Store.Directory sourceDir = NewDirectory();
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(sourceDir, NewIndexWriterConfig()))
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            w.AddDocument(doc);
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(sourceDir);
        CodecReader codecReader = SlowCodecReaderWrapper.Wrap(reader.Leaves()[0].Reader());
        Org.Apache.Lucene.Store.Directory targetDir = NewDirectory();
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(targetDir, NewIndexWriterConfig().SetMergePolicy(myMergePolicy)))
        {
            w.AddIndexes(codecReader);
        }

        SegmentInfos si = SegmentInfos.ReadLatestCommit(targetDir);
        AssertNotEquals(0, si.Count);
        foreach (SegmentCommitInfo sci in si)
        {
            AssertEquals(IndexWriter.SOURCE_ADDINDEXES_READERS, sci.info.GetDiagnostics()[IndexWriter.SOURCE]);
            AssertEquals("my_merge_policy", sci.info.GetDiagnostics()["merge_policy"]);
        }

        reader.Dispose();
        targetDir.Dispose();
        sourceDir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneIndexMergePolicyOneMerge : Org.Apache.Lucene.Index.MergePolicy.OneMerge
    {
        public override void SetMergeInfo(SegmentCommitInfo info)
        {
            base.SetMergeInfo(info);
            info.info.AddDiagnostics(Collections.SingletonMap("merge_policy", "my_merge_policy"));
        }
    }

    private sealed class AnonymousFilterMergePolicy : FilterMergePolicy
    {
        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
        {
            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec = base.FindMerges(readers);
            if (spec == null)
            {
                return null;
            }

            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification newSpec = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
            foreach (Org.Apache.Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
            {
                newSpec.Add(new AnonymousOrgApacheLuceneIndexMergePolicyOneMerge(merge));
            }

            return newSpec;
        }
    }

    public virtual void TestIllegalParentDocChange()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.SetParentField("foobar");
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), dir1, iwc1);
        Org.Apache.Lucene.Document.Document parent = new Org.Apache.Lucene.Document.Document();
        w1.AddDocuments(Arrays.AsList(new Org.Apache.Lucene.Document.Document(), new Org.Apache.Lucene.Document.Document(), parent));
        w1.Commit();
        w1.AddDocuments(Arrays.AsList(new Org.Apache.Lucene.Document.Document(), new Org.Apache.Lucene.Document.Document(), parent));
        w1.Commit();
        // so the index sort is in fact burned into the index:
        w1.ForceMerge(1);
        w1.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.SetParentField("foo");
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dir2, iwc2);
        IndexReader r1 = DirectoryReader.Open(dir1);
        string message = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w2.AddIndexes((SegmentReader)(GetOnlyLeafReader(r1)));
        })).GetMessage();
        AssertEquals("can't add field [foobar] as parent document field; this IndexWriter is configured with [foo] as parent document field", message);
        message = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w2.AddIndexes(dir1);
        })).GetMessage();
        AssertEquals("can't add field [foobar] as parent document field; this IndexWriter is configured with [foo] as parent document field", message);
        Org.Apache.Lucene.Store.Directory dir3 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc3.SetParentField("foobar");
        RandomIndexWriter w3 = new RandomIndexWriter(Random(), dir3, iwc3);
        w3.AddIndexes((SegmentReader)(GetOnlyLeafReader(r1)));
        w3.AddIndexes(dir1);
        IOUtils.Dispose(r1, dir1, w2, dir2, w3, dir3);
    }

    public virtual void TestIllegalNonParentField()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), dir1, iwc1);
        Org.Apache.Lucene.Document.Document parent = new Org.Apache.Lucene.Document.Document();
        parent.Add(new StringField("foo", "XXX", Field.Store.NO));
        w1.AddDocument(parent);
        w1.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.SetParentField("foo");
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dir2, iwc2);
        IndexReader r1 = DirectoryReader.Open(dir1);
        string message = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w2.AddIndexes((SegmentReader)(GetOnlyLeafReader(r1)));
        })).GetMessage();
        AssertEquals("can't add [foo] as non parent document field; this IndexWriter is configured with [foo] as parent document field", message);
        message = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w2.AddIndexes(dir1);
        })).GetMessage();
        AssertEquals("can't add [foo] as non parent document field; this IndexWriter is configured with [foo] as parent document field", message);
        IOUtils.Dispose(r1, dir1, w2, dir2);
    }
}