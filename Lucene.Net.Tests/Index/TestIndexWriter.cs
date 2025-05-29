using static Org.Apache.Lucene.Tests.Index.DocHelper;
using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Simpletext;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Mockfile;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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
public class TestIndexWriter : LuceneTestCase
{
    private static readonly FieldType storedTextType = new FieldType(TextField.TYPE_NOT_STORED);
    public virtual void TestDocCount()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer;
        IndexReader reader;
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // add 100 documents
        for (int i = 0; i < 100; i++)
        {
            AddDocWithIndex(writer, i);
            if (Random().NextBoolean())
            {
                writer.Commit();
            }
        }

        IndexWriter.DocStats docStats = writer.GetDocStats();
        AssertEquals(100, docStats.maxDoc);
        AssertEquals(100, docStats.numDocs);
        writer.Dispose();
        // delete 40 documents
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new AnonymousFilterMergePolicy(NoMergePolicy.INSTANCE)));
        for (int i = 0; i < 40; i++)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
            if (Random().NextBoolean())
            {
                writer.Commit();
            }
        }

        writer.Flush();
        docStats = writer.GetDocStats();
        AssertEquals(100, docStats.maxDoc);
        AssertEquals(60, docStats.numDocs);
        writer.Dispose();
        reader = DirectoryReader.Open(dir);
        AssertEquals(60, reader.NumDocs());
        reader.Dispose();
        // merge the index down and check that the new doc count is correct
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AssertEquals(60, writer.GetDocStats().numDocs);
        writer.ForceMerge(1);
        docStats = writer.GetDocStats();
        AssertEquals(60, docStats.maxDoc);
        AssertEquals(60, docStats.numDocs);
        writer.Dispose();
        // check that the index reader gives the same numbers.
        reader = DirectoryReader.Open(dir);
        AssertEquals(60, reader.MaxDoc());
        AssertEquals(60, reader.NumDocs());
        reader.Dispose();
        // make sure opening a new index for create over this existing one works correctly:
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE));
        docStats = writer.GetDocStats();
        AssertEquals(0, docStats.maxDoc);
        AssertEquals(0, docStats.numDocs);
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousFilterMergePolicy : FilterMergePolicy
    {
        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            return true;
        }
    }

    internal static void AddDoc(Org.Apache.Lucene.Index.IndexWriter writer)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        writer.AddDocument(doc);
    }

    internal static void AddDocWithIndex(Org.Apache.Lucene.Index.IndexWriter writer, int index)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewField("content", "aaa " + index, storedTextType));
        doc.Add(NewField("id", "" + index, storedTextType));
        writer.AddDocument(doc);
    }

    // TODO: we have the logic in MDW to do this check, and it's better, because it knows about files
    //   it tried to delete but couldn't: we should replace this!!!!
    public static void AssertNoUnreferencedFiles(Org.Apache.Lucene.Store.Directory dir, string message)
    {
        string[] startFiles = dir.ListAll();
        new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))).Rollback();
        string[] endFiles = dir.ListAll();
        DummyArrays.Sort(startFiles);
        DummyArrays.Sort(endFiles);
        if (!Arrays.Equals(startFiles, endFiles))
        {
            Fail(message + ": before delete:\n    " + String.Join("\n    ", startFiles) + "\n  after delete:\n    " + String.Join("\n    ", endFiles));
        }
    }

    // Make sure we can open an index for create even when a
    // reader holds it open (this fails pre lock-less commits on Windows):
    public virtual void TestCreateWithReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // add one document & close writer
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AddDoc(writer);
        writer.Dispose();
        // now open reader:
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals("should be one document", reader.NumDocs(), 1);
        // now open index for create:
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE));
        AssertEquals("should be zero documents", writer.GetDocStats().maxDoc, 0);
        AddDoc(writer);
        writer.Dispose();
        AssertEquals("should be one document", reader.NumDocs(), 1);
        IndexReader reader2 = DirectoryReader.Open(dir);
        AssertEquals("should be one document", reader2.NumDocs(), 1);
        reader.Dispose();
        reader2.Dispose();
        dir.Dispose();
    }

    public virtual void TestChangesAfterClose()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AddDoc(writer);
        // close
        writer.Dispose();
        ExpectThrows(typeof(ObjectDisposedException), (() => AddDoc(writer)));
        dir.Dispose();
    }

    public virtual void TestIndexNoDocuments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.Commit();
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.MaxDoc());
        AssertEquals(0, reader.NumDocs());
        reader.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        writer.Commit();
        writer.Dispose();
        reader = DirectoryReader.Open(dir);
        AssertEquals(0, reader.MaxDoc());
        AssertEquals(0, reader.NumDocs());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSmallRAMBuffer()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetRAMBufferSizeMB(0.000001).SetMergePolicy(NewLogMergePolicy(10)));
        int lastNumSegments = GetSegmentCount(dir);
        for (int j = 0; j < 9; j++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewField("field", "aaa" + j, storedTextType));
            writer.AddDocument(doc);
            // Verify that with a tiny RAM buffer we see new segment after every doc
            int numSegments = GetSegmentCount(dir);
            AssertTrue(numSegments > lastNumSegments);
            lastNumSegments = numSegments;
        }

        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Returns how many unique segment names are in the directory.
    /// </summary>
    private static int GetSegmentCount(Org.Apache.Lucene.Store.Directory dir)
    {
        HashSet<string> segments = new HashSet();
        foreach (string file in dir.ListAll())
        {
            segments.Add(IndexFileNames.ParseSegmentName(file));
        }

        return segments.Count;
    }

    // Make sure it's OK to change RAM buffer size and maxBufferedDocs in a write session
    public virtual void TestChangingRAMBuffer()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.GetConfig().SetMaxBufferedDocs(10);
        writer.GetConfig().SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        int lastFlushCount = -1;
        for (int j = 1; j < 52; j++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new Org.Apache.Lucene.Document.Field("field", "aaa" + j, storedTextType));
            writer.AddDocument(doc);
            TestUtil.SyncConcurrentMerges(writer);
            int flushCount = writer.GetFlushCount();
            if (j == 1)
                lastFlushCount = flushCount;
            else if (j < 10)
                // No new files should be created
                AssertEquals(flushCount, lastFlushCount);
            else if (10 == j)
            {
                AssertTrue(flushCount > lastFlushCount);
                lastFlushCount = flushCount;
                writer.GetConfig().SetRAMBufferSizeMB(0.000001);
                writer.GetConfig().SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
            }
            else if (j < 20)
            {
                AssertTrue(flushCount > lastFlushCount);
                lastFlushCount = flushCount;
            }
            else if (20 == j)
            {
                writer.GetConfig().SetRAMBufferSizeMB(16);
                writer.GetConfig().SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
                lastFlushCount = flushCount;
            }
            else if (j < 30)
            {
                AssertEquals(flushCount, lastFlushCount);
            }
            else if (30 == j)
            {
                writer.GetConfig().SetRAMBufferSizeMB(0.000001);
                writer.GetConfig().SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
            }
            else if (j < 40)
            {
                AssertTrue(flushCount > lastFlushCount);
                lastFlushCount = flushCount;
            }
            else if (40 == j)
            {
                writer.GetConfig().SetMaxBufferedDocs(10);
                writer.GetConfig().SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
                lastFlushCount = flushCount;
            }
            else if (j < 50)
            {
                AssertEquals(flushCount, lastFlushCount);
                writer.GetConfig().SetMaxBufferedDocs(10);
                writer.GetConfig().SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
            }
            else if (50 == j)
            {
                AssertTrue(flushCount > lastFlushCount);
            }
        }

        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestEnablingNorms()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10));
        // Enable norms for only 1 doc, pre flush
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetOmitNorms(true);
        for (int j = 0; j < 10; j++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            Org.Apache.Lucene.Document.Field f;
            if (j != 8)
            {
                f = NewField("field", "aaa", customType);
            }
            else
            {
                f = NewField("field", "aaa", storedTextType);
            }

            doc.Add(f);
            writer.AddDocument(doc);
        }

        writer.Dispose();
        Term searchTerm = new Term("field", "aaa");
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
        AssertEquals(10, hits.Length);
        reader.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(10));
        // Enable norms for only 1 doc, post flush
        for (int j = 0; j < 27; j++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            Org.Apache.Lucene.Document.Field f;
            if (j != 26)
            {
                f = NewField("field", "aaa", customType);
            }
            else
            {
                f = NewField("field", "aaa", storedTextType);
            }

            doc.Add(f);
            writer.AddDocument(doc);
        }

        writer.Dispose();
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        hits = searcher.Search(new TermQuery(searchTerm), 1000).scoreDocs;
        AssertEquals(27, hits.Length);
        reader.Dispose();
        reader = DirectoryReader.Open(dir);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestHighFreqTerm()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetRAMBufferSizeMB(0.01));
        // Massive doc that has 128 K a's
        StringBuilder b = new StringBuilder(1024 * 1024);
        for (int i = 0; i < 4096; i++)
        {
            b.Append(" a a a a a a a a");
            b.Append(" a a a a a a a a");
            b.Append(" a a a a a a a a");
            b.Append(" a a a a a a a a");
        }

        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        doc.Add(NewField("field", b.ToString(), customType));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.MaxDoc());
        AssertEquals(1, reader.NumDocs());
        Term t = new Term("field", "a");
        AssertEquals(1, reader.DocFreq(t));
        PostingsEnum td = TestUtil.Docs(Random(), reader, "field", NewBytesRef("a"), null, PostingsEnum.FREQS);
        td.NextDoc();
        AssertEquals(128 * 1024, td.Freq());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestFlushWithNoMerging()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(10)));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        doc.Add(NewField("field", "aaa", customType));
        for (int i = 0; i < 19; i++)
            writer.AddDocument(doc);
        writer.Flush(false, true);
        // Since we flushed w/o allowing merging we should now have 10 segments
        AssertEquals(10, writer.GetSegmentCount());
        writer.Dispose();
        dir.Dispose();
    }

    // Make sure we can flush segment w/ norms, then add empty doc (no norms) and flush
    public virtual void TestEmptyDocAfterFlushingRealDoc()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        doc.Add(NewField("field", "aaa", customType));
        writer.AddDocument(doc);
        writer.Commit();
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now add empty doc");
        }

        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(2, reader.NumDocs());
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test that no NullPointerException will be raised, when adding one document with a single, empty
    /// field and term vectors enabled.
    /// </summary>
    public virtual void TestBadSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        document.Add(NewField("tvtest", "", customType));
        iw.AddDocument(document);
        iw.Dispose();
        dir.Dispose();
    }

    // LUCENE-1036
    public virtual void TestMaxThreadPriority()
    {
        int pri = Thread.CurrentThread().GetPriority();
        try
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy());
            ((LogMergePolicy)(conf.GetMergePolicy())).SetMergeFactor(2);
            Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
            Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
            FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
            customType.SetStoreTermVectors(true);
            document.Add(NewField("tvtest", "a b c", customType));
            Thread.CurrentThread().SetPriority(Thread.MAX_PRIORITY);
            for (int i = 0; i < 4; i++)
                iw.AddDocument(document);
            iw.Dispose();
            dir.Dispose();
        }
        finally
        {
            Thread.CurrentThread().SetPriority(pri);
        }
    }

    public virtual void TestVariableSchema()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        for (int i = 0; i < 20; i++)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: iter=" + i);
            }

            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy()));
            // LogMergePolicy lmp = (LogMergePolicy) writer.getConfig().getMergePolicy();
            // lmp.setMergeFactor(2);
            // lmp.setNoCFSRatio(0.0);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string contents = "aa bb cc dd ee ff gg hh ii jj kk";
            FieldType customType = new FieldType(TextField.TYPE_STORED);
            if (i == 7)
            {
                // Add empty docs here
                doc.Add(NewTextField("content3", "", Field.Store.NO));
            }
            else
            {
                FieldType type;
                if (i % 2 == 0)
                {
                    doc.Add(NewField("content4", contents, customType));
                    type = customType;
                }
                else
                {
                    type = TextField.TYPE_NOT_STORED;
                }

                doc.Add(NewTextField("content1", contents, Field.Store.NO));
                doc.Add(NewField("content3", "", customType));
                doc.Add(NewField("content5", "", type));
            }

            for (int j = 0; j < 4; j++)
                writer.AddDocument(doc);
            writer.Dispose();
            if (0 == i % 4)
            {
                writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
                // LogMergePolicy lmp2 = (LogMergePolicy) writer.getConfig().getMergePolicy();
                // lmp2.setNoCFSRatio(0.0);
                writer.ForceMerge(1);
                writer.Dispose();
            }
        }

        dir.Dispose();
    }

    // LUCENE-1084: test unlimited field length
    public virtual void TestUnlimitedMaxFieldLength()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", " a".Repeat(10000) + " x", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        Term t = new Term("field", "x");
        AssertEquals(1, reader.DocFreq(t));
        reader.Dispose();
        dir.Dispose();
    }

    // LUCENE-1179
    public virtual void TestEmptyFieldName()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("", "a b c", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyFieldNameTerms()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("", "a b c", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader subreader = GetOnlyLeafReader(reader);
        Org.Apache.Lucene.Index.TermsEnum te = subreader.Terms("").GetEnumerator();
        AssertEquals(NewBytesRef("a"), te.Next());
        AssertEquals(NewBytesRef("b"), te.Next());
        AssertEquals(NewBytesRef("c"), te.Next());
        AssertNull(te.Next());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyFieldNameWithEmptyTerm()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("", "", Field.Store.NO));
        doc.Add(NewStringField("", "a", Field.Store.NO));
        doc.Add(NewStringField("", "b", Field.Store.NO));
        doc.Add(NewStringField("", "c", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader subreader = GetOnlyLeafReader(reader);
        Org.Apache.Lucene.Index.TermsEnum te = subreader.Terms("").GetEnumerator();
        AssertEquals(NewBytesRef(""), te.Next());
        AssertEquals(NewBytesRef("a"), te.Next());
        AssertEquals(NewBytesRef("b"), te.Next());
        AssertEquals(NewBytesRef("c"), te.Next());
        AssertNull(te.Next());
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class MockIndexWriter : Org.Apache.Lucene.Index.IndexWriter
    {
        public MockIndexWriter(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig conf) : base(dir, conf)
        {
        }

        internal bool afterWasCalled;
        internal bool beforeWasCalled;
        public override void DoAfterFlush()
        {
            afterWasCalled = true;
        }

        protected override void DoBeforeFlush()
        {
            beforeWasCalled = true;
        }
    }

    // LUCENE-1222
    public virtual void TestDoBeforeAfterFlush()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockIndexWriter w = new MockIndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        doc.Add(NewField("field", "a field", customType));
        w.AddDocument(doc);
        w.Commit();
        AssertTrue(w.beforeWasCalled);
        AssertTrue(w.afterWasCalled);
        w.beforeWasCalled = false;
        w.afterWasCalled = false;
        w.DeleteDocuments(new Term("field", "field"));
        w.Commit();
        AssertTrue(w.beforeWasCalled);
        AssertTrue(w.afterWasCalled);
        w.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        AssertEquals(0, ir.NumDocs());
        ir.Dispose();
        dir.Dispose();
    }

    // LUCENE-1255
    public virtual void TestNegativePositions()
    {
        TokenStream tokens = new AnonymousTokenStream();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("field", tokens));
        ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc)));
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousTokenStream : TokenStream
    {
        internal readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        internal readonly PositionIncrementAttribute posIncrAtt = AddAttribute(typeof(PositionIncrementAttribute));
        internal readonly IEnumerator<string> terms = DummyArrays.AsList("a", "b", "c").GetEnumerator();
        internal bool first = true;
        public override bool IncrementToken()
        {
            if (!terms.HasNext())
                return false;
            ClearAttributes();
            termAtt.Append(terms.Next());
            posIncrAtt.SetPositionIncrement(first ? 0 : 1);
            first = false;
            return true;
        }
    }

    // LUCENE-2529
    public virtual void TestPositionIncrementGapEmptyField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetPositionIncrementGap(100);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        Org.Apache.Lucene.Document.Field f = NewField("field", "", customType);
        Org.Apache.Lucene.Document.Field f2 = NewField("field", "crunch man", customType);
        doc.Add(f);
        doc.Add(f2);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        Terms tpv = r.TermVectors()[0].Terms("field");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = tpv.GetEnumerator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertNotNull(dpEnum);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(1, dpEnum.Freq());
        AssertEquals(100, dpEnum.NextPosition());
        AssertNotNull(termsEnum.Next());
        dpEnum = termsEnum.Postings(dpEnum, PostingsEnum.ALL);
        AssertNotNull(dpEnum);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(1, dpEnum.Freq());
        AssertEquals(101, dpEnum.NextPosition());
        AssertNull(termsEnum.Next());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeadlock()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        doc.Add(NewField("content", "aaa bbb ccc ddd eee fff ggg hhh iii", customType));
        writer.AddDocument(doc);
        writer.AddDocument(doc);
        writer.AddDocument(doc);
        writer.Commit();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer2.AddDocument(doc);
        writer2.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r1 = DirectoryReader.Open(dir2);
        TestUtil.AddIndexesSlowly(writer, r1, r1);
        writer.Dispose();
        IndexReader r3 = DirectoryReader.Open(dir);
        AssertEquals(5, r3.NumDocs());
        r3.Dispose();
        r1.Dispose();
        dir2.Dispose();
        dir.Dispose();
    }

    private class IndexerThreadInterrupt : ThreadWrapper
    {
        internal volatile bool failed;
        internal volatile bool finish;
        internal volatile bool allowInterrupt = false;
        internal readonly Random random;
        internal readonly Org.Apache.Lucene.Store.Directory adder;
        internal readonly System.IO.MemoryStream bytesLog = new System.IO.MemoryStream();
        internal readonly System.IO.Stream log = new System.IO.Stream(bytesLog, true, UTF_8);
        internal readonly int id;
        internal IndexerThreadInterrupt(int id)
        {
            this.id = id;
            this.random = new Random(Random().NextLong());
            // make a little directory for addIndexes
            // LUCENE-2239: won't work with NIOFS/MMAP
            adder = new MockDirectoryWrapper(random, new ByteBuffersDirectory());
            Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(random, new MockAnalyzer(random));
            if (conf.GetMergeScheduler() is ConcurrentMergeScheduler)
            {
                conf.SetMergeScheduler(new AnonymousSuppressingConcurrentMergeScheduler());
            }

            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(adder, conf);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField(random, "id", "500", Field.Store.NO));
            doc.Add(NewField(random, "field", "some prepackaged text contents", storedTextType));
            doc.Add(new BinaryDocValuesField("binarydv", NewBytesRef("500")));
            doc.Add(new NumericDocValuesField("numericdv", 500));
            doc.Add(new SortedDocValuesField("sorteddv", NewBytesRef("500")));
            doc.Add(new SortedSetDocValuesField("sortedsetdv", NewBytesRef("one")));
            doc.Add(new SortedSetDocValuesField("sortedsetdv", NewBytesRef("two")));
            doc.Add(new SortedNumericDocValuesField("sortednumericdv", 4));
            doc.Add(new SortedNumericDocValuesField("sortednumericdv", 3));
            w.AddDocument(doc);
            doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField(random, "id", "501", Field.Store.NO));
            doc.Add(NewField(random, "field", "some more contents", storedTextType));
            doc.Add(new BinaryDocValuesField("binarydv", NewBytesRef("501")));
            doc.Add(new NumericDocValuesField("numericdv", 501));
            doc.Add(new SortedDocValuesField("sorteddv", NewBytesRef("501")));
            doc.Add(new SortedSetDocValuesField("sortedsetdv", NewBytesRef("two")));
            doc.Add(new SortedSetDocValuesField("sortedsetdv", NewBytesRef("three")));
            doc.Add(new SortedNumericDocValuesField("sortednumericdv", 6));
            doc.Add(new SortedNumericDocValuesField("sortednumericdv", 1));
            w.AddDocument(doc);
            w.DeleteDocuments(new Term("id", "500"));
            w.Dispose();
        }

        private sealed class AnonymousSuppressingConcurrentMergeScheduler : SuppressingConcurrentMergeScheduler
        {
            protected override bool IsOK(Exception th)
            {
                return th is ObjectDisposedException || (th is InvalidOperationException && th.GetMessage().Contains("this writer hit an unrecoverable error"));
            }
        }

        public virtual void Run()
        {
            // LUCENE-2239: won't work with NIOFS/MMAP
            MockDirectoryWrapper dir = new MockDirectoryWrapper(random, new ByteBuffersDirectory());
            // open/close slowly sometimes
            dir.SetUseSlowOpenClosers(true);
            // throttle a little
            dir.SetThrottling(MockDirectoryWrapper.Throttling.SOMETIMES);
            Org.Apache.Lucene.Index.IndexWriter w = null;
            while (!finish)
            {
                try
                {
                    while (!finish)
                    {
                        if (w != null)
                        {
                            // If interrupt arrives inside here, it's fine: we will cycle back
                            // and the first thing we do is try to close again,
                            // i.e. we'll never try to open a new writer until this one successfully closes:
                            // w.rollback();
                            try
                            {
                                w.Dispose();
                            }
                            catch (ObjectDisposedException ace)
                            {
                            }

                            w = null;
                        }

                        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(random, new MockAnalyzer(random)).SetMaxBufferedDocs(2);
                        if (conf.GetMergeScheduler() is ConcurrentMergeScheduler)
                        {
                            conf.SetMergeScheduler(new AnonymousSuppressingConcurrentMergeScheduler1());
                        }

                        // conf.setInfoStream(log);
                        w = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
                        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                        Org.Apache.Lucene.Document.Field idField = NewStringField(random, "id", "", Field.Store.NO);
                        Org.Apache.Lucene.Document.Field binaryDVField = new BinaryDocValuesField("binarydv", NewBytesRef());
                        Org.Apache.Lucene.Document.Field numericDVField = new NumericDocValuesField("numericdv", 0);
                        Org.Apache.Lucene.Document.Field sortedDVField = new SortedDocValuesField("sorteddv", NewBytesRef());
                        Org.Apache.Lucene.Document.Field sortedSetDVField = new SortedSetDocValuesField("sortedsetdv", NewBytesRef());
                        doc.Add(idField);
                        doc.Add(NewField(random, "field", "some text contents", storedTextType));
                        doc.Add(binaryDVField);
                        doc.Add(numericDVField);
                        doc.Add(sortedDVField);
                        doc.Add(sortedSetDVField);
                        for (int i = 0; i < 100; i++)
                        {
                            // log.println("\nTEST: i=" + i);
                            idField.SetStringValue(Convert.ToString(i));
                            binaryDVField.SetBytesValue(NewBytesRef(idField.StringValue()));
                            numericDVField.SetLongValue(i);
                            sortedDVField.SetBytesValue(NewBytesRef(idField.StringValue()));
                            sortedSetDVField.SetBytesValue(NewBytesRef(idField.StringValue()));
                            int action = random.NextInt(100);
                            if (action == 17)
                            {
                                w.AddIndexes(adder);
                            }
                            else if (action % 30 == 0)
                            {
                                w.DeleteAll();
                            }
                            else if (action % 2 == 0)
                            {
                                w.UpdateDocument(new Term("id", idField.StringValue()), doc);
                            }
                            else
                            {
                                w.AddDocument(doc);
                            }

                            if (random.NextInt(3) == 0)
                            {
                                IndexReader r = null;
                                try
                                {
                                    r = DirectoryReader.Open(w, random.NextBoolean(), false);
                                    if (random.NextBoolean() && r.MaxDoc() > 0)
                                    {
                                        int docid = random.NextInt(r.MaxDoc());
                                        w.TryDeleteDocument(r, docid);
                                    }
                                }
                                finally
                                {
                                    IOUtils.CloseWhileHandlingException(r);
                                }
                            }

                            if (i % 10 == 0)
                            {
                                w.Commit();
                            }

                            if (random.NextInt(50) == 0)
                            {
                                w.ForceMerge(1);
                            }
                        }

                        w.Dispose();
                        w = null;
                        DirectoryReader.Open(dir).Dispose();
                        // Strangely, if we interrupt a thread before all classes are loaded,
                        // the class loader seems to do scary things with the interrupt status.
                        // In java 1.5, it'll throw an incorrect ClassNotFoundException.
                        // In java 1.6, it'll silently clear the interrupt.
                        // So, on first iteration through here we don't open ourselves up for interrupts
                        // until we've done the above loop.
                        allowInterrupt = true;
                    }
                }
                catch (ThreadInterruptedException re)
                {
                    // NOTE: important to leave this verbosity/noise on!!
                    // This test doesn't repro easily so when Jenkins hits a fail
                    // we need to study where the interrupts struck!
                    log.Println("TEST thread " + id + ": got interrupt");
                    re.PrintStackTrace(log);
                    Exception e = re.GetCause();
                    AssertTrue(e is InterruptedException);
                    if (finish)
                    {
                        break;
                    }
                }
                catch (Exception t)
                {
                    log.Println("thread " + id + " FAILED; unexpected exception");
                    t.PrintStackTrace(log);
                    ListIndexFiles(log, dir);
                    failed = true;
                    break;
                }
            }

            if (VERBOSE)
            {
                log.Println("TEST: thread " + id + ": now finish failed=" + failed);
            }

            if (!failed)
            {
                if (VERBOSE)
                {
                    log.Println("TEST: thread " + id + ": now rollback");
                }

                // clear interrupt state:
                Thread.Interrupted();
                if (w != null)
                {
                    try
                    {
                        w.Rollback();
                    }
                    catch (System.IO.IOException ioe)
                    {
                        throw new Exception(ioe);
                    }
                }

                try
                {
                    TestUtil.CheckIndex(dir);
                }
                catch (Exception e)
                {
                    failed = true;
                    log.Println("thread " + id + ": CheckIndex FAILED: unexpected exception");
                    e.PrintStackTrace(log);
                    ListIndexFiles(log, dir);
                }

                try
                {
                    IndexReader r = DirectoryReader.Open(dir);
                    // System.out.println("doc count=" + r.numDocs());
                    r.Dispose();
                }
                catch (Exception e)
                {
                    failed = true;
                    log.Println("thread " + id + ": DirectoryReader.open FAILED: unexpected exception");
                    e.PrintStackTrace(log);
                    ListIndexFiles(log, dir);
                }
            }

            try
            {
                IOUtils.Dispose(dir);
            }
            catch (System.IO.IOException e)
            {
                failed = true;
                throw new Exception("thread " + id, e);
            }

            try
            {
                IOUtils.Dispose(adder);
            }
            catch (System.IO.IOException e)
            {
                failed = true;
                throw new Exception("thread " + id, e);
            }
        }

        private sealed class AnonymousSuppressingConcurrentMergeScheduler1 : SuppressingConcurrentMergeScheduler
        {
            protected override bool IsOK(Exception th)
            {
                return th is ObjectDisposedException || th is RejectedExecutionException || (th is InvalidOperationException && th.GetMessage().Contains("this writer hit an unrecoverable error"));
            }
        }

        private void ListIndexFiles(System.IO.Stream log, Org.Apache.Lucene.Store.Directory dir)
        {
            try
            {
                log.Println("index files: " + DummyArrays.ToString(dir.ListAll()));
            }
            catch (System.IO.IOException ioe)
            {
                // Suppress
                log.Println("failed to index files:");
                ioe.PrintStackTrace(log);
            }
        }
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestThreadInterruptDeadlock()
    {
        IndexerThreadInterrupt t = new IndexerThreadInterrupt(1);
        t.SetDaemon(true);
        t.Start();
        // Force class loader to load ThreadInterruptedException up front...
        // else we can see a false failure if 2nd interrupt arrives while class loader is trying to
        // init this class (in servicing a first interrupt):
        AssertTrue(new ThreadInterruptedException(new InterruptedException()).GetCause() is InterruptedException);
        // issue 100 interrupts to child thread
        int numInterrupts = AtLeast(100);
        int i = 0;
        while (i < numInterrupts)
        {
            // TODO: would be nice to also sometimes interrupt the CMS merge threads too ...
            Thread.Sleep(10);
            if (t.allowInterrupt)
            {
                i++;
                t.Interrupt();
            }

            if (!t.IsAlive())
            {
                break;
            }
        }

        t.finish = true;
        t.Join();
        if (t.failed)
        {
            Fail(t.bytesLog.ToString(UTF_8));
        }
    }

    public virtual void TestIndexStoreCombos()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        byte[] b = new byte[50];
        for (int i = 0; i < 50; i++)
            b[i] = (byte)((i + 77));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(StoredField.TYPE);
        customType.SetTokenized(true);
        MockTokenizer field1 = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        Org.Apache.Lucene.Document.Field f = new AnonymousOrgApacheLuceneDocumentField("binary", b, 10, 17, customType, field1);
        // TODO: this is evil, changing the type after creating the field:
        customType.SetIndexOptions(IndexOptions.DOCS);
        field1.SetReader(new System.IO.StringReader("doc1field1"));
        FieldType customType2 = new FieldType(TextField.TYPE_STORED);
        MockTokenizer field2 = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        Org.Apache.Lucene.Document.Field f2 = new AnonymousOrgApacheLuceneDocumentField1("string", "value", customType2, field2);
        field2.SetReader(new System.IO.StringReader("doc1field2"));
        doc.Add(f);
        doc.Add(f2);
        w.AddDocument(doc);
        // add 2 docs to test in-memory merging
        field1.SetReader(new System.IO.StringReader("doc2field1"));
        field2.SetReader(new System.IO.StringReader("doc2field2"));
        w.AddDocument(doc);
        // force segment flush so we can force a segment merge with doc3 later.
        w.Commit();
        field1.SetReader(new System.IO.StringReader("doc3field1"));
        field2.SetReader(new System.IO.StringReader("doc3field2"));
        w.AddDocument(doc);
        w.Commit();
        // force segment merge.
        w.ForceMerge(1);
        w.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        StoredFields storedFields = ir.StoredFields();
        Org.Apache.Lucene.Document.Document doc2 = storedFields.Document(0);
        IndexableField f3 = doc2.GetField("binary");
        b = f3.BinaryValue().bytes;
        AssertNotNull(b);
        AssertEquals(17, b.Length);
        AssertEquals(87, b[0]);
        AssertNotNull(storedFields.Document(0).GetField("binary").BinaryValue());
        AssertNotNull(storedFields.Document(1).GetField("binary").BinaryValue());
        AssertNotNull(storedFields.Document(2).GetField("binary").BinaryValue());
        AssertEquals("value", storedFields.Document(0)["string"]);
        AssertEquals("value", storedFields.Document(1)["string"]);
        AssertEquals("value", storedFields.Document(2)["string"]);
        // test that the terms were indexed.
        AssertTrue(TestUtil.Docs(Random(), ir, "binary", NewBytesRef("doc1field1"), null, PostingsEnum.NONE).NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertTrue(TestUtil.Docs(Random(), ir, "binary", NewBytesRef("doc2field1"), null, PostingsEnum.NONE).NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertTrue(TestUtil.Docs(Random(), ir, "binary", NewBytesRef("doc3field1"), null, PostingsEnum.NONE).NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertTrue(TestUtil.Docs(Random(), ir, "string", NewBytesRef("doc1field2"), null, PostingsEnum.NONE).NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertTrue(TestUtil.Docs(Random(), ir, "string", NewBytesRef("doc2field2"), null, PostingsEnum.NONE).NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertTrue(TestUtil.Docs(Random(), ir, "string", NewBytesRef("doc3field2"), null, PostingsEnum.NONE).NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        ir.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneDocumentField : Org.Apache.Lucene.Document.Field
    {
        public override TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
        {
            return field1;
        }

        private readonly string name;
        private readonly byte[] b;
        private readonly int offset;
        private readonly int length;
        private readonly Org.Apache.Lucene.Index.IndexableFieldType customType;
        private readonly MockTokenizer field1;
        public AnonymousOrgApacheLuceneDocumentField(string name, byte[] b, int offset, int length, Org.Apache.Lucene.Index.IndexableFieldType customType, MockTokenizer field1) : base(name, b, offset, length, customType)
        {
            this.b = b;
            this.customType = customType;
            this.field1 = field1;
        }
    }

    private sealed class AnonymousOrgApacheLuceneDocumentField1 : Org.Apache.Lucene.Document.Field
    {
        public override TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
        {
            return field2;
        }

        private readonly object arg1;
        private readonly object arg2;
        private readonly object customType2;
        private readonly MockTokenizer field2;
        public AnonymousOrgApacheLuceneDocumentField1(object arg1, object arg2, object customType2, MockTokenizer field2) : base(arg1, arg2, customType2)
        {
            this.customType2 = customType2;
            this.field2 = field2;
        }
    }

    public virtual void TestNoDocsIndex()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeleteUnusedFiles()
    {
        AssumeFalse("test relies on exact filenames", Codec.GetDefault() is SimpleTextCodec);
        for (int iter = 0; iter < 2; iter++)
        {
            // relies on Windows semantics
            System.IO.DirectoryInfo path = CreateTempDir();
            WindowsFS provider = new WindowsFS(path.GetFileSystem());
            System.IO.DirectoryInfo indexPath = provider.WrapPath(path);
            // NOTE: on Unix, we cannot use MMapDir, because WindowsFS doesn't see/think it keeps file
            // handles open. Yet, on Windows, we MUST use MMapDir because the Windows OS will in fact
            // prevent file deletion for us, and fails otherwise:
            FSDirectory dir;
            if (Constants.WINDOWS)
            {
                dir = new MMapDirectory(indexPath);
            }
            else
            {
                dir = new NIOFSDirectory(indexPath);
            }

            MergePolicy mergePolicy = NewLogMergePolicy(true);
            // This test expects all of its segments to be in CFS
            mergePolicy.SetNoCFSRatio(1.0);
            mergePolicy.SetMaxCFSSegmentSizeMB(Double.POSITIVE_INFINITY);
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(mergePolicy).SetUseCompoundFile(true));
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("field", "go", Field.Store.NO));
            w.AddDocument(doc);
            Org.Apache.Lucene.Index.DirectoryReader r;
            if (iter == 0)
            {
                // use NRT
                r = DirectoryReader.Open(w);
            }
            else
            {
                // don't use NRT
                w.Commit();
                r = DirectoryReader.Open(dir);
            }

            AssertTrue(Files.Exists(indexPath.Resolve("_0.cfs")));
            AssertTrue(Files.Exists(indexPath.Resolve("_0.cfe")));
            AssertTrue(Files.Exists(indexPath.Resolve("_0.si")));
            if (iter == 1)
            {
                // we run a full commit so there should be a segments file etc.
                AssertTrue(Files.Exists(indexPath.Resolve("segments_1")));
            }
            else
            {
                // this is an NRT reopen - no segments files yet
                AssertFalse(Files.Exists(indexPath.Resolve("segments_1")));
            }

            w.AddDocument(doc);
            w.ForceMerge(1);
            if (iter == 1)
            {
                w.Commit();
            }

            IndexReader r2 = DirectoryReader.OpenIfChanged(r);
            AssertNotNull(r2);
            AssertNotSame(r, r2);
            // NOTE: here we rely on "Windows" behavior, i.e. even though IW wanted to delete _0.cfs
            // since it was merged away, because we have a reader open against this file,
            // it should still be here:
            AssertTrue(Files.Exists(indexPath.Resolve("_0.cfs")));
            // forceMerge created this
            // assertTrue(files.contains("_2.cfs"));
            w.DeleteUnusedFiles();
            // r still holds this file open
            AssertTrue(Files.Exists(indexPath.Resolve("_0.cfs")));
            r.Dispose();
            if (iter == 0)
            {
                // on closing NRT reader, it calls writer.deleteUnusedFiles
                AssertFalse(Files.Exists(indexPath.Resolve("_0.cfs")));
            }
            else
            {
                // now FSDir can remove it
                dir.DeletePendingFiles();
                AssertFalse(Files.Exists(indexPath.Resolve("_0.cfs")));
            }

            w.Dispose();
            r2.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestDeleteUnusedFiles2()
    {
        // Validates that iw.deleteUnusedFiles() also deletes unused index commits
        // in case a deletion policy which holds onto commits is used.
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy())));
        SnapshotDeletionPolicy sdp = (SnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        // First commit
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        doc.Add(NewField("c", "val", customType));
        writer.AddDocument(doc);
        writer.Commit();
        AssertEquals(1, DirectoryReader.ListCommits(dir).Count);
        // Keep that commit
        IndexCommit id = sdp.Snapshot();
        // Second commit - now KeepOnlyLastCommit cannot delete the prev commit.
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewField("c", "val", customType));
        writer.AddDocument(doc);
        writer.Commit();
        AssertEquals(2, DirectoryReader.ListCommits(dir).Count);
        // Should delete the unreferenced commit
        sdp.Release(id);
        writer.DeleteUnusedFiles();
        AssertEquals(1, DirectoryReader.ListCommits(dir).Count);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyFSDirWithNoLock()
    {
        // Tests that if FSDir is opened w/ a NoLockFactory (or SingleInstanceLF),
        // then IndexWriter ctor succeeds. Previously (LUCENE-2386) it failed
        // when listAll() was called in IndexFileDeleter.
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("emptyFSDirNoLock"), NoLockFactory.INSTANCE);
        new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()))).Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyDirRollback()
    {
        // TODO: generalize this test
        AssumeFalse("test makes assumptions about file counts", Codec.GetDefault() is SimpleTextCodec);
        // Tests that if IW is created over an empty Directory, some documents are
        // indexed, flushed (but not committed) and then IW rolls back, then no
        // files are left in the Directory.
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        string[] origFiles = dir.ListAll();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy()).SetUseCompoundFile(false));
        string[] files = dir.ListAll();
        // Creating over empty dir should not create any files, or, at most the write.lock file
        int extraFileCount = files.Length - origFiles.Length;
        if (extraFileCount == 1)
        {
            AssertTrue(Arrays.AsList(files).Contains(IndexWriter.WRITE_LOCK_NAME));
        }
        else
        {
            DummyArrays.Sort(origFiles);
            DummyArrays.Sort(files);
            AssertArrayEquals(origFiles, files);
        }

        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        // create as many files as possible
        doc.Add(NewField("c", "val", customType));
        writer.AddDocument(doc);
        // Adding just one document does not call flush yet.
        int computedExtraFileCount = 0;
        foreach (string file in dir.ListAll())
        {
            if (IndexWriter.WRITE_LOCK_NAME.Equals(file) || file.StartsWith(IndexFileNames.SEGMENTS) || IndexFileNames.CODEC_FILE_PATTERN.Matcher(file).Matches())
            {
                if (file.LastIndexOf('.') < 0 || !Arrays.AsList("fdm", "fdt", "tvm", "tvd", "tmp").Contains(file.Substring(file.LastIndexOf('.') + 1)))
                {
                    ++computedExtraFileCount;
                }
            }
        }

        AssertEquals("only the stored and term vector files should exist in the directory", extraFileCount, computedExtraFileCount);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewField("c", "val", customType));
        writer.AddDocument(doc);
        // The second document should cause a flush.
        AssertTrue("flush should have occurred and files should have been created", dir.ListAll().Length > 5 + extraFileCount);
        // After rollback, IW should remove all files
        writer.Rollback();
        string[] allFiles = dir.ListAll();
        AssertEquals("no files should exist in the directory after rollback", origFiles.Length + extraFileCount, allFiles.Length);
        // Since we rolled-back above, that close should be a no-op
        writer.Dispose();
        allFiles = dir.ListAll();
        AssertEquals("expected a no-op close after IW.rollback()", origFiles.Length + extraFileCount, allFiles.Length);
        dir.Dispose();
    }

    public virtual void TestNoUnwantedTVFiles()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter indexWriter = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetRAMBufferSizeMB(0.01).SetMergePolicy(NewLogMergePolicy()));
        indexWriter.GetConfig().GetMergePolicy().SetNoCFSRatio(0.0);
        string BIG = "alskjhlaksjghlaksjfhalksvjepgjioefgjnsdfjgefgjhelkgjhqewlrkhgwlekgrhwelkgjhwelkgrhwlkejg";
        BIG = BIG + BIG + BIG + BIG;
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetOmitNorms(true);
        FieldType customType2 = new FieldType(TextField.TYPE_STORED);
        customType2.SetTokenized(false);
        FieldType customType3 = new FieldType(TextField.TYPE_STORED);
        customType3.SetTokenized(false);
        customType3.SetOmitNorms(true);
        for (int i = 0; i < 2; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new Org.Apache.Lucene.Document.Field("id", i + BIG, customType3));
            doc.Add(new Org.Apache.Lucene.Document.Field("str", i + BIG, customType2));
            doc.Add(new Org.Apache.Lucene.Document.Field("str2", i + BIG, storedTextType));
            doc.Add(new Org.Apache.Lucene.Document.Field("str3", i + BIG, customType));
            indexWriter.AddDocument(doc);
        }

        indexWriter.Dispose();
        TestUtil.CheckIndex(dir);
        AssertNoUnreferencedFiles(dir, "no tv files");
        Org.Apache.Lucene.Index.DirectoryReader r0 = DirectoryReader.Open(dir);
        foreach (LeafReaderContext ctx in r0.Leaves())
        {
            SegmentReader sr = (SegmentReader)(ctx.Reader());
            AssertFalse(sr.GetFieldInfos().HasTermVectors());
        }

        r0.Dispose();
        dir.Dispose();
    }

    internal sealed class StringSplitAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new StringSplitTokenizer());
        }
    }

    private class StringSplitTokenizer : Tokenizer
    {
        private string[] tokens;
        private int upto;
        private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        public StringSplitTokenizer() : base()
        {
        }

        public override bool IncrementToken()
        {
            ClearAttributes();
            if (upto < tokens.Length)
            {
                termAtt.SetEmpty();
                termAtt.Append(tokens[upto]);
                upto++;
                return true;
            }
            else
            {
                return false;
            }
        }

        public override void Reset()
        {
            base.Reset();
            this.upto = 0;
            StringBuilder b = new StringBuilder();
            char[] buffer = new char[1024];
            int n;
            while ((n = input.Read(buffer)) != -1)
            {
                b.Append(buffer, 0, n);
            }

            this.tokens = b.ToString().Split(" ");
        }
    }

    /// <summary>
    /// Make sure we skip wicked long terms.
    /// </summary>
    public virtual void TestWickedLongTerm()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, new StringSplitAnalyzer());
        char[] chars = new char[IndexWriter.MAX_TERM_LENGTH];
        DummyArrays.Fill(chars, 'x');
        Org.Apache.Lucene.Document.Document hugeDoc = new Org.Apache.Lucene.Document.Document();
        string bigTerm = new string (chars);
        // This contents produces a too-long term:
        string contents = "abc xyz x" + bigTerm + " another term";
        hugeDoc.Add(new TextField("content", contents, Field.Store.NO));
        ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(hugeDoc)));
        // Make sure we can add another normal document
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("content", "abc bbb ccc", Field.Store.NO));
        w.AddDocument(doc);
        // So we remove the deleted doc:
        w.ForceMerge(1);
        IndexReader reader = w.GetReader();
        w.Dispose();
        // Make sure all terms < max size were indexed
        AssertEquals(1, reader.DocFreq(new Term("content", "abc")));
        AssertEquals(1, reader.DocFreq(new Term("content", "bbb")));
        AssertEquals(0, reader.DocFreq(new Term("content", "term")));
        // Make sure the doc that has the massive term is NOT in the index:
        AssertEquals("document with wicked long term is in the index!", 1, reader.NumDocs());
        reader.Dispose();
        dir.Dispose();
        dir = NewDirectory();
        // Make sure we can add a document with exactly the maximum length term,
        // and search on that term:
        doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetTokenized(false);
        Org.Apache.Lucene.Document.Field contentField = new Org.Apache.Lucene.Document.Field("content", "", customType);
        doc.Add(contentField);
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dir, iwc);
        contentField.SetStringValue("other");
        w2.AddDocument(doc);
        contentField.SetStringValue("term");
        w2.AddDocument(doc);
        contentField.SetStringValue(bigTerm);
        w2.AddDocument(doc);
        contentField.SetStringValue("zzz");
        w2.AddDocument(doc);
        reader = w2.GetReader();
        w2.Dispose();
        AssertEquals(1, reader.DocFreq(new Term("content", bigTerm)));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeleteAllNRTLeftoverFiles()
    {
        MockDirectoryWrapper d = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        for (int i = 0; i < 20; i++)
        {
            for (int j = 0; j < 100; ++j)
            {
                w.AddDocument(doc);
            }

            w.Commit();
            DirectoryReader.Open(w).Dispose();
            w.DeleteAll();
            w.Commit();
            // Make sure we accumulate no files except for empty segments_N and segments.gen:
            AssertTrue(d.ListAll().Length <= 2);
        }

        w.Dispose();
        d.Dispose();
    }

    public virtual void TestNRTReaderVersion()
    {
        Org.Apache.Lucene.Store.Directory d = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "0", Field.Store.YES));
        w.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        long version = r.GetVersion();
        r.Dispose();
        w.AddDocument(doc);
        r = DirectoryReader.Open(w);
        long version2 = r.GetVersion();
        r.Dispose();
        if (!((version2 > version)))
            Debug.Fail("(version2>version)");
        w.DeleteDocuments(new Term("id", "0"));
        r = DirectoryReader.Open(w);
        w.Dispose();
        long version3 = r.GetVersion();
        r.Dispose();
        if (!((version3 > version2)))
            Debug.Fail("(version3>version2)");
        d.Dispose();
    }

    public virtual void TestWhetherDeleteAllDeletesWriteLock()
    {
        // Must use SimpleFSLockFactory...
        // NativeFSLockFactory somehow "knows" a lock is held against write.lock
        // even if you remove that file:
        Org.Apache.Lucene.Store.Directory d = NewFSDirectory(CreateTempDir("TestIndexWriter.testWhetherDeleteAllDeletesWriteLock"), SimpleFSLockFactory.INSTANCE);
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), d);
        w1.DeleteAll();
        ExpectThrows(typeof(LockObtainFailedException), (() => new RandomIndexWriter(Random(), d, NewIndexWriterConfig(null))));
        w1.Dispose();
        d.Dispose();
    }

    public virtual void TestHasBlocksMergeFullyDelSegments()
    {
        Func<Org.Apache.Lucene.Document.Document> documentSupplier = (() =>
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("foo", "bar", Field.Store.NO));
            return doc;
        });
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))))
            {
                IList<Org.Apache.Lucene.Document.Document> docs = new List();
                docs.Add(documentSupplier.Get());
                docs.Add(documentSupplier.Get());
                writer.UpdateDocuments(new Term("foo", "bar"), docs);
                writer.Commit();
                if (Random().NextBoolean())
                {
                    writer.UpdateDocuments(new Term("foo", "bar"), docs);
                    // second segment
                    writer.Commit();
                }

                writer.UpdateDocument(new Term("foo", "bar"), documentSupplier.Get());
                if (Random().NextBoolean())
                {
                    writer.ForceMergeDeletes(true);
                }
                else
                {
                    writer.ForceMerge(1, true);
                }

                writer.Commit();
                using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    AssertEquals(1, reader.Leaves().Count);
                    AssertFalse("hasBlocks should be cleared", reader.Leaves()[0].Reader().GetMetaData().HasBlocks());
                }
            }
        }
    }

    public virtual void TestSingleDocsDoNotTriggerHasBlocks()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(int.MaxValue).SetRAMBufferSizeMB(100)))
            {
                int docs = Random().NextInt(1, 100);
                for (int i = 0; i < docs; i++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new StringField("id", "" + i, Field.Store.NO));
                    w.AddDocuments(Arrays.AsList(doc));
                }

                w.Commit();
                SegmentInfos si = w.CloneSegmentInfos();
                AssertEquals(1, si.Count);
                AssertFalse(si.AsList()[0].info.GetHasBlocks());
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", "XXX", Field.Store.NO));
                w.AddDocuments(Arrays.AsList(doc, doc));
                w.Commit();
                si = w.CloneSegmentInfos();
                AssertEquals(2, si.Count);
                AssertFalse(si.AsList()[0].info.GetHasBlocks());
                AssertTrue(si.AsList()[1].info.GetHasBlocks());
                w.ForceMerge(1);
                w.Commit();
                si = w.CloneSegmentInfos();
                AssertEquals(1, si.Count);
                AssertTrue(si.AsList()[0].info.GetHasBlocks());
            }
        }
    }

    public virtual void TestCarryOverHasBlocks()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))))
            {
                IList<Org.Apache.Lucene.Document.Document> docs = new List();
                docs.Add(new Org.Apache.Lucene.Document.Document());
                w.UpdateDocuments(new Term("foo", "bar"), docs);
                w.Commit();
                using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    SegmentCommitInfo segmentInfo = ((SegmentReader)(reader.Leaves()[0].Reader())).GetSegmentInfo();
                    AssertFalse(segmentInfo.info.GetHasBlocks());
                }

                // now we have 2 docs
                docs.Add(new Org.Apache.Lucene.Document.Document());
                w.UpdateDocuments(new Term("foo", "bar"), docs);
                w.Commit();
                using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    AssertEquals(2, reader.Leaves().Count);
                    SegmentCommitInfo segmentInfo = ((SegmentReader)(reader.Leaves()[0].Reader())).GetSegmentInfo();
                    AssertFalse("codec: " + segmentInfo.info.GetCodec().ToString(), segmentInfo.info.GetHasBlocks());
                    segmentInfo = ((SegmentReader)(reader.Leaves()[1].Reader())).GetSegmentInfo();
                    AssertTrue("codec: " + segmentInfo.info.GetCodec().ToString(), segmentInfo.info.GetHasBlocks());
                }

                w.ForceMerge(1, true);
                w.Commit();
                using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    AssertEquals(1, reader.Leaves().Count);
                    SegmentCommitInfo segmentInfo = ((SegmentReader)(reader.Leaves()[0].Reader())).GetSegmentInfo();
                    AssertTrue("codec: " + segmentInfo.info.GetCodec().ToString(), segmentInfo.info.GetHasBlocks());
                }

                w.Commit();
            }
        }
    }

    // LUCENE-3872
    public virtual void TestPrepareCommitThenClose()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        w.PrepareCommit();
        ExpectThrows(typeof(InvalidOperationException), w.Dispose());
        w.Commit();
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals(0, r.MaxDoc());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-3872
    public virtual void TestPrepareCommitThenRollback()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        w.PrepareCommit();
        w.Rollback();
        AssertFalse(DirectoryReader.IndexExists(dir));
        dir.Dispose();
    }

    // LUCENE-3872
    public virtual void TestPrepareCommitThenRollback2()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        w.Commit();
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.PrepareCommit();
        w.Rollback();
        AssertTrue(DirectoryReader.IndexExists(dir));
        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals(0, r.MaxDoc());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestDontInvokeAnalyzerForUnAnalyzedFields()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(StringField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field f = NewField("field", "abcd", customType);
        doc.Add(f);
        doc.Add(f);
        Org.Apache.Lucene.Document.Field f2 = NewField("field", "", customType);
        doc.Add(f2);
        doc.Add(f);
        w.AddDocument(doc);
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            throw new InvalidOperationException("don't invoke me!");
        }

        public override int GetPositionIncrementGap(string fieldName)
        {
            throw new InvalidOperationException("don't invoke me!");
        }

        public override int GetOffsetGap(string fieldName)
        {
            throw new InvalidOperationException("don't invoke me!");
        }
    }

    public virtual void TestOtherFiles()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        iw.Dispose();
        try
        {
            // Create my own random file:
            Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("myrandomfile", NewIOContext(Random()));
            @out.WriteByte((byte)(42));
            @out.Dispose();
            new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()))).Dispose();
            AssertTrue(SlowFileExists(dir, "myrandomfile"));
        }
        finally
        {
            dir.Dispose();
        }
    }

    // LUCENE-3849
    public virtual void TestStopwordsPosIncHole()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer a = new AnonymousAnalyzer1();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, a);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("body", "just a", Field.Store.NO));
        doc.Add(new TextField("body", "test of gaps", Field.Store.NO));
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(new Term("body", "just"), 0);
        builder.Add(new Term("body", "test"), 2);
        PhraseQuery pq = builder.Build();
        // body:"just ? test"
        AssertEquals(1, @is.Search(pq, 5).totalHits.Value());
        ir.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer();
            TokenStream stream = new MockTokenFilter(tokenizer, MockTokenFilter.ENGLISH_STOPSET);
            return new TokenStreamComponents(tokenizer, stream);
        }
    }

    // LUCENE-3849
    public virtual void TestStopwordsPosIncHole2()
    {
        // use two stopfilters for testing here
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Util.Automaton.Automaton secondSet = Automata.MakeString("foobar");
        Analyzer a = new AnonymousAnalyzer2(secondSet);
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, a);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("body", "just a foobar", Field.Store.NO));
        doc.Add(new TextField("body", "test of gaps", Field.Store.NO));
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(new Term("body", "just"), 0);
        builder.Add(new Term("body", "test"), 3);
        PhraseQuery pq = builder.Build();
        // body:"just ? ? test"
        AssertEquals(1, @is.Search(pq, 5).totalHits.Value());
        ir.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer();
            TokenStream stream = new MockTokenFilter(tokenizer, MockTokenFilter.ENGLISH_STOPSET);
            stream = new MockTokenFilter(stream, new CharacterRunAutomaton(secondSet));
            return new TokenStreamComponents(tokenizer, stream);
        }

        private readonly Org.Apache.Lucene.Util.Automaton.Automaton secondSet;
        public AnonymousAnalyzer2(Org.Apache.Lucene.Util.Automaton.Automaton secondSet)
        {
            this.secondSet = secondSet;
        }
    }

    // LUCENE-4575
    public virtual void TestCommitWithUserDataOnly()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        // first commit to complete IW create transaction.
        writer.Commit();
        // this should store the commit data, even though no other changes were made
        writer.SetLiveCommitData(new AnonymousDictionary().EntrySet());
        writer.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals("value", r.GetIndexCommit().GetUserData()["key"]);
        r.Dispose();
        // now check setCommitData and prepareCommit/commit sequence
        writer.SetLiveCommitData(new AnonymousDictionary1().EntrySet());
        writer.PrepareCommit();
        writer.SetLiveCommitData(new AnonymousDictionary2().EntrySet());
        // should commit the first commitData only, per protocol
        writer.Commit();
        r = DirectoryReader.Open(dir);
        AssertEquals("value1", r.GetIndexCommit().GetUserData()["key"]);
        r.Dispose();
        // now should commit the second commitData - there was a bug where
        // IndexWriter.finishCommit overrode the second commitData
        writer.Commit();
        r = DirectoryReader.Open(dir);
        AssertEquals("IndexWriter.finishCommit may have overridden the second commitData", "value2", r.GetIndexCommit().GetUserData()["key"]);
        r.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousDictionary : Dictionary<string, string>
    {
        AnonymousDictionary()
        {
            Put("key", "value");
        }
    }

    private sealed class AnonymousDictionary1 : Dictionary<string, string>
    {
        AnonymousDictionary1()
        {
            Put("key", "value1");
        }
    }

    private sealed class AnonymousDictionary2 : Dictionary<string, string>
    {
        AnonymousDictionary2()
        {
            Put("key", "value2");
        }
    }

    private Dictionary<string, string> GetLiveCommitData(Org.Apache.Lucene.Index.IndexWriter writer)
    {
        Dictionary<string, string> data = new Dictionary();
        IEnumerable<KeyValuePair<string, string>> iter = writer.GetLiveCommitData();
        if (iter != null)
        {
            foreach (var ent in iter)
            {
                data.Put(ent.GetKey(), ent.GetValue());
            }
        }

        return data;
    }

    public virtual void TestGetCommitData()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        writer.SetLiveCommitData(new AnonymousDictionary3().EntrySet());
        AssertEquals("value", GetLiveCommitData(writer)["key"]);
        writer.Dispose();
        // validate that it's also visible when opening a new IndexWriter
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null).SetOpenMode(OpenMode.APPEND));
        AssertEquals("value", GetLiveCommitData(writer)["key"]);
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousDictionary3 : Dictionary<string, string>
    {
        AnonymousDictionary3()
        {
            Put("key", "value");
        }
    }

    public virtual void TestGetCommitDataFromOldSnapshot()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewSnapshotIndexWriterConfig(null));
        writer.SetLiveCommitData(new AnonymousDictionary4().EntrySet());
        AssertEquals("value", GetLiveCommitData(writer)["key"]);
        writer.Commit();
        // Snapshot this commit to open later
        IndexCommit indexCommit = ((SnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy())).Snapshot();
        writer.Dispose();
        // Modify the commit data and commit on close so the most recent commit data is different
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewSnapshotIndexWriterConfig(null));
        writer.SetLiveCommitData(new AnonymousDictionary5().EntrySet());
        AssertEquals("value2", GetLiveCommitData(writer)["key"]);
        writer.Dispose();
        // validate that when opening writer from older snapshotted index commit,
        // the old commit data is visible
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewSnapshotIndexWriterConfig(null).SetOpenMode(OpenMode.APPEND).SetIndexCommit(indexCommit));
        AssertEquals("value", GetLiveCommitData(writer)["key"]);
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousDictionary4 : Dictionary<string, string>
    {
        AnonymousDictionary4()
        {
            Put("key", "value");
        }
    }

    private sealed class AnonymousDictionary5 : Dictionary<string, string>
    {
        AnonymousDictionary5()
        {
            Put("key", "value2");
        }
    }

    public virtual void TestNullAnalyzer()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwConf = NewIndexWriterConfig(null);
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConf);
        // add 3 good docs
        for (int i = 0; i < 3; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
            iw.AddDocument(doc);
        }

        // add broken doc
        ExpectThrows(typeof(NullReferenceException), (() =>
        {
            Org.Apache.Lucene.Document.Document broke = new Org.Apache.Lucene.Document.Document();
            broke.Add(new Org.Apache.Lucene.Document.Field("test", "broken", TEXT_TYPE_STORED_WITH_TVS));
            iw.AddDocument(broke);
        }));
        // ensure good docs are still ok
        IndexReader ir = iw.GetReader();
        AssertEquals(3, ir.NumDocs());
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestNullDocument()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        // add 3 good docs
        for (int i = 0; i < 3; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
            iw.AddDocument(doc);
        }

        // add broken doc
        ExpectThrows(typeof(NullReferenceException), (() => iw.AddDocument(null)));
        // ensure good docs are still ok
        IndexReader ir = iw.GetReader();
        AssertEquals(3, ir.NumDocs());
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestNullDocuments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        // add 3 good docs
        for (int i = 0; i < 3; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
            iw.AddDocument(doc);
        }

        // add broken doc block
        ExpectThrows(typeof(NullReferenceException), (() => iw.AddDocuments(null)));
        // ensure good docs are still ok
        IndexReader ir = iw.GetReader();
        AssertEquals(3, ir.NumDocs());
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestIterableFieldThrowsException()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        int iters = AtLeast(100);
        int docCount = 0;
        int docId = 0;
        HashSet<string> liveIds = new HashSet();
        for (int i = 0; i < iters; i++)
        {
            int numDocs = AtLeast(4);
            for (int j = 0; j < numDocs; j++)
            {
                string id = Convert.ToString(docId++);
                IList<IndexableField> fields = new List();
                fields.Add(new StringField("id", id, Field.Store.YES));
                fields.Add(new StringField("foo", TestUtil.RandomSimpleString(Random()), Field.Store.NO));
                docId++;
                bool success = false;
                try
                {
                    w.AddDocument(new RandomFailingIterable(fields, Random()));
                    success = true;
                }
                catch (Exception e)
                {
                    AssertEquals("boom", e.GetMessage());
                }
                finally
                {
                    if (success)
                    {
                        docCount++;
                        liveIds.Add(id);
                    }
                }
            }
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        AssertEquals(docCount, reader.NumDocs());
        IList<LeafReaderContext> leaves = reader.Leaves();
        foreach (LeafReaderContext leafReaderContext in leaves)
        {
            LeafReader ar = leafReaderContext.Reader();
            Bits liveDocs = ar.GetLiveDocs();
            int maxDoc = ar.MaxDoc();
            StoredFields storedFields = ar.StoredFields();
            for (int i = 0; i < maxDoc; i++)
            {
                if (liveDocs == null || liveDocs[i])
                {
                    AssertTrue(liveIds.Remove(storedFields.Document(i)["id"]));
                }
            }
        }

        AssertTrue(liveIds.IsEmpty());
        w.Dispose();
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestIterableThrowsException()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        int iters = AtLeast(100);
        int docCount = 0;
        int docId = 0;
        HashSet<string> liveIds = new HashSet();
        for (int i = 0; i < iters; i++)
        {
            int numDocs = AtLeast(4);
            for (int j = 0; j < numDocs; j++)
            {
                string id = Convert.ToString(docId++);
                IList<IndexableField> fields = new List();
                fields.Add(new StringField("id", id, Field.Store.YES));
                fields.Add(new StringField("foo", TestUtil.RandomSimpleString(Random()), Field.Store.NO));
                docId++;
                bool success = false;
                try
                {
                    w.AddDocument(new RandomFailingIterable(fields, Random()));
                    success = true;
                }
                catch (Exception e)
                {
                    AssertEquals("boom", e.GetMessage());
                }
                finally
                {
                    if (success)
                    {
                        docCount++;
                        liveIds.Add(id);
                    }
                }
            }
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        AssertEquals(docCount, reader.NumDocs());
        IList<LeafReaderContext> leaves = reader.Leaves();
        foreach (LeafReaderContext leafReaderContext in leaves)
        {
            LeafReader ar = leafReaderContext.Reader();
            Bits liveDocs = ar.GetLiveDocs();
            int maxDoc = ar.MaxDoc();
            StoredFields storedFields = ar.StoredFields();
            for (int i = 0; i < maxDoc; i++)
            {
                if (liveDocs == null || liveDocs[i])
                {
                    AssertTrue(liveIds.Remove(storedFields.Document(i)["id"]));
                }
            }
        }

        AssertTrue(liveIds.IsEmpty());
        w.Dispose();
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestIterableThrowsException2()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Exception expected = ExpectThrows(typeof(Exception), (() =>
        {
            w.AddDocuments(new AnonymousIEnumerable());
        }));
        AssertEquals("boom", expected.GetMessage());
        w.Dispose();
        IOUtils.Dispose(dir);
    }

    private sealed class AnonymousIEnumerator : IEnumerator<Org.Apache.Lucene.Document.Document>
    {
        public bool HasNext()
        {
            return true;
        }

        public Org.Apache.Lucene.Document.Document Next()
        {
            throw new Exception("boom");
        }

        public void Remove()
        {
            if (!(false))
                Debug.Fail("false");
        }

        Org.Apache.Lucene.Document.Document System.Collections.Generic.IEnumerator<Org.Apache.Lucene.Document.Document>.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public void Reset()
        {
            throw new NotImplementedException();
        }

        object System.Collections.IEnumerator.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    private sealed class AnonymousIEnumerable : IEnumerable<Org.Apache.Lucene.Document.Document>
    {
        public IEnumerator<Org.Apache.Lucene.Document.Document> GetEnumerator()
        {
            return new AnonymousIEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    private class RandomFailingIterable<T> : IEnumerable<T>
    {
        private readonly IEnumerable<T> list;
        private readonly int failOn;
        public RandomFailingIterable(IEnumerable<T> list, Random random)
        {
            this.list = list;
            this.failOn = random.NextInt(5);
        }

        public virtual IEnumerator<T> GetEnumerator()
        {
            IEnumerator<T> docIter = list.GetEnumerator();
            return new AnonymousIEnumerator1(this, docIter);
        }

        private sealed class AnonymousIEnumerator1 : IEnumerator
        {
            internal int count = 0;
            public bool HasNext()
            {
                return docIter.HasNext();
            }

            public T Next()
            {
                if (count == this.pclass.failOn)
                {
                    throw new Exception("boom");
                }

                count++;
                return docIter.Next();
            }

            public void Remove()
            {
                throw new NotSupportedException();
            }

            private readonly RandomFailingIterable pclass;
            private readonly IEnumerator<T> docIter;
            public AnonymousIEnumerator1(RandomFailingIterable pclass, IEnumerator<T> docIter)
            {
                this.pclass = pclass;
                this.docIter = docIter;
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    // LUCENE-2727/LUCENE-2812/LUCENE-4738:
    public virtual void TestCorruptFirstCommit()
    {
        for (int i = 0; i < 6; i++)
        {
            BaseDirectoryWrapper dir = NewDirectory();
            // Create a corrupt first commit:
            dir.CreateOutput(IndexFileNames.FileNameFromGeneration(IndexFileNames.PENDING_SEGMENTS, "", 0), IOContext.DEFAULT).Dispose();
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            int mode = i / 2;
            if (mode == 0)
            {
                iwc.SetOpenMode(OpenMode.CREATE);
            }
            else if (mode == 1)
            {
                iwc.SetOpenMode(OpenMode.APPEND);
            }
            else if (mode == 2)
            {
                iwc.SetOpenMode(OpenMode.CREATE_OR_APPEND);
            }

            if (VERBOSE)
            {
                System.@out.Println("\nTEST: i=" + i);
            }

            try
            {
                if ((i & 1) == 0)
                {
                    new Org.Apache.Lucene.Index.IndexWriter(dir, iwc).Dispose();
                }
                else
                {
                    new Org.Apache.Lucene.Index.IndexWriter(dir, iwc).Rollback();
                }
            }
            catch (System.IO.IOException ioe)
            {
                // OpenMode.APPEND should throw an exception since no index exists:
                if (mode == 0)
                {
                    // Unexpected
                    throw ioe;
                }
            }

            if (VERBOSE)
            {
                System.@out.Println("  at close: " + DummyArrays.ToString(dir.ListAll()));
            }

            if (mode != 0)
            {
                dir.SetCheckIndexOnClose(false);
            }

            dir.Dispose();
        }
    }

    public virtual void TestHasUncommittedChanges()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        AssertTrue(writer.HasUncommittedChanges()); // this will be true because a commit will create an empty
        // index
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("myfield", "a b c", Field.Store.NO));
        writer.AddDocument(doc);
        AssertTrue(writer.HasUncommittedChanges());
        // Must commit, waitForMerges, commit again, to be
        // certain that hasUncommittedChanges returns false:
        writer.Commit();
        writer.WaitForMerges();
        writer.Commit();
        AssertFalse(writer.HasUncommittedChanges());
        writer.AddDocument(doc);
        AssertTrue(writer.HasUncommittedChanges());
        writer.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "xyz", Field.Store.YES));
        writer.AddDocument(doc);
        AssertTrue(writer.HasUncommittedChanges());
        writer.Commit();
        AssertFalse(writer.HasUncommittedChanges());
        writer.DeleteDocuments(new Term("id", "xyz"));
        AssertTrue(writer.HasUncommittedChanges());
        writer.Commit();
        AssertFalse(writer.HasUncommittedChanges());
        writer.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AssertFalse(writer.HasUncommittedChanges());
        writer.AddDocument(doc);
        AssertTrue(writer.HasUncommittedChanges());
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestMergeAllDeleted()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        AtomicBoolean keepFullyDeletedSegments = new AtomicBoolean();
        iwc.SetMergePolicy(new AnonymousFilterMergePolicy1(iwc.GetMergePolicy()));
        SetOnce<Org.Apache.Lucene.Index.IndexWriter> iwRef = new SetOnce();
        Org.Apache.Lucene.Index.IndexWriter evilWriter = RandomIndexWriter.MockIndexWriter(Random(), dir, iwc, ((message) =>
        {
            if ("startCommitMerge".Equals(message))
            {
                keepFullyDeletedSegments.Set(false);
            }
            else if ("startMergeInit".Equals(message))
            {
                keepFullyDeletedSegments.Set(true);
            }
        }));
        iwRef.Set(evilWriter);
        for (int i = 0; i < 1000; i++)
        {
            AddDoc(evilWriter);
            if (Random().NextInt(17) == 0)
            {
                evilWriter.Commit();
            }
        }

        evilWriter.DeleteDocuments(new MatchAllDocsQuery());
        evilWriter.ForceMerge(1);
        evilWriter.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousFilterMergePolicy1 : FilterMergePolicy
    {
        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            return keepFullyDeletedSegments.Get();
        }
    }

    // LUCENE-5239
    public virtual void TestDeleteSameTermAcrossFields()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("a", "foo", Field.Store.NO));
        w.AddDocument(doc);
        // Should not delete the document;
        // with LUCENE-5239 the "foo" from the 2nd delete term would incorrectly match field a's "foo":
        w.DeleteDocuments(new Term("a", "xxx"));
        w.DeleteDocuments(new Term("b", "foo"));
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        // Make sure document was not (incorrectly) deleted:
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestHasUncommittedChangesAfterException()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NewLogMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo!")));
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("bar!")));
        ExpectThrows(typeof(ArgumentException), (() => iwriter.AddDocument(doc)));
        iwriter.Commit();
        AssertFalse(iwriter.HasUncommittedChanges());
        iwriter.Dispose();
        directory.Dispose();
    }

    public virtual void TestDoubleClose()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo!")));
        w.AddDocument(doc);
        w.Dispose();
        // Close again should have no effect
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRollbackThenClose()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo!")));
        w.AddDocument(doc);
        w.Rollback();
        // Close after rollback should have no effect
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestCloseThenRollback()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo!")));
        w.AddDocument(doc);
        w.Dispose();
        // Rollback after close should have no effect
        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestCloseWhileMergeIsRunning()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        CountDownLatch mergeStarted = new CountDownLatch(1);
        CountDownLatch closeStarted = new CountDownLatch(1);
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(Random(), new MockAnalyzer(Random())).SetCommitOnClose(false);
        LogDocMergePolicy mp = new LogDocMergePolicy();
        mp.SetMergeFactor(2);
        iwc.SetMergePolicy(mp);
        iwc.SetInfoStream(new AnonymousInfoStream());
        iwc.SetMergeScheduler(new AnonymousConcurrentMergeScheduler());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo!")));
        w.AddDocument(doc);
        w.Commit();
        w.AddDocument(doc);
        w.Commit();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousInfoStream : InfoStream
    {
        public override bool IsEnabled(string component)
        {
            return true;
        }

        public override void Message(string component, string message)
        {
            if (message.Equals("rollback"))
            {
                closeStarted.CountDown();
            }
        }

        public override void Dispose()
        {
        }
    }

    private sealed class AnonymousConcurrentMergeScheduler : ConcurrentMergeScheduler
    {
        public override void DoMerge(MergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            mergeStarted.CountDown();
            try
            {
                closeStarted.Await();
            }
            catch (InterruptedException ie)
            {
                Thread.CurrentThread().Interrupt();
                throw new Exception(ie);
            }

            base.DoMerge(mergeSource, merge);
        }

        public override void Dispose()
        {
        }
    }

    /// <summary>
    /// Make sure that close waits for any still-running commits.
    /// </summary>
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestCloseDuringCommit()
    {
        CountDownLatch startCommit = new CountDownLatch(1);
        CountDownLatch finishCommit = new CountDownLatch(1);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        // use an InfoStream that "takes a long time" to commit
        Org.Apache.Lucene.Index.IndexWriter iw = RandomIndexWriter.MockIndexWriter(Random(), dir, iwc, ((message) =>
        {
            if (message.Equals("finishStartCommit"))
            {
                startCommit.CountDown();
                try
                {
                    Thread.Sleep(10);
                }
                catch (InterruptedException ie)
                {
                    throw new ThreadInterruptedException(ie);
                }
            }
        }));
        new AnonymousThreadWrapper(iw, finishCommit).Start();
        startCommit.Await();
        try
        {
            iw.Dispose();
        }
        catch (InvalidOperationException ise)
        {
        }

        finishCommit.Await();
        iw.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                iw.Commit();
                finishCommit.CountDown();
            }
            catch (System.IO.IOException ioe)
            {
                throw new Exception(ioe);
            }
        }

        private readonly // use an InfoStream that "takes a long time" to commit
        Org.Apache.Lucene.Index.IndexWriter iw;
        private readonly CountDownLatch finishCommit;
        public AnonymousThreadWrapper(// use an InfoStream that "takes a long time" to commit
        Org.Apache.Lucene.Index.IndexWriter iw, CountDownLatch finishCommit)
        {
            this.iw = iw;
            this.finishCommit = finishCommit;
        }
    }

    // LUCENE-5895:
    /// <summary>
    /// Make sure we see ids per segment and per commit.
    /// </summary>
    public virtual void TestIds()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())));
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(d);
        byte[] id1 = sis.GetId();
        AssertNotNull(id1);
        AssertEquals(StringHelper.ID_LENGTH, id1.Length);
        byte[] id2 = sis.Info(0).info.GetId();
        byte[] sciId2 = sis.Info(0).GetId();
        AssertNotNull(id2);
        AssertNotNull(sciId2);
        AssertEquals(StringHelper.ID_LENGTH, id2.Length);
        AssertEquals(StringHelper.ID_LENGTH, sciId2.Length);
        // Make sure CheckIndex includes id output:
        System.IO.MemoryStream bos = new System.IO.MemoryStream(1024);
        CheckIndex checker = new CheckIndex(d);
        checker.SetLevel(CheckIndex.Level.MIN_LEVEL_FOR_INTEGRITY_CHECKS);
        checker.SetInfoStream(new System.IO.Stream(bos, false, UTF_8), false);
        CheckIndex.Status indexStatus = checker.CheckIndex(null);
        string s = bos.ToString(UTF_8);
        checker.Dispose();
        // Make sure CheckIndex didn't fail
        AssertTrue(s, indexStatus != null && indexStatus.clean);
        // Commit id is always stored:
        AssertTrue("missing id=" + StringHelper.IdToString(id1) + " in:\n" + s, s.Contains("id=" + StringHelper.IdToString(id1)));
        AssertTrue("missing id=" + StringHelper.IdToString(id1) + " in:\n" + s, s.Contains("id=" + StringHelper.IdToString(id1)));
        d.Dispose();
        HashSet<string> ids = new HashSet();
        for (int i = 0; i < 100000; i++)
        {
            string id = StringHelper.IdToString(StringHelper.RandomId());
            AssertFalse("id=" + id + " i=" + i, ids.Contains(id));
            ids.Add(id);
        }
    }

    public virtual void TestEmptyNorm()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("foo", new CannedTokenStream()));
        w.AddDocument(doc);
        w.Commit();
        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(d);
        NumericDocValues norms = GetOnlyLeafReader(r).GetNormValues("foo");
        AssertEquals(0, norms.NextDoc());
        AssertEquals(0, norms.LongValue());
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestManySeparateThreads()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(1000);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        // Index 100 docs, each from a new thread, but always only 1 thread is in IW at once:
        for (int i = 0; i < 100; i++)
        {
            ThreadWrapper thread = new AnonymousThreadWrapper1(w);
            thread.Start();
            thread.Join();
        }

        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.Leaves().Count);
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public void Run()
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("foo", "bar", Field.Store.NO));
            try
            {
                w.AddDocument(doc);
            }
            catch (System.IO.IOException ioe)
            {
                throw new Exception(ioe);
            }
        }

        private readonly Org.Apache.Lucene.Index.IndexWriter w;
        public AnonymousThreadWrapper1(Org.Apache.Lucene.Index.IndexWriter w)
        {
            this.w = w;
        }
    }

    // LUCENE-6505
    public virtual void TestNRTSegmentsFile()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        // creates segments_1
        w.Commit();
        // newly opened NRT reader should see gen=1 segments file
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.GetIndexCommit().GetGeneration());
        AssertEquals("segments_1", r.GetIndexCommit().GetSegmentsFileName());
        // newly opened non-NRT reader should see gen=1 segments file
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.Open(dir);
        AssertEquals(1, r2.GetIndexCommit().GetGeneration());
        AssertEquals("segments_1", r2.GetIndexCommit().GetSegmentsFileName());
        r2.Dispose();
        // make a change and another commit
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r3 = DirectoryReader.OpenIfChanged(r);
        r.Dispose();
        AssertNotNull(r3);
        // reopened NRT reader should see gen=2 segments file
        AssertEquals(2, r3.GetIndexCommit().GetGeneration());
        AssertEquals("segments_2", r3.GetIndexCommit().GetSegmentsFileName());
        r3.Dispose();
        // newly opened non-NRT reader should see gen=2 segments file
        Org.Apache.Lucene.Index.DirectoryReader r4 = DirectoryReader.Open(dir);
        AssertEquals(2, r4.GetIndexCommit().GetGeneration());
        AssertEquals("segments_2", r4.GetIndexCommit().GetSegmentsFileName());
        r4.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-6505
    public virtual void TestNRTAfterCommit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        w.Commit();
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        w.Commit();
        // commit even with no other changes counts as a "change" that NRT reader reopen will see:
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.Open(dir);
        AssertNotNull(r2);
        AssertEquals(2, r2.GetIndexCommit().GetGeneration());
        AssertEquals("segments_2", r2.GetIndexCommit().GetSegmentsFileName());
        IOUtils.Dispose(r, r2, w, dir);
    }

    // LUCENE-6505
    public virtual void TestNRTAfterSetUserDataWithoutCommit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        Dictionary<string, string> m = new Dictionary();
        m.Put("foo", "bar");
        w.SetLiveCommitData(m.EntrySet());
        // setLiveCommitData with no other changes should count as an NRT change:
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        IOUtils.Dispose(r2, r, w, dir);
    }

    // LUCENE-6505
    public virtual void TestNRTAfterSetUserDataWithCommit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        Dictionary<string, string> m = new Dictionary();
        m.Put("foo", "bar");
        w.SetLiveCommitData(m.EntrySet());
        w.Commit();
        // setLiveCommitData and also commit, with no other changes, should count as an NRT change:
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        IOUtils.Dispose(r, r2, w, dir);
    }

    // LUCENE-6523
    public virtual void TestCommitImmediatelyAfterNRTReopen()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        w.Commit();
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        w.Commit();
        AssertFalse(r.IsCurrent());
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        // segments_N should have changed:
        AssertNotEquals(r2.GetIndexCommit().GetSegmentsFileName(), r.GetIndexCommit().GetSegmentsFileName());
        IOUtils.Dispose(r, r2, w, dir);
    }

    public virtual void TestPendingDeleteDVGeneration()
    {
        // irony: currently we don't emulate windows well enough to work on windows!
        AssumeFalse("windows is not supported", Constants.WINDOWS);
        System.IO.DirectoryInfo path = CreateTempDir();
        // Use WindowsFS to prevent open files from being deleted:
        WindowsFS provider = new WindowsFS(path.GetFileSystem());
        System.IO.DirectoryInfo root = provider.WrapPath(path);
        // MMapDirectory doesn't work because it closes its file handles after mapping!
        IList<IDisposable> toClose = new List();
        using (FSDirectory dir = new NIOFSDirectory(root))
        using (IDisposable closeable = (() => IOUtils.Dispose(toClose)))
        {
            if (!(closeable != null))
                Debug.Fail("closeable!=null");
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetUseCompoundFile(false).SetMergePolicy(NoMergePolicy.INSTANCE).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(-1);
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(new StringField("id", "1", Field.Store.YES));
            d.Add(new NumericDocValuesField("nvd", 1));
            w.AddDocument(d);
            d = new Org.Apache.Lucene.Document.Document();
            d.Add(new StringField("id", "2", Field.Store.YES));
            d.Add(new NumericDocValuesField("nvd", 2));
            w.AddDocument(d);
            w.Flush();
            d = new Org.Apache.Lucene.Document.Document();
            d.Add(new StringField("id", "1", Field.Store.YES));
            d.Add(new NumericDocValuesField("nvd", 1));
            w.UpdateDocument(new Term("id", "1"), d);
            w.Commit();
            HashSet<string> files = new HashSet(Arrays.AsList(dir.ListAll()));
            int numIters = 10 + Random().NextInt(50);
            for (int i = 0; i < numIters; i++)
            {
                if (Random().NextBoolean())
                {
                    d = new Org.Apache.Lucene.Document.Document();
                    d.Add(new StringField("id", "1", Field.Store.YES));
                    d.Add(new NumericDocValuesField("nvd", 1));
                    w.UpdateDocument(new Term("id", "1"), d);
                }
                else if (Random().NextBoolean())
                {
                    w.DeleteDocuments(new Term("id", "2"));
                }
                else
                {
                    w.UpdateNumericDocValue(new Term("id", "1"), "nvd", 2);
                }

                w.PrepareCommit();
                IList<string> newFiles = new List(Arrays.AsList(dir.ListAll()));
                newFiles.RemoveAll(files);
                string randomFile = RandomPicks.RandomFrom(Random(), newFiles);
                toClose.Add(dir.OpenInput(randomFile, IOContext.DEFAULT));
                w.Rollback();
                iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetUseCompoundFile(false).SetMergePolicy(NoMergePolicy.INSTANCE).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(-1);
                w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
                ExpectThrows(typeof(System.IO.FileNotFoundException), (() => dir.DeleteFile(randomFile)));
            }

            w.Dispose();
        }
    }

    public virtual void TestPendingDeletionsRollbackWithReader()
    {
        // irony: currently we don't emulate Windows well enough to work on Windows!
        AssumeFalse("Windows is not supported", Constants.WINDOWS);
        System.IO.DirectoryInfo path = CreateTempDir();
        // Use WindowsFS to prevent open files from being deleted:
        WindowsFS provider = new WindowsFS(path.GetFileSystem());
        System.IO.DirectoryInfo root = provider.WrapPath(path);
        using (FSDirectory _dir = new NIOFSDirectory(root))
        {
            Org.Apache.Lucene.Store.Directory dir = new FilterDirectory(_dir);
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(new StringField("id", "1", Field.Store.YES));
            d.Add(new NumericDocValuesField("numval", 1));
            w.AddDocument(d);
            w.Commit();
            w.AddDocument(d);
            w.Flush();
            Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
            w.Rollback();
            // try-delete superfluous files (some will fail due to windows-fs)
            Org.Apache.Lucene.Index.IndexWriterConfig iwc2 = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            new Org.Apache.Lucene.Index.IndexWriter(dir, iwc2).Dispose();
            // test that we can index on top of pending deletions
            Org.Apache.Lucene.Index.IndexWriterConfig iwc3 = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc3);
            w.AddDocument(d);
            w.Commit();
            reader.Dispose();
            w.Dispose();
        }
    }

    public virtual void TestWithPendingDeletions()
    {
        // irony: currently we don't emulate Windows well enough to work on Windows!
        AssumeFalse("Windows is not supported", Constants.WINDOWS);
        System.IO.DirectoryInfo path = CreateTempDir();
        // Use WindowsFS to prevent open files from being deleted:
        WindowsFS provider = new WindowsFS(path.GetFileSystem());
        System.IO.DirectoryInfo root = provider.WrapPath(path);
        IndexCommit indexCommit;
        Org.Apache.Lucene.Index.DirectoryReader reader;
        // MMapDirectory doesn't work because it closes its file handles after mapping!
        using (FSDirectory dir = new NIOFSDirectory(root))
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(NoDeletionPolicy.INSTANCE);
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
            w.Commit();
            reader = DirectoryReader.Open(w);
            // we pull this commit to open it again later to check that we fail if a future file delete is
            // pending
            indexCommit = reader.GetIndexCommit();
            w.Dispose();
            w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(NoDeletionPolicy.INSTANCE));
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            w.Dispose();
            IndexInput @in = dir.OpenInput("segments_2", IOContext.DEFAULT);
            dir.DeleteFile("segments_2");
            AssertTrue(dir.GetPendingDeletions().Count > 0);
            // make sure we get NoSuchFileException if we try to delete and already-pending-delete file:
            ExpectThrows(typeof(System.IO.FileNotFoundException), (() => dir.DeleteFile("segments_2")));
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetIndexCommit(indexCommit)))
            {
                writer.AddDocument(new Org.Apache.Lucene.Document.Document());
                writer.Commit();
                AssertEquals(1, writer.GetDocStats().maxDoc);
                // now check that we moved to 3
                dir.OpenInput("segments_3", IOContext.DEFAULT).Dispose();
            }

            reader.Dispose();
            @in.Dispose();
        }
    }

    public virtual void TestPendingDeletesAlreadyWrittenFiles()
    {
        System.IO.DirectoryInfo path = CreateTempDir();
        // irony: currently we don't emulate Windows well enough to work on Windows!
        AssumeFalse("Windows is not supported", Constants.WINDOWS);
        // Use WindowsFS to prevent open files from being deleted:
        WindowsFS provider = new WindowsFS(path.GetFileSystem());
        System.IO.DirectoryInfo root = provider.WrapPath(path);
        // MMapDirectory doesn't work because it closes its file handles after mapping!
        using (FSDirectory dir = new NIOFSDirectory(root))
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
            w.Commit();
            IndexInput @in = dir.OpenInput("segments_1", IOContext.DEFAULT);
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            w.Dispose();
            AssertTrue(dir.GetPendingDeletions().Count > 0);
            // make sure we get NoSuchFileException if we try to delete and already-pending-delete file:
            ExpectThrows(typeof(System.IO.FileNotFoundException), (() => dir.DeleteFile("segments_1")));
            new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))).Dispose();
            @in.Dispose();
        }
    }

    public virtual void TestLeftoverTempFiles()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        w.Dispose();
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateTempOutput("_0", "bkd", IOContext.DEFAULT);
        string tempName = @out.GetName();
        @out.Dispose();
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        // Make sure IW deleted the unref'd file:
        try
        {
            dir.OpenInput(tempName, IOContext.DEFAULT);
            Fail("did not hit exception");
        }
        catch (FileNotFoundException e)
        {
        }
        catch (System.IO.FileNotFoundException e)
        {
        }

        w.Dispose();
        dir.Dispose();
    }

    [SkippableFact("requires running tests with biggish heap")]
    public virtual void TestMassiveField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        StringBuilder b = new StringBuilder();
        while (b.Length() <= IndexWriter.MAX_STORED_STRING_LENGTH)
        {
            b.Append("x ");
        }

        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        // doc.add(new TextField("big", b.toString(), Field.Store.YES));
        doc.Add(new StoredField("big", b.ToString()));
        Exception e = ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc)));
        AssertEquals("stored field \"big\" is too large (" + b.Length() + " characters) to store", e.GetMessage());
        // make sure writer is still usable:
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new StringField("id", "foo", Field.Store.YES));
        w.AddDocument(doc2);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRecordsIndexCreatedVersion()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.Commit();
        w.Dispose();
        AssertEquals(Version.LATEST.major, SegmentInfos.ReadLatestCommit(dir).GetIndexCreatedVersionMajor());
        dir.Dispose();
    }

    public virtual void TestFlushLargestWriter()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        int numDocs = IndexDocsForMultipleDWPTs(w);
        DocumentsWriterPerThread largestNonPendingWriter = w.docWriter.flushControl.FindLargestNonPendingWriter();
        AssertFalse(largestNonPendingWriter.IsFlushPending());
        int numRamDocs = w.NumRamDocs();
        int numDocsInDWPT = largestNonPendingWriter.GetNumDocsInRAM();
        AssertTrue(w.FlushNextBuffer());
        AssertTrue(largestNonPendingWriter.HasFlushed());
        AssertEquals(numRamDocs - numDocsInDWPT, w.NumRamDocs());
        // make sure it's not locked
        largestNonPendingWriter.Lock();
        largestNonPendingWriter.Unlock();
        if (Random().NextBoolean())
        {
            w.Commit();
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w, true, true);
        AssertEquals(numDocs, reader.NumDocs());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private int IndexDocsForMultipleDWPTs(Org.Apache.Lucene.Index.IndexWriter w)
    {
        ThreadWrapper[] threads = new ThreadWrapper[3];
        CountDownLatch latch = new CountDownLatch(threads.Length);
        int numDocsPerThread = 10 + Random().NextInt(30);
        // ensure we have more than on thread state
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new ThreadWrapper((() =>
            {
                latch.CountDown();
                try
                {
                    latch.Await();
                    for (int j = 0; j < numDocsPerThread; j++)
                    {
                        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                        doc.Add(new StringField("id", "foo", Field.Store.YES));
                        w.AddDocument(doc);
                    }
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException(e);
                }
            }));
            threads[i].Start();
        }

        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        return numDocsPerThread * threads.Length;
    }

    public virtual void TestNeverCheckOutOnFullFlush()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        IndexDocsForMultipleDWPTs(w);
        DocumentsWriterPerThread largestNonPendingWriter = w.docWriter.flushControl.FindLargestNonPendingWriter();
        AssertFalse(largestNonPendingWriter.IsFlushPending());
        AssertFalse(largestNonPendingWriter.HasFlushed());
        int threadPoolSize = w.docWriter.perThreadPool.Count();
        w.docWriter.flushControl.MarkForFullFlush();
        DocumentsWriterPerThread documentsWriterPerThread = w.docWriter.flushControl.CheckoutLargestNonPendingWriter();
        AssertNull(documentsWriterPerThread);
        AssertEquals(threadPoolSize, w.docWriter.flushControl.NumQueuedFlushes());
        w.docWriter.flushControl.AbortFullFlushes();
        AssertNull("was aborted", w.docWriter.flushControl.CheckoutLargestNonPendingWriter());
        AssertEquals(0, w.docWriter.flushControl.NumQueuedFlushes());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestApplyDeletesWithoutFlushes()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = new Org.Apache.Lucene.Index.IndexWriterConfig();
            AtomicBoolean flushDeletes = new AtomicBoolean();
            indexWriterConfig.SetFlushPolicy(new AnonymousFlushPolicy());
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig))
            {
                AssertEquals(0, w.docWriter.flushControl.GetDeleteBytesUsed());
                w.DeleteDocuments(new Term("foo", "bar"));
                long bytesUsed = w.docWriter.flushControl.GetDeleteBytesUsed();
                AssertTrue(bytesUsed + " > 0", bytesUsed > 0);
                w.DeleteDocuments(new Term("foo", "baz"));
                bytesUsed = w.docWriter.flushControl.GetDeleteBytesUsed();
                AssertTrue(bytesUsed + " > 0", bytesUsed > 0);
                AssertEquals(2, w.GetBufferedDeleteTermsSize());
                AssertEquals(0, w.GetFlushDeletesCount());
                flushDeletes.Set(true);
                w.DeleteDocuments(new Term("foo", "bar"));
                AssertEquals(0, w.docWriter.flushControl.GetDeleteBytesUsed());
                AssertEquals(1, w.GetFlushDeletesCount());
            }
        }
    }

    private sealed class AnonymousFlushPolicy : FlushPolicy
    {
        public override void OnChange(DocumentsWriterFlushControl control, DocumentsWriterPerThread perThread)
        {
            if (flushDeletes.Get())
            {
                control.SetApplyAllDeletes();
            }
        }
    }

    public virtual void TestDeletesAppliedOnFlush()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig()))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewField("id", "1", storedTextType));
                w.AddDocument(doc);
                w.UpdateDocument(new Term("id", "1"), doc);
                long deleteBytesUsed = w.docWriter.flushControl.GetDeleteBytesUsed();
                AssertTrue("deletedBytesUsed: " + deleteBytesUsed, deleteBytesUsed > 0);
                AssertEquals(0, w.GetFlushDeletesCount());
                AssertTrue(w.FlushNextBuffer());
                AssertEquals(1, w.GetFlushDeletesCount());
                AssertEquals(0, w.docWriter.flushControl.GetDeleteBytesUsed());
                w.DeleteAll();
                w.Commit();
                AssertEquals(2, w.GetFlushDeletesCount());
                if (Random().NextBoolean())
                {
                    w.DeleteDocuments(new Term("id", "1"));
                }
                else
                {
                    w.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField("foo", 1L));
                }

                deleteBytesUsed = w.docWriter.flushControl.GetDeleteBytesUsed();
                AssertTrue("deletedBytesUsed: " + deleteBytesUsed, deleteBytesUsed > 0);
                doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewField("id", "5", storedTextType));
                w.AddDocument(doc);
                AssertTrue(w.FlushNextBuffer());
                AssertEquals(0, w.docWriter.flushControl.GetDeleteBytesUsed());
                AssertEquals(3, w.GetFlushDeletesCount());
            }

            using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, new Org.Apache.Lucene.Index.IndexWriterConfig()))
            {
                int numDocs = Random().NextInt(1, 100);
                for (int i = 0; i < numDocs; i++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(NewField("id", "" + i, storedTextType));
                    w.AddDocument(doc);
                }

                for (int i = 0; i < numDocs; i++)
                {
                    if (Random().NextBoolean())
                    {
                        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                        doc.Add(NewField("id", "" + i, storedTextType));
                        w.UpdateDocument(new Term("id", "" + i), doc);
                    }
                }

                long deleteBytesUsed = w.w.docWriter.flushControl.GetDeleteBytesUsed();
                if (deleteBytesUsed > 0)
                {
                    AssertTrue(w.w.FlushNextBuffer());
                    AssertEquals(0, w.w.docWriter.flushControl.GetDeleteBytesUsed());
                }
            }
        }
    }

    public virtual void TestHoldLockOnLargestWriter()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        int numDocs = IndexDocsForMultipleDWPTs(w);
        DocumentsWriterPerThread largestNonPendingWriter = w.docWriter.flushControl.FindLargestNonPendingWriter();
        AssertFalse(largestNonPendingWriter.IsFlushPending());
        AssertFalse(largestNonPendingWriter.HasFlushed());
        CountDownLatch wait = new CountDownLatch(1);
        CountDownLatch locked = new CountDownLatch(1);
        ThreadWrapper lockThread = new ThreadWrapper((() =>
        {
            try
            {
                largestNonPendingWriter.Lock();
                locked.CountDown();
                wait.Await();
            }
            catch (InterruptedException e)
            {
                throw new InvalidOperationException(e);
            }
            finally
            {
                largestNonPendingWriter.Unlock();
            }
        }));
        lockThread.Start();
        ThreadWrapper flushThread = new ThreadWrapper((() =>
        {
            try
            {
                locked.Await();
                AssertTrue(w.FlushNextBuffer());
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(e);
            }
        }));
        flushThread.Start();
        locked.Await();
        // access a synced method to ensure we never lock while we hold the flush control monitor
        w.docWriter.flushControl.ActiveBytes();
        wait.CountDown();
        lockThread.Join();
        flushThread.Join();
        AssertTrue("largest DWPT should be flushed", largestNonPendingWriter.HasFlushed());
        // make sure it's not locked
        largestNonPendingWriter.Lock();
        largestNonPendingWriter.Unlock();
        if (Random().NextBoolean())
        {
            w.Commit();
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w, true, true);
        AssertEquals(numDocs, reader.NumDocs());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestCheckPendingFlushPostUpdate()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        HashSet<string> flushingThreads = Collections.SynchronizedSet(new HashSet());
        dir.FailOn(new AnonymousFailure());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetCheckPendingFlushUpdate(false).SetMaxBufferedDocs(int.MaxValue).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        AtomicBoolean done = new AtomicBoolean(false);
        int numThreads = 2 + Random().NextInt(3);
        CountDownLatch latch = new CountDownLatch(numThreads);
        HashSet<string> indexingThreads = new HashSet();
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        for (int i = 0; i < numThreads; i++)
        {
            threads[i] = new ThreadWrapper((() =>
            {
                latch.CountDown();
                int numDocs = 0;
                while (done.Get() == false)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new StringField("id", "foo", Field.Store.YES));
                    try
                    {
                        w.AddDocument(doc);
                    }
                    catch (Exception e)
                    {
                        throw new InvalidOperationException(e);
                    }

                    if (numDocs++ % 10 == 0)
                    {
                        Thread.Yield();
                    }
                }
            }));
            indexingThreads.Add(threads[i].GetName());
            threads[i].Start();
        }

        latch.Await();
        try
        {
            int numIters = Rarely() ? 1 + Random().NextInt(5) : 1;
            for (int i = 0; i < numIters; i++)
            {
                WaitForDocsInBuffers(w, Math.Min(2, threads.Length));
                w.Commit();
                AssertTrue(flushingThreads.ToString(), flushingThreads.Contains(Thread.CurrentThread().GetName()));
                flushingThreads.RetainAll(indexingThreads);
                AssertTrue(flushingThreads.ToString(), flushingThreads.IsEmpty());
            }

            w.GetConfig().SetCheckPendingFlushUpdate(true);
            numIters = 0;
            do
            {
                AssertFalse("should finish in less than 100 iterations", numIters++ >= 100);
                WaitForDocsInBuffers(w, Math.Min(2, threads.Length));
                w.Flush();
                flushingThreads.RetainAll(indexingThreads);
            }
            while (flushingThreads.IsEmpty());
        }
        finally
        {
            done.Set(true);
            for (int i = 0; i < numThreads; i++)
            {
                threads[i].Join();
            }

            IOUtils.Dispose(w, dir);
        }
    }

    private sealed class AnonymousFailure : MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (CallStackContains(typeof(DocumentsWriterPerThread), "flush"))
            {
                flushingThreads.Add(Thread.CurrentThread().GetName());
            }
        }
    }

    private static void WaitForDocsInBuffers(Org.Apache.Lucene.Index.IndexWriter w, int buffersWithDocs)
    {
        // wait until at least N DWPTs have a doc in order to observe who flushes the segments.
        while (true)
        {
            int numStatesWithDocs = 0;
            DocumentsWriterPerThreadPool perThreadPool = w.docWriter.perThreadPool;
            foreach (DocumentsWriterPerThread dwpt in perThreadPool)
            {
                dwpt.Lock();
                try
                {
                    if (dwpt.GetNumDocsInRAM() > 1)
                    {
                        numStatesWithDocs++;
                    }
                }
                finally
                {
                    dwpt.Unlock();
                }
            }

            if (numStatesWithDocs >= buffersWithDocs)
            {
                return;
            }
        }
    }

    public virtual void TestSoftUpdateDocuments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE).SetSoftDeletesField("soft_delete"));
        ExpectThrows(typeof(ArgumentException), (() => writer.SoftUpdateDocument(null, new Org.Apache.Lucene.Document.Document(), new NumericDocValuesField("soft_delete", 1))));
        ExpectThrows(typeof(ArgumentException), (() => writer.SoftUpdateDocument(new Term("id", "1"), new Org.Apache.Lucene.Document.Document())));
        ExpectThrows(typeof(ArgumentException), (() => writer.SoftUpdateDocuments(null, DummyArrays.AsList(new Org.Apache.Lucene.Document.Document()), new NumericDocValuesField("soft_delete", 1))));
        ExpectThrows(typeof(ArgumentException), (() => writer.SoftUpdateDocuments(new Term("id", "1"), DummyArrays.AsList(new Org.Apache.Lucene.Document.Document()))));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        Org.Apache.Lucene.Document.Field field = new NumericDocValuesField("soft_delete", 1);
        writer.SoftUpdateDocument(new Term("id", "1"), doc, field);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        AssertEquals(2, reader.DocFreq(new Term("id", "1")));
        IndexSearcher searcher = new IndexSearcher(reader);
        TopDocs topDocs = searcher.Search(new TermQuery(new Term("id", "1")), 10);
        AssertEquals(1, topDocs.totalHits.Value());
        Org.Apache.Lucene.Document.Document document = reader.StoredFields().Document(topDocs.scoreDocs[0].doc);
        AssertEquals("2", document["version"]);
        // update the on-disk version
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "3", Field.Store.YES));
        field = new NumericDocValuesField("soft_delete", 1);
        writer.SoftUpdateDocument(new Term("id", "1"), doc, field);
        Org.Apache.Lucene.Index.DirectoryReader oldReader = reader;
        reader = DirectoryReader.OpenIfChanged(reader, writer);
        AssertNotSame(reader, oldReader);
        oldReader.Dispose();
        searcher = new IndexSearcher(reader);
        topDocs = searcher.Search(new TermQuery(new Term("id", "1")), 10);
        AssertEquals(1, topDocs.totalHits.Value());
        document = reader.StoredFields().Document(topDocs.scoreDocs[0].doc);
        AssertEquals("3", document["version"]);
        // now delete it
        writer.UpdateDocValues(new Term("id", "1"), field);
        oldReader = reader;
        reader = DirectoryReader.OpenIfChanged(reader, writer);
        AssertNotSame(reader, oldReader);
        AssertNotNull(reader);
        oldReader.Dispose();
        searcher = new IndexSearcher(reader);
        topDocs = searcher.Search(new TermQuery(new Term("id", "1")), 10);
        AssertEquals(0, topDocs.totalHits.Value());
        int numSoftDeleted = 0;
        foreach (SegmentCommitInfo info in writer.CloneSegmentInfos())
        {
            numSoftDeleted += info.GetSoftDelCount();
        }

        IndexWriter.DocStats docStats = writer.GetDocStats();
        AssertEquals(docStats.maxDoc - docStats.numDocs, numSoftDeleted);
        foreach (LeafReaderContext context in reader.Leaves())
        {
            LeafReader leaf = context.Reader();
            AssertNull(((SegmentReader)(leaf)).GetHardLiveDocs());
        }

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSoftUpdatesConcurrently()
    {
        SoftUpdatesConcurrently(false);
    }

    public virtual void TestSoftUpdatesConcurrentlyMixedDeletes()
    {
        SoftUpdatesConcurrently(true);
    }

    public virtual void SoftUpdatesConcurrently(bool mixDeletes)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        indexWriterConfig.SetSoftDeletesField("soft_delete");
        AtomicBoolean mergeAwaySoftDeletes = new AtomicBoolean(Random().NextBoolean());
        if (mixDeletes == false)
        {
            indexWriterConfig.SetMergePolicy(new AnonymousOneMergeWrappingMergePolicy(indexWriterConfig.GetMergePolicy(), ((towrap) => new AnonymousOrgApacheLuceneIndexMergePolicyOneMerge(towrap.segments, mergeAwaySoftDeletes))));
        }

        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
        ThreadWrapper[] threads = new ThreadWrapper[2 + Random().NextInt(3)];
        CountDownLatch startLatch = new CountDownLatch(1);
        CountDownLatch started = new CountDownLatch(threads.Length);
        bool updateSeveralDocs = Random().NextBoolean();
        HashSet<string> ids = Collections.SynchronizedSet(new HashSet());
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new ThreadWrapper((() =>
            {
                try
                {
                    started.CountDown();
                    startLatch.Await();
                    for (int d = 0; d < 100; d++)
                    {
                        string id = String.ValueOf(Random().NextInt(10));
                        if (updateSeveralDocs)
                        {
                            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                            doc.Add(new StringField("id", id, Field.Store.YES));
                            if (mixDeletes && Random().NextBoolean())
                            {
                                if (Random().NextBoolean())
                                {
                                    writer.UpdateDocuments(new Term("id", id), DummyArrays.AsList(doc, doc));
                                }
                                else
                                {
                                    writer.UpdateDocuments(new TermQuery(new Term("id", id)), DummyArrays.AsList(doc, doc));
                                }
                            }
                            else
                            {
                                writer.SoftUpdateDocuments(new Term("id", id), DummyArrays.AsList(doc, doc), new NumericDocValuesField("soft_delete", 1));
                            }
                        }
                        else
                        {
                            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                            doc.Add(new StringField("id", id, Field.Store.YES));
                            if (mixDeletes && Random().NextBoolean())
                            {
                                writer.UpdateDocument(new Term("id", id), doc);
                            }
                            else
                            {
                                writer.SoftUpdateDocument(new Term("id", id), doc, new NumericDocValuesField("soft_delete", 1));
                            }
                        }

                        ids.Add(id);
                    }
                }
                catch (System.IO.IOException e)
                {
                    throw new InvalidOperationException(e);
                }
                catch (InterruptedException e)
                {
                    throw new InvalidOperationException(e);
                }
            }));
            threads[i].Start();
        }

        started.Await();
        startLatch.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        IndexSearcher searcher = new IndexSearcher(reader);
        foreach (string id in ids)
        {
            TopDocs topDocs = searcher.Search(new TermQuery(new Term("id", id)), 10);
            if (updateSeveralDocs)
            {
                AssertEquals(2, topDocs.totalHits.Value());
                AssertEquals(Math.Abs(topDocs.scoreDocs[0].doc - topDocs.scoreDocs[1].doc), 1);
            }
            else
            {
                AssertEquals(1, topDocs.totalHits.Value());
            }
        }

        if (mixDeletes == false)
        {
            foreach (LeafReaderContext context in reader.Leaves())
            {
                LeafReader leaf = context.Reader();
                AssertNull(((SegmentReader)(leaf)).GetHardLiveDocs());
            }
        }

        mergeAwaySoftDeletes.Set(true);
        // add a dummy doc to trigger a segment here
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Flush();
        writer.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader oldReader = reader;
        reader = DirectoryReader.OpenIfChanged(reader, writer);
        if (reader != null)
        {
            oldReader.Dispose();
            AssertNotSame(oldReader, reader);
        }
        else
        {
            reader = oldReader;
        }

        foreach (string id in ids)
        {
            if (updateSeveralDocs)
            {
                AssertEquals(2, reader.DocFreq(new Term("id", id)));
            }
            else
            {
                AssertEquals(1, reader.DocFreq(new Term("id", id)));
            }
        }

        int numSoftDeleted = 0;
        foreach (SegmentCommitInfo info in writer.CloneSegmentInfos())
        {
            numSoftDeleted += info.GetSoftDelCount() + info.GetDelCount();
        }

        IndexWriter.DocStats docStats = writer.GetDocStats();
        AssertEquals(docStats.maxDoc - docStats.numDocs, numSoftDeleted);
        writer.Commit();
        using (Org.Apache.Lucene.Index.DirectoryReader dirReader = DirectoryReader.Open(dir))
        {
            int delCount = 0;
            foreach (LeafReaderContext ctx in dirReader.Leaves())
            {
                SegmentCommitInfo segmentInfo = ((SegmentReader)(ctx.Reader())).GetSegmentInfo();
                delCount += segmentInfo.GetSoftDelCount() + segmentInfo.GetDelCount();
            }

            AssertEquals(numSoftDeleted, delCount);
        }

        IOUtils.Dispose(reader, writer, dir);
    }

    private sealed class AnonymousOneMergeWrappingMergePolicy : OneMergeWrappingMergePolicy
    {
        public override int NumDeletesToMerge(SegmentCommitInfo info, int delCount, IOSupplier<CodecReader> readerSupplier)
        {
            if (mergeAwaySoftDeletes.Get())
            {
                return base.NumDeletesToMerge(info, delCount, readerSupplier);
            }
            else
            {
                return 0;
            }
        }
    }

    private sealed class AnonymousFilterCodecReader : FilterCodecReader
    {
        public override CacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }

        public override Bits GetLiveDocs()
        {
            // everything is live
            return null;
        }

        public override int NumDocs()
        {
            return MaxDoc();
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexMergePolicyOneMerge : MergePolicy.OneMerge
    {
        public override CodecReader WrapForMerge(CodecReader reader)
        {
            if (mergeAwaySoftDeletes.Get())
            {
                return towrap.WrapForMerge(reader);
            }
            else
            {
                CodecReader wrapped = towrap.WrapForMerge(reader);
                return new AnonymousFilterCodecReader(wrapped);
            }
        }

        private readonly object arg1;
        private readonly AtomicBoolean mergeAwaySoftDeletes;
        public AnonymousOrgApacheLuceneIndexMergePolicyOneMerge(object arg1, AtomicBoolean mergeAwaySoftDeletes) : base(arg1)
        {
            this.mergeAwaySoftDeletes = mergeAwaySoftDeletes;
        }
    }

    public virtual void TestDeleteHappensBeforeWhileFlush()
    {
        CountDownLatch latch = new CountDownLatch(1);
        CountDownLatch inFlush = new CountDownLatch(1);
        using (Org.Apache.Lucene.Store.Directory dir = new AnonymousFilterDirectory(NewDirectory(), inFlush, latch))
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
            document.Add(new StringField("id", "1", Field.Store.YES));
            writer.AddDocument(document);
            ThreadWrapper t = new ThreadWrapper((() =>
            {
                try
                {
                    inFlush.Await();
                    writer.docWriter.flushControl.SetApplyAllDeletes();
                    if (Random().NextBoolean())
                    {
                        writer.UpdateDocument(new Term("id", "1"), document);
                    }
                    else
                    {
                        writer.DeleteDocuments(new Term("id", "1"));
                    }
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException(e);
                }
                finally
                {
                    latch.CountDown();
                }
            }));
            t.Start();
            using (IndexReader reader = DirectoryReader.Open(writer))
            {
                AssertEquals(1, reader.NumDocs());
            }

            t.Join();
        }
    }

    private sealed class AnonymousFilterDirectory : FilterDirectory
    {
        public override Org.Apache.Lucene.Store.IndexOutput CreateOutput(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            if (CallStackContains(typeof(IndexingChain), "flush"))
            {
                try
                {
                    inFlush.CountDown();
                    latch.Await();
                }
                catch (InterruptedException e)
                {
                    throw new InvalidOperationException(e);
                }
            }

            return base.CreateOutput(name, context);
        }

        private readonly Org.Apache.Lucene.Store.Directory @in;
        private readonly CountDownLatch inFlush;
        private readonly CountDownLatch latch;
        public AnonymousFilterDirectory(Org.Apache.Lucene.Store.Directory @in, CountDownLatch inFlush, CountDownLatch latch) : base(@in)
        {
            this.inFlush = inFlush;
            this.latch = latch;
        }
    }

    private static void AssertFiles(Org.Apache.Lucene.Index.IndexWriter writer)
    {
        Predicate<string> filter = ((file) => file.StartsWith("segments") == false && file.Equals("write.lock") == false);
        // remove segment files we don't know if we have committed and what is kept around
        HashSet<string> segFiles = new HashSet(writer.CloneSegmentInfos().Files(true)).Stream().Filter(filter).Collect(Collectors.ToSet());
        HashSet<string> dirFiles = DummyArrays.Stream(writer.GetDirectory().ListAll()).Filter(((file) => !ExtrasFS.IsExtra(file))).Filter(filter).Collect(Collectors.ToSet());
        AssertEquals(segFiles.Count, dirFiles.Count);
    }

    public virtual void TestFullyDeletedSegmentsReleaseFiles()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetRAMBufferSizeMB(int.MaxValue);
        // no auto flush
        config.SetMaxBufferedDocs(2);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "doc-0", Field.Store.YES));
        writer.AddDocument(d);
        writer.Flush();
        d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "doc-1", Field.Store.YES));
        writer.AddDocument(d);
        writer.DeleteDocuments(new Term("id", "doc-1"));
        AssertEquals(1, writer.CloneSegmentInfos().Count);
        writer.Flush();
        AssertEquals(1, writer.CloneSegmentInfos().Count);
        writer.Commit();
        AssertFiles(writer);
        AssertEquals(1, writer.CloneSegmentInfos().Count);
        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestSegmentInfoIsSnapshot()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetRAMBufferSizeMB(int.MaxValue);
        // no auto flush
        config.SetMaxBufferedDocs(2);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "doc-0", Field.Store.YES));
        writer.AddDocument(d);
        d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "doc-1", Field.Store.YES));
        writer.AddDocument(d);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        SegmentCommitInfo segmentInfo = ((SegmentReader)(reader.Leaves()[0].Reader())).GetSegmentInfo();
        SegmentCommitInfo originalInfo = ((SegmentReader)(reader.Leaves()[0].Reader())).GetOriginalSegmentInfo();
        AssertEquals(0, originalInfo.GetDelCount());
        AssertEquals(0, segmentInfo.GetDelCount());
        writer.DeleteDocuments(new Term("id", "doc-0"));
        writer.Commit();
        AssertEquals(0, segmentInfo.GetDelCount());
        AssertEquals(1, originalInfo.GetDelCount());
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestPreventChangingSoftDeletesField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetSoftDeletesField("my_deletes"));
        Org.Apache.Lucene.Document.Document v1 = new Org.Apache.Lucene.Document.Document();
        v1.Add(new StringField("id", "1", Field.Store.YES));
        v1.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(v1);
        Org.Apache.Lucene.Document.Document v2 = new Org.Apache.Lucene.Document.Document();
        v2.Add(new StringField("id", "1", Field.Store.YES));
        v2.Add(new StringField("version", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), v2, new NumericDocValuesField("my_deletes", 1));
        writer.Commit();
        writer.Dispose();
        foreach (SegmentCommitInfo si in SegmentInfos.ReadLatestCommit(dir))
        {
            FieldInfos fieldInfos = IndexWriter.ReadFieldInfos(si);
            AssertEquals("my_deletes", fieldInfos.GetSoftDeletesField());
            AssertTrue(fieldInfos.FieldInfo("my_deletes").IsSoftDeletesField());
        }

        ArgumentException illegalError = ExpectThrows(typeof(ArgumentException), (() => new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetSoftDeletesField("your_deletes"))));
        AssertEquals("cannot configure [your_deletes] as soft-deletes; " + "this index uses [my_deletes] as soft-deletes already", illegalError.GetMessage());
        Org.Apache.Lucene.Index.IndexWriterConfig softDeleteConfig = NewIndexWriterConfig().SetSoftDeletesField("my_deletes").SetMergePolicy(new SoftDeletesRetentionMergePolicy("my_deletes", MatchAllDocsQuery.New(), NewMergePolicy()));
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, softDeleteConfig);
        Org.Apache.Lucene.Document.Document tombstone = new Org.Apache.Lucene.Document.Document();
        tombstone.Add(new StringField("id", "tombstone", Field.Store.YES));
        tombstone.Add(new NumericDocValuesField("my_deletes", 1));
        writer.AddDocument(tombstone);
        writer.Flush();
        foreach (SegmentCommitInfo si in writer.CloneSegmentInfos())
        {
            FieldInfos fieldInfos = IndexWriter.ReadFieldInfos(si);
            AssertEquals("my_deletes", fieldInfos.GetSoftDeletesField());
            AssertTrue(fieldInfos.FieldInfo("my_deletes").IsSoftDeletesField());
        }

        writer.Dispose();
        // reopen writer without soft-deletes field should be prevented
        ArgumentException reopenError = ExpectThrows(typeof(ArgumentException), (() => new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig())));
        AssertEquals("this index has [my_deletes] as soft-deletes already" + " but soft-deletes field is not configured in IWC", reopenError.GetMessage());
        dir.Dispose();
    }

    public virtual void TestPreventAddingIndexesWithDifferentSoftDeletesField()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig().SetSoftDeletesField("soft_deletes_1"));
        for (int i = 0; i < 2; i++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(new StringField("id", "1", Field.Store.YES));
            d.Add(new StringField("version", Convert.ToString(i), Field.Store.YES));
            w1.SoftUpdateDocument(new Term("id", "1"), d, new NumericDocValuesField("soft_deletes_1", 1));
        }

        w1.Commit();
        w1.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig().SetSoftDeletesField("soft_deletes_2"));
        ArgumentException error = ExpectThrows(typeof(ArgumentException), (() => w2.AddIndexes(dir1)));
        AssertEquals("cannot configure [soft_deletes_2] as soft-deletes; this index uses [soft_deletes_1] as soft-deletes already", error.GetMessage());
        w2.Dispose();
        Org.Apache.Lucene.Store.Directory dir3 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetSoftDeletesField("soft_deletes_1");
        Org.Apache.Lucene.Index.IndexWriter w3 = new Org.Apache.Lucene.Index.IndexWriter(dir3, config);
        w3.AddIndexes(dir1);
        foreach (SegmentCommitInfo si in w3.CloneSegmentInfos())
        {
            FieldInfo softDeleteField = IndexWriter.ReadFieldInfos(si).FieldInfo("soft_deletes_1");
            AssertTrue(softDeleteField.IsSoftDeletesField());
        }

        w3.Dispose();
        IOUtils.Dispose(dir1, dir2, dir3);
    }

    public virtual void TestNotAllowUsingExistingFieldAsSoftDeletes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        for (int i = 0; i < 2; i++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(new StringField("id", "1", Field.Store.YES));
            if (Random().NextBoolean())
            {
                d.Add(new NumericDocValuesField("dv_field", 1));
                w.UpdateDocument(new Term("id", "1"), d);
            }
            else
            {
                w.SoftUpdateDocument(new Term("id", "1"), d, new NumericDocValuesField("dv_field", 1));
            }
        }

        w.Commit();
        w.Dispose();
        string softDeletesField = Random().NextBoolean() ? "id" : "dv_field";
        ArgumentException error = ExpectThrows(typeof(ArgumentException), (() =>
        {
            Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetSoftDeletesField(softDeletesField);
            new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        }));
        AssertEquals("cannot configure [" + softDeletesField + "] as soft-deletes;" + " this index uses [" + softDeletesField + "] as non-soft-deletes already", error.GetMessage());
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetSoftDeletesField("non-existing-field");
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBrokenPayload()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Token token = new Token("bar", 0, 3);
        BytesRef evil = NewBytesRef(new byte[1024]);
        // offset + length is now out of bounds.
        evil.offset = 1000;
        token.SetPayload(evil);
        doc.Add(new TextField("foo", new CannedTokenStream(token)));
        ExpectThrows(typeof(IndexOutOfBoundsException), (() => w.AddDocument(doc)));
        w.Dispose();
        d.Dispose();
    }

    public virtual void TestSoftAndHardLiveDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        string softDeletesField = "soft_delete";
        indexWriterConfig.SetSoftDeletesField(softDeletesField);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
        HashSet<int> uniqueDocs = new HashSet();
        for (int i = 0; i < 100; i++)
        {
            int docId = Random().NextInt(5);
            uniqueDocs.Add(docId);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", String.ValueOf(docId), Field.Store.YES));
            if (docId % 2 == 0)
            {
                writer.UpdateDocument(new Term("id", String.ValueOf(docId)), doc);
            }
            else
            {
                writer.SoftUpdateDocument(new Term("id", String.ValueOf(docId)), doc, new NumericDocValuesField(softDeletesField, 0));
            }

            if (Random().NextBoolean())
            {
                AssertHardLiveDocs(writer, uniqueDocs);
            }
        }

        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        AssertHardLiveDocs(writer, uniqueDocs);
        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestAbortFullyDeletedSegment()
    {
        AtomicBoolean abortMergeBeforeCommit = new AtomicBoolean();
        OneMergeWrappingMergePolicy mergePolicy = new AnonymousOneMergeWrappingMergePolicy1(NewMergePolicy(), ((toWrap) => new AnonymousOrgApacheLuceneIndexMergePolicyOneMerge1(toWrap.segments, abortMergeBeforeCommit)));
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig().SetMergePolicy(mergePolicy).SetCommitOnClose(false);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
        writer.AddDocument(Collections.SingletonList(new StringField("id", "1", Field.Store.YES)));
        writer.Flush();
        writer.DeleteDocuments(new Term("id", "1"));
        abortMergeBeforeCommit.Set(true);
        writer.Flush();
        writer.ForceMerge(1);
        IOUtils.Dispose(writer, dir);
    }

    private sealed class AnonymousOneMergeWrappingMergePolicy1 : OneMergeWrappingMergePolicy
    {
        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            return true;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexMergePolicyOneMerge1 : MergePolicy.OneMerge
    {
        internal override void OnMergeComplete()
        {
            base.OnMergeComplete();
            if (abortMergeBeforeCommit.Get())
            {
                SetAborted();
            }
        }

        private readonly object arg1;
        private readonly AtomicBoolean abortMergeBeforeCommit;
        public AnonymousOrgApacheLuceneIndexMergePolicyOneMerge1(object arg1, AtomicBoolean abortMergeBeforeCommit) : base(arg1)
        {
            this.abortMergeBeforeCommit = abortMergeBeforeCommit;
        }
    }

    private void AssertHardLiveDocs(Org.Apache.Lucene.Index.IndexWriter writer, HashSet<int> uniqueDocs)
    {
        using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(uniqueDocs.Count, reader.NumDocs());
            IList<LeafReaderContext> leaves = reader.Leaves();
            foreach (LeafReaderContext ctx in leaves)
            {
                LeafReader leaf = ctx.Reader();
                AssertTrue(leaf is SegmentReader);
                SegmentReader sr = (SegmentReader)(leaf);
                if (sr.GetHardLiveDocs() != null)
                {
                    Terms id = sr.Terms("id");
                    Org.Apache.Lucene.Index.TermsEnum iterator = id.GetEnumerator();
                    Bits hardLiveDocs = sr.GetHardLiveDocs();
                    Bits liveDocs = sr.GetLiveDocs();
                    foreach (int dId in uniqueDocs)
                    {
                        bool mustBeHardDeleted = dId % 2 == 0;
                        if (iterator.SeekExact(NewBytesRef(dId.ToString())))
                        {
                            PostingsEnum postings = iterator.Postings(null);
                            while (postings.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                            {
                                if (liveDocs[postings.DocID()])
                                {
                                    AssertTrue(hardLiveDocs[postings.DocID()]);
                                }
                                else if (mustBeHardDeleted)
                                {
                                    AssertFalse(hardLiveDocs[postings.DocID()]);
                                }
                                else
                                {
                                    AssertTrue(hardLiveDocs[postings.DocID()]);
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    public virtual void TestSetIndexCreatedVersion()
    {
        ArgumentException e = ExpectThrows(typeof(ArgumentException), (() => new Org.Apache.Lucene.Index.IndexWriterConfig().SetIndexCreatedVersionMajor(Version.LATEST.major + 1)));
        AssertEquals("indexCreatedVersionMajor may not be in the future: current major version is " + Version.LATEST.major + ", but got: " + (Version.LATEST.major + 1), e.GetMessage());
        e = ExpectThrows(typeof(ArgumentException), (() => new Org.Apache.Lucene.Index.IndexWriterConfig().SetIndexCreatedVersionMajor(Version.LATEST.major - 2)));
        AssertEquals("indexCreatedVersionMajor may not be less than the minimum supported version: " + (Version.LATEST.major - 1) + ", but got: " + (Version.LATEST.major - 2), e.GetMessage());
        for (int previousMajor = Version.LATEST.major - 1; previousMajor <= Version.LATEST.major; previousMajor++)
        {
            for (int newMajor = Version.LATEST.major - 1; newMajor <= Version.LATEST.major; newMajor++)
            {
                foreach (Org.Apache.Lucene.Index.IndexWriterConfig.OpenMode openMode in OpenMode.Values())
                {
                    using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
                    {
                        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetIndexCreatedVersionMajor(previousMajor)))
                        {
                            if (!(w != null))
                                Debug.Fail("w!=null");
                        }

                        SegmentInfos infos = SegmentInfos.ReadLatestCommit(dir);
                        AssertEquals(previousMajor, infos.GetIndexCreatedVersionMajor());
                        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetOpenMode(openMode).SetIndexCreatedVersionMajor(newMajor)))
                        {
                            if (!(w != null))
                                Debug.Fail("w!=null");
                        }

                        infos = SegmentInfos.ReadLatestCommit(dir);
                        if (openMode == OpenMode.CREATE)
                        {
                            AssertEquals(newMajor, infos.GetIndexCreatedVersionMajor());
                        }
                        else
                        {
                            AssertEquals(previousMajor, infos.GetIndexCreatedVersionMajor());
                        }
                    }
                }
            }
        }
    }

    // see LUCENE-8639
    public virtual void TestFlushWhileStartingNewThreads()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        AssertEquals(1, w.docWriter.perThreadPool.Count);
        CountDownLatch latch = new CountDownLatch(1);
        ThreadWrapper thread = new ThreadWrapper((() =>
        {
            latch.CountDown();
            IList<IDisposable> states = new List();
            try
            {
                for (int i = 0; i < 100; i++)
                {
                    DocumentsWriterPerThread state = w.docWriter.perThreadPool.GetAndLock();
                    states.Add(state.Unlock());
                    state.deleteQueue.GetNextSequenceNumber();
                }
            }
            finally
            {
                IOUtils.CloseWhileHandlingException(states);
            }
        }));
        thread.Start();
        latch.Await();
        w.docWriter.flushControl.MarkForFullFlush();
        thread.Join();
        w.docWriter.flushControl.AbortFullFlushes();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRefreshAndRollbackConcurrently()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        AtomicBoolean stopped = new AtomicBoolean();
        Semaphore indexedDocs = new Semaphore(0);
        ThreadWrapper indexer = new ThreadWrapper((() =>
        {
            while (stopped.Get() == false)
            {
                try
                {
                    string id = Convert.ToString(Random().NextInt(100));
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new StringField("id", id, Field.Store.YES));
                    w.UpdateDocument(new Term("id", id), doc);
                    indexedDocs.Release(1);
                }
                catch (System.IO.IOException e)
                {
                    throw new InvalidOperationException(e);
                }
                catch (ObjectDisposedException ignored)
                {
                    return;
                }
            }
        }));
        SearcherManager sm = new SearcherManager(w, new SearcherFactory());
        ThreadWrapper refresher = new ThreadWrapper((() =>
        {
            while (stopped.Get() == false)
            {
                try
                {
                    sm.MaybeRefreshBlocking();
                }
                catch (System.IO.IOException e)
                {
                    throw new InvalidOperationException(e);
                }
                catch (ObjectDisposedException ignored)
                {
                    return;
                }
            }
        }));
        try
        {
            indexer.Start();
            refresher.Start();
            indexedDocs.Acquire(1 + Random().NextInt(100));
            w.Rollback();
        }
        finally
        {
            stopped.Set(true);
            indexer.Join();
            refresher.Join();
            Exception e = w.GetTragicException();
            IOSupplier<string> supplier = (() =>
            {
                if (e != null)
                {
                    System.IO.StringWriter writer = new System.IO.StringWriter();
                    using (PrintWriter printWriter = new PrintWriter(writer))
                    {
                        e.PrintStackTrace(printWriter);
                    }

                    return writer.ToString();
                }
                else
                {
                    return "";
                }
            });
            AssertNull("should not consider ACE a tragedy on a closed IW: " + supplier.Get(), w.GetTragicException());
            IOUtils.Dispose(sm, dir);
        }
    }

    public virtual void TestCloseableQueue()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            IndexWriter.EventQueue queue = new IndexWriter.EventQueue(writer);
            AtomicInt32 executed = new AtomicInt32(0);
            queue.Add(((w) =>
            {
                AssertNotNull(w);
                executed.IncrementAndGet();
            }));
            queue.Add(((w) =>
            {
                AssertNotNull(w);
                executed.IncrementAndGet();
            }));
            queue.ProcessEvents();
            AssertEquals(2, executed.Get());
            queue.ProcessEvents();
            AssertEquals(2, executed.Get());
            queue.Add(((w) =>
            {
                AssertNotNull(w);
                executed.IncrementAndGet();
            }));
            queue.Add(((w) =>
            {
                AssertNotNull(w);
                executed.IncrementAndGet();
            }));
            ThreadWrapper t = new ThreadWrapper((() =>
            {
                try
                {
                    queue.ProcessEvents();
                }
                catch (System.IO.IOException e)
                {
                    throw new InvalidOperationException(e);
                }
                catch (ObjectDisposedException ex)
                {
                }
            }));
            t.Start();
            queue.Dispose();
            t.Join();
            AssertEquals(4, executed.Get());
            ExpectThrows(typeof(ObjectDisposedException), (() => queue.ProcessEvents()));
            ExpectThrows(typeof(ObjectDisposedException), (() => queue.Add(((w) =>
            {
            }))));
        }
    }

    public virtual void TestRandomOperations()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMergePolicy(new AnonymousFilterMergePolicy2(NewMergePolicy()));
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc))
        using (SearcherManager sm = new SearcherManager(writer, new SearcherFactory()))
        {
            Semaphore numOperations = new Semaphore(10 + Random().NextInt(1000));
            bool singleDoc = Random().NextBoolean();
            ThreadWrapper[] threads = new ThreadWrapper[1 + Random().NextInt(4)];
            CountDownLatch latch = new CountDownLatch(threads.Length);
            for (int i = 0; i < threads.Length; i++)
            {
                threads[i] = new ThreadWrapper((() =>
                {
                    latch.CountDown();
                    try
                    {
                        latch.Await();
                        while (numOperations.TryAcquire())
                        {
                            string id = singleDoc ? "1" : Convert.ToString(Random().NextInt(10));
                            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                            doc.Add(new StringField("id", id, Field.Store.YES));
                            if (Random().NextInt(10) <= 2)
                            {
                                writer.UpdateDocument(new Term("id", id), doc);
                            }
                            else if (Random().NextInt(10) <= 2)
                            {
                                writer.DeleteDocuments(new Term("id", id));
                            }
                            else
                            {
                                writer.AddDocument(doc);
                            }

                            if (Random().NextInt(100) < 10)
                            {
                                sm.MaybeRefreshBlocking();
                            }

                            if (Random().NextInt(100) < 5)
                            {
                                writer.Commit();
                            }

                            if (Random().NextInt(100) < 1)
                            {
                                writer.ForceMerge(1 + Random().NextInt(10), Random().NextBoolean());
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        throw new InvalidOperationException(e);
                    }
                }));
                threads[i].Start();
            }

            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }
        }
    }

    private sealed class AnonymousFilterMergePolicy2 : FilterMergePolicy
    {
        internal readonly bool keepFullyDeletedSegment = Random().NextBoolean();
        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            return keepFullyDeletedSegment;
        }
    }

    public virtual void TestRandomOperationsWithSoftDeletes()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        AtomicInt32 seqNo = new AtomicInt32(-1);
        AtomicInt32 retainingSeqNo = new AtomicInt32();
        iwc.SetSoftDeletesField("soft_deletes");
        iwc.SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_deletes", (() => LongPoint.NewRangeQuery("seq_no", retainingSeqNo.LongValue(), long.MaxValue)), NewMergePolicy()));
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc))
        using (SearcherManager sm = new SearcherManager(writer, new SearcherFactory()))
        {
            Semaphore numOperations = new Semaphore(10 + Random().NextInt(1000));
            bool singleDoc = Random().NextBoolean();
            ThreadWrapper[] threads = new ThreadWrapper[1 + Random().NextInt(4)];
            CountDownLatch latch = new CountDownLatch(threads.Length);
            for (int i = 0; i < threads.Length; i++)
            {
                threads[i] = new ThreadWrapper((() =>
                {
                    latch.CountDown();
                    try
                    {
                        latch.Await();
                        while (numOperations.TryAcquire())
                        {
                            string id = singleDoc ? "1" : Convert.ToString(Random().NextInt(10));
                            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                            doc.Add(new StringField("id", id, Field.Store.YES));
                            doc.Add(new LongPoint("seq_no", seqNo.GetAndIncrement()));
                            if (Random().NextInt(10) <= 2)
                            {
                                if (Random().NextBoolean())
                                {
                                    doc.Add(new NumericDocValuesField(iwc.softDeletesField, 1));
                                }

                                writer.SoftUpdateDocument(new Term("id", id), doc, new NumericDocValuesField(iwc.softDeletesField, 1));
                            }
                            else
                            {
                                writer.AddDocument(doc);
                            }

                            if (Random().NextInt(100) < 10)
                            {
                                int min = retainingSeqNo.Get();
                                int max = seqNo.Get();
                                if (min < max && Random().NextBoolean())
                                {
                                    retainingSeqNo.CompareAndSet(min, min - Random().NextInt(max - min));
                                }
                            }

                            if (Random().NextInt(100) < 10)
                            {
                                sm.MaybeRefreshBlocking();
                            }

                            if (Random().NextInt(100) < 5)
                            {
                                writer.Commit();
                            }

                            if (Random().NextInt(100) < 1)
                            {
                                writer.ForceMerge(1 + Random().NextInt(10), Random().NextBoolean());
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        throw new InvalidOperationException(e);
                    }
                }));
                threads[i].Start();
            }

            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }
        }
    }

    public virtual void TestMaxCompletedSequenceNumber()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig()))
        {
            AssertEquals(1, writer.AddDocument(new Org.Apache.Lucene.Document.Document()));
            AssertEquals(2, writer.UpdateDocument(new Term("foo", "bar"), new Org.Apache.Lucene.Document.Document()));
            writer.FlushNextBuffer();
            AssertEquals(3, writer.Commit());
            AssertEquals(4, writer.AddDocument(new Org.Apache.Lucene.Document.Document()));
            AssertEquals(4, writer.GetMaxCompletedSequenceNumber());
            // commit moves seqNo by 2 since there is one DWPT that could still be in-flight
            AssertEquals(6, writer.Commit());
            AssertEquals(6, writer.GetMaxCompletedSequenceNumber());
            AssertEquals(7, writer.AddDocument(new Org.Apache.Lucene.Document.Document()));
            DirectoryReader.Open(writer).Dispose();
            // getReader moves seqNo by 2 since there is one DWPT that could still be in-flight
            AssertEquals(9, writer.GetMaxCompletedSequenceNumber());
        }

        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        using (SearcherManager manager = new SearcherManager(writer, new SearcherFactory()))
        {
            CountDownLatch start = new CountDownLatch(1);
            int numDocs = TEST_NIGHTLY ? TestUtil.NextInt(Random(), 100, 600) : TestUtil.NextInt(Random(), 10, 60);
            AtomicInt64 maxCompletedSeqID = new AtomicInt64(-1);
            ThreadWrapper[] threads = new ThreadWrapper[2 + Random().NextInt(2)];
            for (int i = 0; i < threads.Length; i++)
            {
                int idx = i;
                threads[i] = new ThreadWrapper((() =>
                {
                    try
                    {
                        start.Await();
                        for (int j = 0; j < numDocs; j++)
                        {
                            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                            string id = idx + "-" + j;
                            doc.Add(new StringField("id", id, Field.Store.NO));
                            long seqNo = writer.AddDocument(doc);
                            if (maxCompletedSeqID.Get() < seqNo)
                            {
                                long maxCompletedSequenceNumber = writer.GetMaxCompletedSequenceNumber();
                                manager.MaybeRefreshBlocking();
                                maxCompletedSeqID.UpdateAndGet(((oldVal) => Math.Max(oldVal, maxCompletedSequenceNumber)));
                            }

                            IndexSearcher acquire = manager.Acquire();
                            try
                            {
                                AssertEquals(1, acquire.Search(new TermQuery(new Term("id", id)), 10).totalHits.Value());
                            }
                            finally
                            {
                                manager.Release(acquire);
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        throw new InvalidOperationException(e);
                    }
                }));
                threads[i].Start();
            }

            start.CountDown();
            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }
        }
    }

    public virtual void TestEnsureMaxSeqNoIsAccurateDuringFlush()
    {
        AtomicReference<CountDownLatch> waitRef = new AtomicReference(new CountDownLatch(0));
        AtomicReference<CountDownLatch> arrivedRef = new AtomicReference(new CountDownLatch(0));
        InfoStream stream = new AnonymousInfoStream1(arrivedRef, waitRef);
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        indexWriterConfig.SetInfoStream(stream);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new AnonymousOrgApacheLuceneIndexIndexWriter(dir, indexWriterConfig))
        {
            // we produce once DWPT with 1 doc
            writer.AddDocument(new Org.Apache.Lucene.Document.Document());
            AssertEquals(1, writer.docWriter.perThreadPool.Count);
            long maxCompletedSequenceNumber = writer.GetMaxCompletedSequenceNumber();
            // safe the seqNo and use the latches to block this DWPT such that a refresh must wait for it
            waitRef.Set(new CountDownLatch(1));
            arrivedRef.Set(new CountDownLatch(1));
            ThreadWrapper waiterThread = new ThreadWrapper((() =>
            {
                try
                {
                    writer.AddDocument(new Org.Apache.Lucene.Document.Document());
                }
                catch (System.IO.IOException e)
                {
                    throw new InvalidOperationException(e);
                }
            }));
            waiterThread.Start();
            arrivedRef.Get().Await();
            ThreadWrapper refreshThread = new ThreadWrapper((() =>
            {
                try
                {
                    DirectoryReader.Open(writer).Dispose();
                }
                catch (System.IO.IOException e)
                {
                    throw new InvalidOperationException(e);
                }
            }));
            DocumentsWriterDeleteQueue deleteQueue = writer.docWriter.deleteQueue;
            refreshThread.Start();
            // now we wait until the refresh has swapped the deleted queue and assert that
            // we see an accurate seqId
            while (writer.docWriter.deleteQueue == deleteQueue)
            {
                // busy wait for refresh to swap the queue
                Thread.Yield();
            }

            try
            {
                AssertEquals(maxCompletedSequenceNumber, writer.GetMaxCompletedSequenceNumber());
            }
            finally
            {
                waitRef.Get().CountDown();
                waiterThread.Join();
                refreshThread.Join();
            }

            AssertEquals(maxCompletedSequenceNumber + 2, writer.GetMaxCompletedSequenceNumber());
        }
    }

    private sealed class AnonymousInfoStream1 : InfoStream
    {
        public override void Message(string component, string message)
        {
            if ("TP".Equals(component) && "DocumentsWriterPerThread addDocuments start".Equals(message))
            {
                try
                {
                    arrivedRef.Get().CountDown();
                    waitRef.Get().Await();
                }
                catch (InterruptedException e)
                {
                    throw new InvalidOperationException(e);
                }
            }
        }

        public override bool IsEnabled(string component)
        {
            return "TP".Equals(component);
        }

        public override void Dispose()
        {
        }

        private readonly AtomicReference<CountDownLatch> arrivedRef;
        private readonly AtomicReference<CountDownLatch> waitRef;
        public AnonymousInfoStream1(AtomicReference<CountDownLatch> arrivedRef, AtomicReference<CountDownLatch> waitRef)
        {
            this.arrivedRef = arrivedRef;
            this.waitRef = waitRef;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexIndexWriter : Org.Apache.Lucene.Index.IndexWriter
    {
        protected override bool IsEnableTestPoints()
        {
            return true;
        }
    }

    public virtual void TestSegmentCommitInfoId()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            SegmentInfos segmentCommitInfos;
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("num", 1));
                doc.Add(new StringField("id", "1", Field.Store.NO));
                writer.AddDocument(doc);
                doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("num", 1));
                doc.Add(new StringField("id", "2", Field.Store.NO));
                writer.AddDocument(doc);
                writer.Commit();
                segmentCommitInfos = SegmentInfos.ReadLatestCommit(dir);
                byte[] id = segmentCommitInfos.Info(0).GetId();
                byte[] segInfoId = segmentCommitInfos.Info(0).info.GetId();
                writer.UpdateNumericDocValue(new Term("id", "1"), "num", 2);
                writer.Commit();
                segmentCommitInfos = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals(1, segmentCommitInfos.Count);
                AssertNotEquals(StringHelper.IdToString(id), StringHelper.IdToString(segmentCommitInfos.Info(0).GetId()));
                AssertEquals(StringHelper.IdToString(segInfoId), StringHelper.IdToString(segmentCommitInfos.Info(0).info.GetId()));
                id = segmentCommitInfos.Info(0).GetId();
                // second segment
                writer.AddDocument(new Org.Apache.Lucene.Document.Document());
                writer.Commit();
                segmentCommitInfos = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals(2, segmentCommitInfos.Count);
                AssertEquals(StringHelper.IdToString(id), StringHelper.IdToString(segmentCommitInfos.Info(0).GetId()));
                AssertEquals(StringHelper.IdToString(segInfoId), StringHelper.IdToString(segmentCommitInfos.Info(0).info.GetId()));
                doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("num", 5));
                doc.Add(new StringField("id", "1", Field.Store.NO));
                writer.UpdateDocument(new Term("id", "1"), doc);
                writer.Commit();
                segmentCommitInfos = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals(3, segmentCommitInfos.Count);
                AssertNotEquals(StringHelper.IdToString(id), StringHelper.IdToString(segmentCommitInfos.Info(0).GetId()));
                AssertEquals(StringHelper.IdToString(segInfoId), StringHelper.IdToString(segmentCommitInfos.Info(0).info.GetId()));
            }

            using (Org.Apache.Lucene.Store.Directory dir2 = NewDirectory())
            using (Org.Apache.Lucene.Index.IndexWriter writer2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, new Org.Apache.Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
            {
                writer2.AddIndexes(dir);
                writer2.Commit();
                SegmentInfos infos2 = SegmentInfos.ReadLatestCommit(dir2);
                AssertEquals(infos2.Count, segmentCommitInfos.Count);
                for (int i = 0; i < infos2.Count(); i++)
                {
                    AssertEquals(StringHelper.IdToString(infos2.Info(i).GetId()), StringHelper.IdToString(segmentCommitInfos.Info(i).GetId()));
                    AssertEquals(StringHelper.IdToString(infos2.Info(i).info.GetId()), StringHelper.IdToString(segmentCommitInfos.Info(i).info.GetId()));
                }
            }
        }

        HashSet<string> ids = new HashSet();
        for (int i = 0; i < 2; i++)
        {
            using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("num", 1));
                doc.Add(new StringField("id", "1", Field.Store.NO));
                writer.AddDocument(doc);
                writer.Commit();
                SegmentInfos segmentCommitInfos = SegmentInfos.ReadLatestCommit(dir);
                string id = StringHelper.IdToString(segmentCommitInfos.Info(0).GetId());
                AssertTrue(ids.Add(id));
                writer.UpdateNumericDocValue(new Term("id", "1"), "num", 2);
                writer.Commit();
                segmentCommitInfos = SegmentInfos.ReadLatestCommit(dir);
                id = StringHelper.IdToString(segmentCommitInfos.Info(0).GetId());
                AssertTrue(ids.Add(id));
            }
        }
    }

    public virtual void TestMergeZeroDocsMergeIsClosedOnce()
    {
        LogDocMergePolicy keepAllSegments = new AnonymousLogDocMergePolicy();
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetMergePolicy(new OneMergeWrappingMergePolicy(keepAllSegments, ((merge) =>
            {
                SetOnce<bool> onlyFinishOnce = new SetOnce();
                return new AnonymousOrgApacheLuceneIndexMergePolicyOneMerge2(merge.segments, onlyFinishOnce);
            })))))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", "1", Field.Store.NO));
                writer.AddDocument(doc);
                writer.Flush();
                writer.AddDocument(doc);
                writer.Flush();
                writer.DeleteDocuments(new Term("id", "1"));
                writer.Flush();
                AssertEquals(2, writer.GetSegmentCount());
                AssertEquals(0, writer.GetDocStats().numDocs);
                AssertEquals(2, writer.GetDocStats().maxDoc);
                writer.ForceMerge(1);
            }
        }
    }

    private sealed class AnonymousLogDocMergePolicy : LogDocMergePolicy
    {
        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            return true;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexMergePolicyOneMerge2 : MergePolicy.OneMerge
    {
        public override void MergeFinished(bool success, bool segmentDropped)
        {
            base.MergeFinished(success, segmentDropped);
            onlyFinishOnce.Set(true);
        }

        private readonly object arg1;
        private readonly SetOnce<bool> onlyFinishOnce;
        public AnonymousOrgApacheLuceneIndexMergePolicyOneMerge2(object arg1, SetOnce<bool> onlyFinishOnce) : base(arg1)
        {
            this.onlyFinishOnce = onlyFinishOnce;
        }
    }

    public virtual void TestMergeOnCommitKeepFullyDeletedSegments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMaxFullFlushMergeWaitMillis(30 * 1000);
        iwc.mergePolicy = new AnonymousFilterMergePolicy3(NewMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "1", Field.Store.YES));
        w.AddDocument(d);
        w.Commit();
        w.UpdateDocument(new Term("id", "1"), d);
        w.Commit();
        using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w))
        {
            AssertEquals(1, reader.NumDocs());
        }

        IOUtils.Dispose(w, dir);
    }

    private sealed class AnonymousFilterMergePolicy3 : FilterMergePolicy
    {
        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            return true;
        }

        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            IList<SegmentCommitInfo> fullyDeletedSegments = segmentInfos.AsList().Stream().Filter(((s) => s.info.MaxDoc() - s.GetDelCount() == 0)).ToList();
            if (fullyDeletedSegments.IsEmpty())
            {
                return null;
            }

            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
            spec.Add(new Org.Apache.Lucene.Index.MergePolicy.OneMerge(fullyDeletedSegments));
            return spec;
        }
    }

    public virtual void TestPendingNumDocs()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            int numDocs = Random().NextInt(100);
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                    d.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
                    writer.AddDocument(d);
                    AssertEquals(i + 1L, writer.GetPendingNumDocs());
                }

                AssertEquals(numDocs, writer.GetPendingNumDocs());
                writer.Flush();
                AssertEquals(numDocs, writer.GetPendingNumDocs());
            }

            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                AssertEquals(numDocs, writer.GetPendingNumDocs());
            }
        }
    }

    public virtual void TestIndexWriterBlocksOnStall()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                DocumentsWriterStallControl stallControl = writer.GetDocsWriter().flushControl.stallControl;
                stallControl.UpdateStalled(true);
                ThreadWrapper[] threads = new ThreadWrapper[Random().NextInt(3) + 1];
                AtomicInt64 numThreadsCompleted = new AtomicInt64(0);
                for (int i = 0; i < threads.Length; i++)
                {
                    threads[i] = new ThreadWrapper((() =>
                    {
                        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                        d.Add(new StringField("id", Convert.ToString(0), Field.Store.YES));
                        try
                        {
                            writer.AddDocument(d);
                        }
                        catch (System.IO.IOException e)
                        {
                            throw new InvalidOperationException(e);
                        }

                        numThreadsCompleted.IncrementAndGet();
                    }));
                    threads[i].Start();
                }

                try
                {
                    for (int i = 0; i < 10; i++)
                    {
                        lock (stallControl)
                        {
                            stallControl.NotifyAll();
                        }

                        while (stallControl.GetNumWaiting() != threads.Length)
                        {
                            // wait for all threads to be stalled again
                            AssertEquals(0, writer.GetPendingNumDocs());
                            AssertEquals(0, numThreadsCompleted.Get());
                        }
                    }
                }
                finally
                {
                    stallControl.UpdateStalled(false);
                    foreach (ThreadWrapper t in threads)
                    {
                        t.Join();
                    }
                }

                writer.Commit();
                AssertEquals(threads.Length, writer.GetDocStats().maxDoc);
            }
        }
    }

    public virtual void TestGetFieldNames()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AssertEquals(Set.Of(), writer.GetFieldNames());
        AddDocWithField(writer, "f1");
        AssertEquals(Set.Of("f1"), writer.GetFieldNames());
        // should be unmodifiable:
        HashSet<string> fieldSet = writer.GetFieldNames();
        AssertThrows(typeof(NotSupportedException), (() => fieldSet.Add("cannot modify")));
        AssertThrows(typeof(NotSupportedException), (() => fieldSet.Remove("f1")));
        AddDocWithField(writer, "f2");
        AssertEquals(Set.Of("f1", "f2"), writer.GetFieldNames());
        // set from a previous call is an independent immutable copy, cannot be modified.
        AssertEquals(Set.Of("f1"), fieldSet);
        // flush should not have an effect on field names
        writer.Flush();
        AssertEquals(Set.Of("f1", "f2"), writer.GetFieldNames());
        // commit should not have an effect on field names
        writer.Commit();
        AssertEquals(Set.Of("f1", "f2"), writer.GetFieldNames());
        writer.Dispose();
        // new writer should identify committed fields
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AssertEquals(Set.Of("f1", "f2"), writer.GetFieldNames());
        writer.DeleteAll();
        AssertEquals(Set.Of(), writer.GetFieldNames());
        writer.Dispose();
        dir.Dispose();
    }

    private static void AddDocWithField(Org.Apache.Lucene.Index.IndexWriter writer, string field)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewField(field, "value", storedTextType));
        writer.AddDocument(doc);
    }

    public virtual void TestParentAndSoftDeletesAreTheSame()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig(new MockAnalyzer(Random()));
            indexWriterConfig.SetSoftDeletesField("foo");
            indexWriterConfig.SetParentField("foo");
            ArgumentException iae = ExpectThrows(typeof(ArgumentException), (() => new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig)));
            AssertEquals("parent document and soft-deletes field can't be the same field \"foo\"", iae.GetMessage());
        }
    }

    public virtual void TestParentFieldExistingIndex()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc))
            {
                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                d.Add(new TextField("f", "a", Field.Store.NO));
                writer.AddDocument(d);
            }

            ArgumentException iae = ExpectThrows(typeof(ArgumentException), (() => new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetParentField("foo"))));
            AssertEquals("can't add a parent field to an already existing index without a parent field", iae.GetMessage());
            iae = ExpectThrows(typeof(ArgumentException), (() => new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE_OR_APPEND).SetParentField("foo"))));
            AssertEquals("can't add a parent field to an already existing index without a parent field", iae.GetMessage());
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetParentField("foo")))
            {
                writer.AddDocument(new Org.Apache.Lucene.Document.Document());
            }
        }
    }

    public virtual void TestIndexWithParentFieldIsCongruent()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            iwc.SetParentField("parent");
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc))
            {
                if (Random().NextBoolean())
                {
                    Org.Apache.Lucene.Document.Document child1 = new Org.Apache.Lucene.Document.Document();
                    child1.Add(new StringField("id", Convert.ToString(1), Field.Store.YES));
                    Org.Apache.Lucene.Document.Document child2 = new Org.Apache.Lucene.Document.Document();
                    child2.Add(new StringField("id", Convert.ToString(1), Field.Store.YES));
                    Org.Apache.Lucene.Document.Document parent = new Org.Apache.Lucene.Document.Document();
                    parent.Add(new StringField("id", Convert.ToString(1), Field.Store.YES));
                    writer.AddDocuments(Arrays.AsList(child1, child2, parent));
                    writer.Flush();
                    if (Random().NextBoolean())
                    {
                        writer.AddDocuments(Arrays.AsList(child1, child2, parent));
                    }
                }
                else
                {
                    writer.AddDocument(new Org.Apache.Lucene.Document.Document());
                }

                writer.Commit();
            }

            ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() =>
            {
                Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
                config.SetParentField("someOtherField");
                new Org.Apache.Lucene.Index.IndexWriter(dir, config);
            }));
            AssertEquals("can't add field [parent] as parent document field; this IndexWriter is configured with [someOtherField] as parent document field", ex.GetMessage());
            ex = ExpectThrows(typeof(ArgumentException), (() =>
            {
                Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
                new Org.Apache.Lucene.Index.IndexWriter(dir, config);
            }));
            AssertEquals("can't add field [parent] as parent document field; this IndexWriter has no parent document field configured", ex.GetMessage());
        }
    }

    public virtual void TestParentFieldIsAlreadyUsed()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("parent", Convert.ToString(1), Field.Store.YES));
                writer.AddDocument(doc);
                writer.Commit();
            }

            ArgumentException iae = ExpectThrows(typeof(ArgumentException), (() =>
            {
                Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
                config.SetParentField("parent");
                new Org.Apache.Lucene.Index.IndexWriter(dir, config);
            }));
            AssertEquals("can't add [parent] as non parent document field; this IndexWriter is configured with [parent] as parent document field", iae.GetMessage());
        }
    }

    public virtual void TestParentFieldEmptyIndex()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewMockDirectory())
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            iwc.SetParentField("parent");
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc))
            {
                writer.Commit();
            }

            Org.Apache.Lucene.Index.IndexWriterConfig iwc2 = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            iwc2.SetParentField("parent");
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc2))
            {
                writer.Commit();
            }
        }
    }

    public virtual void TestDocValuesMixedSkippingIndex()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))))
            {
                Org.Apache.Lucene.Document.Document doc1 = new Org.Apache.Lucene.Document.Document();
                doc1.Add(SortedNumericDocValuesField.IndexedField("test", Random().NextLong()));
                writer.AddDocument(doc1);
                Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
                doc2.Add(new SortedNumericDocValuesField("test", Random().NextLong()));
                ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() => writer.AddDocument(doc2)));
                ex.PrintStackTrace();
                AssertEquals("Inconsistency of field data structures across documents for field [test] of doc [1]. doc values skip index type: expected 'RANGE', but it has 'NONE'.", ex.GetMessage());
            }
        }

        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))))
            {
                Org.Apache.Lucene.Document.Document doc1 = new Org.Apache.Lucene.Document.Document();
                doc1.Add(new SortedSetDocValuesField("test", TestUtil.RandomBinaryTerm(Random())));
                writer.AddDocument(doc1);
                Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
                doc2.Add(SortedSetDocValuesField.IndexedField("test", TestUtil.RandomBinaryTerm(Random())));
                ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() => writer.AddDocument(doc2)));
                AssertEquals("Inconsistency of field data structures across documents for field [test] of doc [1]. doc values skip index type: expected 'NONE', but it has 'RANGE'.", ex.GetMessage());
            }
        }
    }

    public virtual void TestDocValuesSkippingIndexWithoutDocValues()
    {
        foreach (DocValuesType docValuesType in new DocValuesType[]
        {
            DocValuesType.NONE,
            DocValuesType.BINARY
        }

        )
        {
            FieldType fieldType = new FieldType();
            fieldType.SetStored(true);
            fieldType.SetDocValuesType(docValuesType);
            fieldType.SetDocValuesSkipIndexType(DocValuesSkipIndexType.RANGE);
            fieldType.Freeze();
            using (Org.Apache.Lucene.Store.Directory dir = NewMockDirectory())
            {
                using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))))
                {
                    Org.Apache.Lucene.Document.Document doc1 = new Org.Apache.Lucene.Document.Document();
                    doc1.Add(new Org.Apache.Lucene.Document.Field("test", new byte[10], fieldType));
                    ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() => writer.AddDocument(doc1)));
                    AssertTrue(ex.GetMessage().StartsWith("field 'test' cannot have docValuesSkipIndexType=RANGE"));
                }
            }
        }
    }
}
