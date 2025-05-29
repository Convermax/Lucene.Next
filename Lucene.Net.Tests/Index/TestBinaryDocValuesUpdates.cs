using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Codecs.Asserting;
using Org.Apache.Lucene.Tests.Index;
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
public class TestBinaryDocValuesUpdates : LuceneTestCase
{
    internal static long GetValue(BinaryDocValues bdv)
    {
        BytesRef term = bdv.BinaryValue();
        int idx = term.offset;
        if (!(term.length > 0))
            Debug.Fail("term.length>0");
        byte b = term.bytes[idx++];
        long value = b & 0x7FL;
        for (int shift = 7; (b & 0x80L) != 0; shift += 7)
        {
            b = term.bytes[idx++];
            value |= (b & 0x7FL) << shift;
        }

        return value;
    }

    // encodes a long into a BytesRef as VLong so that we get varying number of bytes when we update
    internal static BytesRef ToBytes(long value)
    {
        //    long orig = value;
        // negative longs may take 10 bytes
        BytesRef bytes = NewBytesRef(10);
        int upto = 0;
        while ((value & ~0x7FL) != 0L)
        {
            bytes.bytes[bytes.offset + upto++] = (byte)(((value & 0x7FL) | 0x80L));
            value >>>= 7;
        }

        bytes.bytes[bytes.offset + upto++] = (byte)(value);
        bytes.length = upto;
        //    System.err.println("[" + Thread.currentThread().getName() + "] value=" + orig + ", bytes="
        // + bytes);
        return bytes;
    }

    private Org.Apache.Lucene.Document.Document Doc(int id)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc-" + id, Store.NO));
        doc.Add(new BinaryDocValuesField("val", ToBytes(id + 1)));
        return doc;
    }

    public virtual void TestUpdatesAreFlushed()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetRAMBufferSizeMB(0.00000001));
        // val=1
        writer.AddDocument(Doc(0));
        // val=2
        writer.AddDocument(Doc(1));
        // val=2
        writer.AddDocument(Doc(3));
        writer.Commit();
        AssertEquals(1, writer.GetFlushDeletesCount());
        writer.UpdateBinaryDocValue(new Term("id", "doc-0"), "val", ToBytes(5));
        AssertEquals(2, writer.GetFlushDeletesCount());
        writer.UpdateBinaryDocValue(new Term("id", "doc-1"), "val", ToBytes(6));
        AssertEquals(3, writer.GetFlushDeletesCount());
        writer.UpdateBinaryDocValue(new Term("id", "doc-2"), "val", ToBytes(7));
        AssertEquals(4, writer.GetFlushDeletesCount());
        writer.GetConfig().SetRAMBufferSizeMB(1000D);
        writer.UpdateBinaryDocValue(new Term("id", "doc-2"), "val", ToBytes(7));
        AssertEquals(4, writer.GetFlushDeletesCount());
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestSimple()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // make sure random config doesn't flush on us
        conf.SetMaxBufferedDocs(10);
        conf.SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        // val=1
        writer.AddDocument(Doc(0));
        // val=2
        writer.AddDocument(Doc(1));
        if (Random().NextBoolean())
        {
            // randomly commit before the update is sent
            writer.Commit();
        }

        // doc=0, exp=2
        writer.UpdateBinaryDocValue(new Term("id", "doc-0"), "val", ToBytes(2));
        Org.Apache.Lucene.Index.DirectoryReader reader;
        if (Random().NextBoolean())
        {
            // not NRT
            writer.Dispose();
            reader = DirectoryReader.Open(dir);
        }
        else
        {
            // NRT
            reader = DirectoryReader.Open(writer);
            writer.Dispose();
        }

        AssertEquals(1, reader.Leaves().Count);
        LeafReader r = reader.Leaves()[0].Reader();
        BinaryDocValues bdv = r.GetBinaryDocValues("val");
        AssertEquals(0, bdv.NextDoc());
        AssertEquals(2, GetValue(bdv));
        AssertEquals(1, bdv.NextDoc());
        AssertEquals(2, GetValue(bdv));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdateFewSegments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // generate few segments
        conf.SetMaxBufferedDocs(2);
        // prevent merges for this test
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        int numDocs = 10;
        long[] expectedValues = new long[numDocs];
        for (int i = 0; i < numDocs; i++)
        {
            writer.AddDocument(Doc(i));
            expectedValues[i] = i + 1;
        }

        writer.Commit();
        // update few docs
        for (int i = 0; i < numDocs; i++)
        {
            if (Random().NextDouble() < 0.4)
            {
                long value = (i + 1) * 2;
                writer.UpdateBinaryDocValue(new Term("id", "doc-" + i), "val", ToBytes(value));
                expectedValues[i] = value;
            }
        }

        Org.Apache.Lucene.Index.DirectoryReader reader;
        if (Random().NextBoolean())
        {
            // not NRT
            writer.Dispose();
            reader = DirectoryReader.Open(dir);
        }
        else
        {
            // NRT
            reader = DirectoryReader.Open(writer);
            writer.Dispose();
        }

        foreach (LeafReaderContext context in reader.Leaves())
        {
            LeafReader r = context.Reader();
            BinaryDocValues bdv = r.GetBinaryDocValues("val");
            AssertNotNull(bdv);
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                AssertEquals(i, bdv.NextDoc());
                long expected = expectedValues[i + context.docBase];
                long actual = GetValue(bdv);
                AssertEquals(expected, actual);
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestReopen()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.AddDocument(Doc(0));
        writer.AddDocument(Doc(1));
        bool isNRT = Random().NextBoolean();
        Org.Apache.Lucene.Index.DirectoryReader reader1;
        if (isNRT)
        {
            reader1 = DirectoryReader.Open(writer);
        }
        else
        {
            writer.Commit();
            reader1 = DirectoryReader.Open(dir);
        }

        System.@out.Println("TEST: isNRT=" + isNRT + " reader1=" + reader1);
        // update doc
        writer.UpdateBinaryDocValue(new Term("id", "doc-0"), "val", ToBytes(10)); // update doc-0's value to 10
        if (!isNRT)
        {
            writer.Commit();
        }

        System.@out.Println("TEST: now reopen");
        // reopen reader and assert only it sees the update
        Org.Apache.Lucene.Index.DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader1);
        AssertNotNull(reader2);
        AssertTrue(reader1 != reader2);
        BinaryDocValues bdv1 = reader1.Leaves()[0].Reader().GetBinaryDocValues("val");
        BinaryDocValues bdv2 = reader2.Leaves()[0].Reader().GetBinaryDocValues("val");
        AssertEquals(0, bdv1.NextDoc());
        AssertEquals(1, GetValue(bdv1));
        AssertEquals(0, bdv2.NextDoc());
        AssertEquals(10, GetValue(bdv2));
        writer.Dispose();
        IOUtils.Dispose(reader1, reader2, dir);
    }

    public virtual void TestUpdatesAndDeletes()
    {
        // create an index with a segment with only deletes, a segment with both
        // deletes and updates and a segment with only updates
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // control segment flushing
        conf.SetMaxBufferedDocs(10);
        // prevent merges for this test
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        for (int i = 0; i < 6; i++)
        {
            writer.AddDocument(Doc(i));
            if (i % 2 == 1)
            {
                // create 2-docs segments
                writer.Commit();
            }
        }

        // delete doc-1 and doc-2
        writer.DeleteDocuments(new Term("id", "doc-1"), new Term("id", "doc-2")); // 1st and 2nd segments
        // update docs 3 and 5
        writer.UpdateBinaryDocValue(new Term("id", "doc-3"), "val", ToBytes(17L));
        writer.UpdateBinaryDocValue(new Term("id", "doc-5"), "val", ToBytes(17L));
        Org.Apache.Lucene.Index.DirectoryReader reader;
        if (Random().NextBoolean())
        {
            // not NRT
            writer.Dispose();
            reader = DirectoryReader.Open(dir);
        }
        else
        {
            // NRT
            reader = DirectoryReader.Open(writer);
            writer.Dispose();
        }

        Bits liveDocs = MultiBits.GetLiveDocs(reader);
        bool[] expectedLiveDocs = new bool[]
        {
            true,
            false,
            false,
            true,
            true,
            true
        };
        for (int i = 0; i < expectedLiveDocs.Length; i++)
        {
            AssertEquals(expectedLiveDocs[i], liveDocs[i]);
        }

        long[] expectedValues = new long[]
        {
            1,
            2,
            3,
            17,
            5,
            17
        };
        BinaryDocValues bdv = MultiDocValues.GetBinaryValues(reader, "val");
        for (int i = 0; i < expectedValues.Length; i++)
        {
            AssertEquals(i, bdv.NextDoc());
            AssertEquals(expectedValues[i], GetValue(bdv));
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdatesWithDeletes()
    {
        // update and delete different documents in the same commit session
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE); // otherwise the delete might force a merge
        // control segment flushing
        conf.SetMaxBufferedDocs(10);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.AddDocument(Doc(0));
        writer.AddDocument(Doc(1));
        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        writer.DeleteDocuments(new Term("id", "doc-0"));
        writer.UpdateBinaryDocValue(new Term("id", "doc-1"), "val", ToBytes(17L));
        Org.Apache.Lucene.Index.DirectoryReader reader;
        if (Random().NextBoolean())
        {
            // not NRT
            writer.Dispose();
            reader = DirectoryReader.Open(dir);
        }
        else
        {
            // NRT
            reader = DirectoryReader.Open(writer);
            writer.Dispose();
        }

        LeafReader r = reader.Leaves()[0].Reader();
        AssertFalse(r.GetLiveDocs()[0]);
        BinaryDocValues bdv = r.GetBinaryDocValues("val");
        AssertEquals(1, bdv.Advance(1));
        AssertEquals(17, GetValue(bdv));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultipleDocValuesTypes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // prevent merges
        conf.SetMaxBufferedDocs(10);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        for (int i = 0; i < 4; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("dvUpdateKey", "dv", Store.NO));
            doc.Add(new NumericDocValuesField("ndv", i));
            doc.Add(new BinaryDocValuesField("bdv", NewBytesRef(Convert.ToString(i))));
            doc.Add(new SortedDocValuesField("sdv", NewBytesRef(Convert.ToString(i))));
            doc.Add(new SortedSetDocValuesField("ssdv", NewBytesRef(Convert.ToString(i))));
            doc.Add(new SortedSetDocValuesField("ssdv", NewBytesRef(Convert.ToString(i * 2))));
            writer.AddDocument(doc);
        }

        writer.Commit();
        // update all docs' bdv field
        writer.UpdateBinaryDocValue(new Term("dvUpdateKey", "dv"), "bdv", ToBytes(17L));
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader r = reader.Leaves()[0].Reader();
        NumericDocValues ndv = r.GetNumericDocValues("ndv");
        BinaryDocValues bdv = r.GetBinaryDocValues("bdv");
        SortedDocValues sdv = r.GetSortedDocValues("sdv");
        SortedSetDocValues ssdv = r.GetSortedSetDocValues("ssdv");
        for (int i = 0; i < r.MaxDoc(); i++)
        {
            AssertEquals(i, ndv.NextDoc());
            AssertEquals(i, ndv.LongValue());
            AssertEquals(i, bdv.NextDoc());
            AssertEquals(17, GetValue(bdv));
            AssertEquals(i, sdv.NextDoc());
            BytesRef term = sdv.LookupOrd(sdv.OrdValue());
            AssertEquals(NewBytesRef(Convert.ToString(i)), term);
            AssertEquals(i, ssdv.NextDoc());
            long ord = ssdv.NextOrd();
            term = ssdv.LookupOrd(ord);
            AssertEquals(i, int.Parse(term.Utf8ToString()));
            // For the i=0 case, we added the same value twice, which was dedup'd by IndexWriter so it has
            // only one value:
            if (i == 0)
            {
                AssertEquals(1, ssdv.DocValueCount());
            }
            else
            {
                AssertEquals(2, ssdv.DocValueCount());
                ord = ssdv.NextOrd();
                term = ssdv.LookupOrd(ord);
                AssertEquals(i * 2, int.Parse(term.Utf8ToString()));
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultipleBinaryDocValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // prevent merges
        conf.SetMaxBufferedDocs(10);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        for (int i = 0; i < 2; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("dvUpdateKey", "dv", Store.NO));
            doc.Add(new BinaryDocValuesField("bdv1", ToBytes(i)));
            doc.Add(new BinaryDocValuesField("bdv2", ToBytes(i)));
            writer.AddDocument(doc);
        }

        writer.Commit();
        // update all docs' bdv1 field
        writer.UpdateBinaryDocValue(new Term("dvUpdateKey", "dv"), "bdv1", ToBytes(17L));
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader r = reader.Leaves()[0].Reader();
        BinaryDocValues bdv1 = r.GetBinaryDocValues("bdv1");
        BinaryDocValues bdv2 = r.GetBinaryDocValues("bdv2");
        for (int i = 0; i < r.MaxDoc(); i++)
        {
            AssertEquals(i, bdv1.NextDoc());
            AssertEquals(17, GetValue(bdv1));
            AssertEquals(i, bdv2.NextDoc());
            AssertEquals(i, GetValue(bdv2));
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocumentWithNoValue()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        for (int i = 0; i < 2; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("dvUpdateKey", "dv", Store.NO));
            if (i == 0)
            {
                // index only one document with value
                doc.Add(new BinaryDocValuesField("bdv", ToBytes(5L)));
            }

            writer.AddDocument(doc);
        }

        writer.Commit();
        // update all docs' bdv field
        writer.UpdateBinaryDocValue(new Term("dvUpdateKey", "dv"), "bdv", ToBytes(17L));
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader r = reader.Leaves()[0].Reader();
        BinaryDocValues bdv = r.GetBinaryDocValues("bdv");
        for (int i = 0; i < r.MaxDoc(); i++)
        {
            AssertEquals(i, bdv.NextDoc());
            AssertEquals(17, GetValue(bdv));
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdateNonBinaryDocValuesField()
    {
        // we don't support adding new fields or updating existing non-binary-dv
        // fields through binary updates
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("key", "doc", Store.NO));
        doc.Add(new StringField("foo", "bar", Store.NO));
        // flushed document
        writer.AddDocument(doc);
        writer.Commit();
        // in-memory document
        writer.AddDocument(doc);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            writer.UpdateBinaryDocValue(new Term("key", "doc"), "bdv", ToBytes(17L));
        }));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            writer.UpdateBinaryDocValue(new Term("key", "doc"), "foo", ToBytes(17L));
        }));
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestDifferentDVFormatPerField()
    {
        // test relies on separate instances of "same thing"
        if (!(TestUtil.GetDefaultDocValuesFormat() != TestUtil.GetDefaultDocValuesFormat()))
            Debug.Fail("TestUtil.GetDefaultDocValuesFormat()!=TestUtil.GetDefaultDocValuesFormat()");
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetCodec(new AnonymousAssertingCodec());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("key", "doc", Store.NO));
        doc.Add(new BinaryDocValuesField("bdv", ToBytes(5L)));
        doc.Add(new SortedDocValuesField("sorted", NewBytesRef("value")));
        // flushed document
        writer.AddDocument(doc);
        writer.Commit();
        // in-memory document
        writer.AddDocument(doc);
        writer.UpdateBinaryDocValue(new Term("key", "doc"), "bdv", ToBytes(17L));
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        BinaryDocValues bdv = MultiDocValues.GetBinaryValues(reader, "bdv");
        SortedDocValues sdv = MultiDocValues.GetSortedValues(reader, "sorted");
        for (int i = 0; i < reader.MaxDoc(); i++)
        {
            AssertEquals(i, bdv.NextDoc());
            AssertEquals(17, GetValue(bdv));
            AssertEquals(i, sdv.NextDoc());
            BytesRef term = sdv.LookupOrd(sdv.OrdValue());
            AssertEquals(NewBytesRef("value"), term);
        }

        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAssertingCodec : AssertingCodec
    {
        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            return TestUtil.GetDefaultDocValuesFormat();
        }
    }

    public virtual void TestUpdateSameDocMultipleTimes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("key", "doc", Store.NO));
        doc.Add(new BinaryDocValuesField("bdv", ToBytes(5L)));
        // flushed document
        writer.AddDocument(doc);
        writer.Commit();
        // in-memory document
        writer.AddDocument(doc);
        writer.UpdateBinaryDocValue(new Term("key", "doc"), "bdv", ToBytes(17L)); // update existing field
        writer.UpdateBinaryDocValue(new Term("key", "doc"), "bdv", ToBytes(3L)); // update existing field 2nd time in this commit
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        BinaryDocValues bdv = MultiDocValues.GetBinaryValues(reader, "bdv");
        for (int i = 0; i < reader.MaxDoc(); i++)
        {
            AssertEquals(i, bdv.NextDoc());
            AssertEquals(3, GetValue(bdv));
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSegmentMerges()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Random random = Random();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(random));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        int docid = 0;
        int numRounds = AtLeast(10);
        for (int rnd = 0; rnd < numRounds; rnd++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("key", "doc", Store.NO));
            doc.Add(new BinaryDocValuesField("bdv", ToBytes(-1)));
            int numDocs = AtLeast(30);
            for (int i = 0; i < numDocs; i++)
            {
                doc.RemoveField("id");
                doc.Add(new StringField("id", Convert.ToString(docid++), Store.NO));
                writer.AddDocument(doc);
            }

            long value = rnd + 1;
            writer.UpdateBinaryDocValue(new Term("key", "doc"), "bdv", ToBytes(value));
            if (random.NextDouble() < 0.2)
            {
                // randomly delete one doc
                writer.DeleteDocuments(new Term("id", Convert.ToString(random.NextInt(docid))));
            }

            // randomly commit or reopen-IW (or nothing), before forceMerge
            if (random.NextDouble() < 0.4)
            {
                writer.Commit();
            }
            else if (random.NextDouble() < 0.1)
            {
                writer.Dispose();
                conf = NewIndexWriterConfig(new MockAnalyzer(random));
                writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
            }

            // add another document with the current value, to be sure forceMerge has
            // something to merge (for instance, it could be that CMS finished merging
            // all segments down to 1 before the delete was applied, so when
            // forceMerge is called, the index will be with one segment and deletes
            // and some MPs might now merge it, thereby invalidating test's
            // assumption that the reader has no deletes).
            doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", Convert.ToString(docid++), Store.NO));
            doc.Add(new StringField("key", "doc", Store.NO));
            doc.Add(new BinaryDocValuesField("bdv", ToBytes(value)));
            writer.AddDocument(doc);
            writer.ForceMerge(1, true);
            Org.Apache.Lucene.Index.DirectoryReader reader;
            if (random.NextBoolean())
            {
                writer.Commit();
                reader = DirectoryReader.Open(dir);
            }
            else
            {
                reader = DirectoryReader.Open(writer);
            }

            AssertEquals(1, reader.Leaves().Count);
            LeafReader r = reader.Leaves()[0].Reader();
            AssertNull("index should have no deletes after forceMerge", r.GetLiveDocs());
            BinaryDocValues bdv = r.GetBinaryDocValues("bdv");
            AssertNotNull(bdv);
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                AssertEquals(i, bdv.NextDoc());
                AssertEquals(value, GetValue(bdv));
            }

            reader.Dispose();
        }

        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdateDocumentByMultipleTerms()
    {
        // make sure the order of updates is respected, even when multiple terms affect same document
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("k1", "v1", Store.NO));
        doc.Add(new StringField("k2", "v2", Store.NO));
        doc.Add(new BinaryDocValuesField("bdv", ToBytes(5L)));
        // flushed document
        writer.AddDocument(doc);
        writer.Commit();
        // in-memory document
        writer.AddDocument(doc);
        writer.UpdateBinaryDocValue(new Term("k1", "v1"), "bdv", ToBytes(17L));
        writer.UpdateBinaryDocValue(new Term("k2", "v2"), "bdv", ToBytes(3L));
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        BinaryDocValues bdv = MultiDocValues.GetBinaryValues(reader, "bdv");
        for (int i = 0; i < reader.MaxDoc(); i++)
        {
            AssertEquals(i, bdv.NextDoc());
            AssertEquals(3, GetValue(bdv));
        }

        reader.Dispose();
        dir.Dispose();
    }

    internal class OneSortDoc : IComparable<OneSortDoc>
    {
        public BytesRef value;
        public readonly long sortValue;
        public readonly int id;
        public bool deleted;
        public OneSortDoc(int id, BytesRef value, long sortValue)
        {
            this.value = value;
            this.sortValue = sortValue;
            this.id = id;
        }

        public virtual int CompareTo(OneSortDoc other)
        {
            int cmp = Long.Compare(sortValue, other.sortValue);
            if (cmp == 0)
            {
                cmp = Integer.Compare(id, other.id);
                if (!(cmp != 0))
                    Debug.Fail("cmp!=0");
            }

            return cmp;
        }
    }

    public virtual void TestSortedIndex()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG)));
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        int valueRange = TestUtil.NextInt(Random(), 1, 1000);
        int sortValueRange = TestUtil.NextInt(Random(), 1, 1000);
        int refreshChance = TestUtil.NextInt(Random(), 5, 200);
        int deleteChance = TestUtil.NextInt(Random(), 2, 100);
        int deletedCount = 0;
        IList<OneSortDoc> docs = new List();
        Org.Apache.Lucene.Index.DirectoryReader r = w.GetReader();
        int numIters = TEST_NIGHTLY ? AtLeast(1000) : AtLeast(100);
        for (int iter = 0; iter < numIters; iter++)
        {
            BytesRef value = ToBytes((long)(Random().NextInt(valueRange)));
            if (docs.IsEmpty() || Random().NextInt(3) == 1)
            {
                int id = docs.Count;
                // add new doc
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewStringField("id", Convert.ToString(id), Field.Store.YES));
                doc.Add(new BinaryDocValuesField("number", value));
                int sortValue = Random().NextInt(sortValueRange);
                doc.Add(new NumericDocValuesField("sort", sortValue));
                if (VERBOSE)
                {
                    System.@out.Println("TEST: iter=" + iter + " add doc id=" + id + " sortValue=" + sortValue + " value=" + value);
                }

                w.AddDocument(doc);
                docs.Add(new OneSortDoc(id, value, sortValue));
            }
            else
            {
                // update existing doc value
                int idToUpdate = Random().NextInt(docs.Count);
                if (VERBOSE)
                {
                    System.@out.Println("TEST: iter=" + iter + " update doc id=" + idToUpdate + " new value=" + value);
                }

                w.UpdateBinaryDocValue(new Term("id", Convert.ToString(idToUpdate)), "number", value);
                docs[idToUpdate].value = value;
            }

            if (Random().NextInt(deleteChance) == 0)
            {
                int idToDelete = Random().NextInt(docs.Count);
                if (VERBOSE)
                {
                    System.@out.Println("TEST: delete doc id=" + idToDelete);
                }

                w.DeleteDocuments(new Term("id", Convert.ToString(idToDelete)));
                if (docs[idToDelete].deleted == false)
                {
                    docs[idToDelete].deleted = true;
                    deletedCount++;
                }
            }

            if (Random().NextInt(refreshChance) == 0)
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: now get reader; old reader=" + r);
                }

                Org.Apache.Lucene.Index.DirectoryReader r2 = w.GetReader();
                r.Dispose();
                r = r2;
                if (VERBOSE)
                {
                    System.@out.Println("TEST: got reader=" + r);
                }

                int liveCount = 0;
                foreach (LeafReaderContext ctx in r.Leaves())
                {
                    LeafReader leafReader = ctx.Reader();
                    BinaryDocValues values = leafReader.GetBinaryDocValues("number");
                    NumericDocValues sortValues = leafReader.GetNumericDocValues("sort");
                    Bits liveDocs = leafReader.GetLiveDocs();
                    StoredFields storedFields = leafReader.StoredFields();
                    long lastSortValue = long.MinValue;
                    for (int i = 0; i < leafReader.MaxDoc(); i++)
                    {
                        Org.Apache.Lucene.Document.Document doc = storedFields.Document(i);
                        OneSortDoc sortDoc = docs[int.Parse(doc["id"])];
                        AssertEquals(i, values.NextDoc());
                        AssertEquals(i, sortValues.NextDoc());
                        if (liveDocs != null && liveDocs[i] == false)
                        {
                            AssertTrue(sortDoc.deleted);
                            continue;
                        }

                        AssertFalse(sortDoc.deleted);
                        AssertEquals(sortDoc.value, values.BinaryValue());
                        long sortValue = sortValues.LongValue();
                        AssertEquals(sortDoc.sortValue, sortValue);
                        AssertTrue(sortValue >= lastSortValue);
                        lastSortValue = sortValue;
                        liveCount++;
                    }
                }

                AssertEquals(docs.Count - deletedCount, liveCount);
            }
        }

        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestManyReopensAndFields()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Random random = Random();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(random));
        LogMergePolicy lmp = NewLogMergePolicy();
        // merge often
        lmp.SetMergeFactor(3);
        conf.SetMergePolicy(lmp);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        bool isNRT = random.NextBoolean();
        Org.Apache.Lucene.Index.DirectoryReader reader;
        if (isNRT)
        {
            reader = DirectoryReader.Open(writer);
        }
        else
        {
            writer.Commit();
            reader = DirectoryReader.Open(dir);
        }

        // System.out.println("TEST: isNRT=" + isNRT);
        // 3-7
        int numFields = random.NextInt(4) + 3;
        long[] fieldValues = new long[numFields];
        for (int i = 0; i < fieldValues.Length; i++)
        {
            fieldValues[i] = 1;
        }

        int numRounds = AtLeast(15);
        int docID = 0;
        for (int i = 0; i < numRounds; i++)
        {
            int numDocs = AtLeast(5);
            // System.out.println("[" + Thread.currentThread().getName() + "]: round=" + i + ", numDocs="
            // + numDocs);
            for (int j = 0; j < numDocs; j++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", "doc-" + docID, Store.NO));
                // update key
                doc.Add(new StringField("key", "all", Store.NO));
                // add all fields with their current value
                for (int f = 0; f < fieldValues.Length; f++)
                {
                    doc.Add(new BinaryDocValuesField("f" + f, ToBytes(fieldValues[f])));
                }

                writer.AddDocument(doc);
                ++docID;
            }

            int fieldIdx = random.NextInt(fieldValues.Length);
            string updateField = "f" + fieldIdx;
            //      System.out.println("[" + Thread.currentThread().getName() + "]: updated field '" +
            // updateField + "' to value " + fieldValues[fieldIdx]);
            writer.UpdateBinaryDocValue(new Term("key", "all"), updateField, ToBytes(++fieldValues[fieldIdx]));
            if (random.NextDouble() < 0.2)
            {
                // might also delete an already deleted document, ok!
                int deleteDoc = random.NextInt(docID);
                writer.DeleteDocuments(new Term("id", "doc-" + deleteDoc)); //        System.out.println("[" + Thread.currentThread().getName() + "]: deleted document:
            // doc-" + deleteDoc);
            }

            // verify reader
            if (!isNRT)
            {
                writer.Commit();
            }

            //      System.out.println("[" + Thread.currentThread().getName() + "]: reopen reader: " +
            // reader);
            Org.Apache.Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(reader);
            AssertNotNull(newReader);
            reader.Dispose();
            reader = newReader;
            //      System.out.println("[" + Thread.currentThread().getName() + "]: reopened reader: " +
            // reader);
            // we delete at most one document per round
            AssertTrue(reader.NumDocs() > 0);
            foreach (LeafReaderContext context in reader.Leaves())
            {
                LeafReader r = context.Reader();
                //        System.out.println(((SegmentReader) r).getSegmentName());
                Bits liveDocs = r.GetLiveDocs();
                for (int field = 0; field < fieldValues.Length; field++)
                {
                    string f = "f" + field;
                    BinaryDocValues bdv = r.GetBinaryDocValues(f);
                    AssertNotNull(bdv);
                    int maxDoc = r.MaxDoc();
                    for (int doc = 0; doc < maxDoc; doc++)
                    {
                        if (liveDocs == null || liveDocs[doc])
                        {
                            AssertEquals(doc, bdv.Advance(doc));
                            AssertEquals("invalid value for doc=" + doc + ", field=" + f + ", reader=" + r, fieldValues[field], GetValue(bdv));
                        }
                    }
                }
            } //      System.out.println();
        }

        writer.Dispose();
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestUpdateSegmentWithNoDocValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // prevent merges, otherwise by the time updates are applied
        // (writer.close()), the segments might have merged and that update becomes
        // legit.
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        // first segment with BDV
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc0", Store.NO));
        doc.Add(new BinaryDocValuesField("bdv", ToBytes(3L)));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        // document without 'bdv' field
        doc.Add(new StringField("id", "doc4", Store.NO));
        writer.AddDocument(doc);
        writer.Commit();
        // second segment with no BDV
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc1", Store.NO));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        // document that isn't updated
        doc.Add(new StringField("id", "doc2", Store.NO));
        writer.AddDocument(doc);
        writer.Commit();
        // update document in the first segment - should not affect docsWithField of
        // the document without BDV field
        writer.UpdateBinaryDocValue(new Term("id", "doc0"), "bdv", ToBytes(5L));
        // update document in the second segment - field should be added and we should
        // be able to handle the other document correctly (e.g. no NPE)
        writer.UpdateBinaryDocValue(new Term("id", "doc1"), "bdv", ToBytes(5L));
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        foreach (LeafReaderContext context in reader.Leaves())
        {
            LeafReader r = context.Reader();
            BinaryDocValues bdv = r.GetBinaryDocValues("bdv");
            AssertEquals(0, bdv.NextDoc());
            AssertEquals(5L, GetValue(bdv));
            AssertEquals(NO_MORE_DOCS, bdv.NextDoc());
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdateSegmentWithPostingButNoDocValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // prevent merges, otherwise by the time updates are applied
        // (writer.close()), the segments might have merged and that update becomes
        // legit.
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        // first segment with BDV
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc0", Store.NO));
        doc.Add(new StringField("bdv", "mock-value", Store.NO));
        doc.Add(new BinaryDocValuesField("bdv", ToBytes(5L)));
        writer.AddDocument(doc);
        writer.Commit();
        // second segment with no BDV
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new StringField("id", "doc1", Store.NO));
        doc2.Add(new StringField("bdv", "mock-value", Store.NO));
        ArgumentException exception = ExpectThrows(typeof(ArgumentException), (() => writer.AddDocument(doc2)));
        string expectedErrMsg = "cannot change field \"bdv\" from doc values type=BINARY to inconsistent doc values type=NONE";
        AssertEquals(expectedErrMsg, exception.GetMessage());
        doc2.Add(new BinaryDocValuesField("bdv", ToBytes(10L)));
        writer.AddDocument(doc2);
        // update doc values of bdv field in the second segment
        exception = ExpectThrows(typeof(ArgumentException), (() => writer.UpdateBinaryDocValue(new Term("id", "doc1"), "bdv", ToBytes(5L))));
        expectedErrMsg = "Can't update [BINARY] doc values; the field [bdv] must be doc values only field, but is also indexed with postings.";
        AssertEquals(expectedErrMsg, exception.GetMessage());
        writer.Commit();
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader r1 = reader.Leaves()[0].Reader();
        BinaryDocValues bdv1 = r1.GetBinaryDocValues("bdv");
        AssertEquals(0, bdv1.NextDoc());
        AssertEquals(5L, GetValue(bdv1));
        LeafReader r2 = reader.Leaves()[1].Reader();
        BinaryDocValues bdv2 = r2.GetBinaryDocValues("bdv");
        AssertEquals(1, bdv2.NextDoc());
        AssertEquals(10L, GetValue(bdv2));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdateBinaryDVFieldWithSameNameAsPostingField()
    {
        // this used to fail because FieldInfos.Builder neglected to update
        // globalFieldMaps.docValuesTypes map
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("f", "mock-value", Store.NO));
        doc.Add(new BinaryDocValuesField("f", ToBytes(5L)));
        writer.AddDocument(doc);
        writer.Commit();
        ArgumentException exception = ExpectThrows(typeof(ArgumentException), (() => writer.UpdateBinaryDocValue(new Term("f", "mock-value"), "f", ToBytes(17L))));
        string expectedErrMsg = "Can't update [BINARY] doc values; the field [f] must be doc values only field, but is also indexed with postings.";
        AssertEquals(expectedErrMsg, exception.GetMessage());
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        BinaryDocValues bdv = r.Leaves()[0].Reader().GetBinaryDocValues("f");
        AssertEquals(0, bdv.NextDoc());
        AssertEquals(5, GetValue(bdv));
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestStressMultiThreading()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        // create index
        int numFields = TestUtil.NextInt(Random(), 1, 4);
        int numDocs = TEST_NIGHTLY ? AtLeast(2000) : AtLeast(200);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "doc" + i, Store.NO));
            double group = Random().NextDouble();
            string g;
            if (group < 0.1)
                g = "g0";
            else if (group < 0.5)
                g = "g1";
            else if (group < 0.8)
                g = "g2";
            else
                g = "g3";
            doc.Add(new StringField("updKey", g, Store.NO));
            for (int j = 0; j < numFields; j++)
            {
                long value = Random().NextInt();
                doc.Add(new BinaryDocValuesField("f" + j, ToBytes(value)));
                doc.Add(new BinaryDocValuesField("cf" + j, ToBytes(value * 2))); // control, always updated to f * 2
            }

            writer.AddDocument(doc);
        }

        int numThreads = TEST_NIGHTLY ? TestUtil.NextInt(Random(), 3, 6) : 2;
        CountDownLatch done = new CountDownLatch(numThreads);
        AtomicInt32 numUpdates = new AtomicInt32(AtLeast(100));
        // same thread updates a field as well as reopens
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper("UpdateThread-" + i, numUpdates, numFields, writer, numDocs, done);
        }

        foreach (ThreadWrapper t in threads)
            t.Start();
        done.Await();
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        foreach (LeafReaderContext context in reader.Leaves())
        {
            LeafReader r = context.Reader();
            for (int i = 0; i < numFields; i++)
            {
                BinaryDocValues bdv = r.GetBinaryDocValues("f" + i);
                BinaryDocValues control = r.GetBinaryDocValues("cf" + i);
                Bits liveDocs = r.GetLiveDocs();
                for (int j = 0; j < r.MaxDoc(); j++)
                {
                    if (liveDocs == null || liveDocs[j])
                    {
                        AssertEquals(j, bdv.Advance(j));
                        AssertEquals(j, control.Advance(j));
                        AssertEquals(GetValue(control), GetValue(bdv) * 2);
                    }
                }
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            Org.Apache.Lucene.Index.DirectoryReader reader = null;
            bool success = false;
            try
            {
                Random random = Random();
                while (numUpdates.GetAndDecrement() > 0)
                {
                    double group = random.NextDouble();
                    Term t;
                    if (group < 0.1)
                        t = new Term("updKey", "g0");
                    else if (group < 0.5)
                        t = new Term("updKey", "g1");
                    else if (group < 0.8)
                        t = new Term("updKey", "g2");
                    else
                        t = new Term("updKey", "g3");
                    int field = Random().NextInt(numFields);
                    string f = "f" + field;
                    string cf = "cf" + field;
                    //              System.out.println("[" + Thread.currentThread().getName() + "]
                    // numUpdates=" + numUpdates + " updateTerm=" + t + " field=" + field);
                    long updValue = random.NextInt();
                    writer.UpdateDocValues(t, new BinaryDocValuesField(f, ToBytes(updValue)), new BinaryDocValuesField(cf, ToBytes(updValue * 2)));
                    if (random.NextDouble() < 0.2)
                    {
                        // delete a random document
                        int doc = random.NextInt(numDocs);
                        //                System.out.println("[" + Thread.currentThread().getName() + "]
                        // deleteDoc=doc" + doc);
                        writer.DeleteDocuments(new Term("id", "doc" + doc));
                    }

                    if (random.NextDouble() < 0.05)
                    {
                        // commit every 20 updates on average
                        //                  System.out.println("[" + Thread.currentThread().getName() +
                        // "] commit");
                        writer.Commit();
                    }

                    if (random.NextDouble() < 0.1)
                    {
                        // reopen NRT reader (apply updates), on average once every 10
                        // updates
                        if (reader == null)
                        {
                            //                  System.out.println("[" + Thread.currentThread().getName()
                            // + "] open NRT");
                            reader = DirectoryReader.Open(writer);
                        }
                        else
                        {
                            //                  System.out.println("[" + Thread.currentThread().getName()
                            // + "] reopen NRT");
                            Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(reader, writer);
                            if (r2 != null)
                            {
                                reader.Dispose();
                                reader = r2;
                            }
                        }
                    }
                }

                //            System.out.println("[" + Thread.currentThread().getName() + "] DONE");
                success = true;
            }
            catch (System.IO.IOException e)
            {
                throw new Exception(e);
            }
            finally
            {
                if (reader != null)
                {
                    try
                    {
                        reader.Dispose();
                    }
                    catch (System.IO.IOException e)
                    {
                        if (success)
                        {
                            // suppress this exception only if there was another exception
                            throw new Exception(e);
                        }
                    }
                }

                done.CountDown();
            }
        }

        private readonly object arg1;
        private readonly AtomicInt32 numUpdates;
        private readonly // create index
        int numFields;
        private readonly Org.Apache.Lucene.Index.IndexWriter writer;
        private readonly int numDocs;
        private readonly CountDownLatch done;
        public AnonymousThreadWrapper(object arg1, AtomicInt32 numUpdates, // create index
        int numFields, Org.Apache.Lucene.Index.IndexWriter writer, int numDocs, CountDownLatch done) : base(arg1)
        {
            this.numUpdates = numUpdates;
            this.numFields = numFields;
            this.writer = writer;
            this.numDocs = numDocs;
            this.done = done;
        }
    }

    public virtual void TestUpdateDifferentDocsInDifferentGens()
    {
        // update same document multiple times across generations
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMaxBufferedDocs(4);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        int numDocs = AtLeast(10);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "doc" + i, Store.NO));
            long value = Random().NextInt();
            doc.Add(new BinaryDocValuesField("f", ToBytes(value)));
            doc.Add(new BinaryDocValuesField("cf", ToBytes(value * 2)));
            writer.AddDocument(doc);
        }

        int numGens = AtLeast(5);
        for (int i = 0; i < numGens; i++)
        {
            int doc = Random().NextInt(numDocs);
            Term t = new Term("id", "doc" + doc);
            long value = Random().NextLong();
            writer.UpdateDocValues(t, new BinaryDocValuesField("f", ToBytes(value)), new BinaryDocValuesField("cf", ToBytes(value * 2)));
            Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
            foreach (LeafReaderContext context in reader.Leaves())
            {
                LeafReader r = context.Reader();
                BinaryDocValues fbdv = r.GetBinaryDocValues("f");
                BinaryDocValues cfbdv = r.GetBinaryDocValues("cf");
                for (int j = 0; j < r.MaxDoc(); j++)
                {
                    AssertEquals(j, fbdv.NextDoc());
                    AssertEquals(j, cfbdv.NextDoc());
                    AssertEquals(GetValue(cfbdv), GetValue(fbdv) * 2);
                }
            }

            reader.Dispose();
        }

        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestChangeCodec()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // disable merges to simplify test assertions.
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        conf.SetCodec(new AnonymousAssertingCodec1());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "d0", Store.NO));
        doc.Add(new BinaryDocValuesField("f1", ToBytes(5L)));
        doc.Add(new BinaryDocValuesField("f2", ToBytes(13L)));
        writer.AddDocument(doc);
        writer.Dispose();
        // change format
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // disable merges to simplify test assertions.
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        conf.SetCodec(new AnonymousAssertingCodec2());
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "d1", Store.NO));
        doc.Add(new BinaryDocValuesField("f1", ToBytes(17L)));
        doc.Add(new BinaryDocValuesField("f2", ToBytes(2L)));
        writer.AddDocument(doc);
        writer.UpdateBinaryDocValue(new Term("id", "d0"), "f1", ToBytes(12L));
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        BinaryDocValues f1 = MultiDocValues.GetBinaryValues(reader, "f1");
        BinaryDocValues f2 = MultiDocValues.GetBinaryValues(reader, "f2");
        AssertEquals(0, f1.NextDoc());
        AssertEquals(0, f2.NextDoc());
        AssertEquals(12L, GetValue(f1));
        AssertEquals(13L, GetValue(f2));
        AssertEquals(1, f1.NextDoc());
        AssertEquals(1, f2.NextDoc());
        AssertEquals(17L, GetValue(f1));
        AssertEquals(2L, GetValue(f2));
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAssertingCodec1 : AssertingCodec
    {
        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            return TestUtil.GetDefaultDocValuesFormat();
        }
    }

    private sealed class AnonymousAssertingCodec2 : AssertingCodec
    {
        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            return new AssertingDocValuesFormat();
        }
    }

    public virtual void TestAddIndexes()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, conf);
        int numDocs = AtLeast(50);
        int numTerms = TestUtil.NextInt(Random(), 1, numDocs / 5);
        HashSet<string> randomTerms = new HashSet();
        while (randomTerms.Count < numTerms)
        {
            randomTerms.Add(TestUtil.RandomSimpleString(Random()));
        }

        // create first index
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", RandomPicks.RandomFrom(Random(), randomTerms), Store.NO));
            doc.Add(new BinaryDocValuesField("bdv", ToBytes(4L)));
            doc.Add(new BinaryDocValuesField("control", ToBytes(8L)));
            writer.AddDocument(doc);
        }

        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        // update some docs to a random value
        long value = Random().NextInt();
        Term term = new Term("id", RandomPicks.RandomFrom(Random(), randomTerms));
        writer.UpdateDocValues(term, new BinaryDocValuesField("bdv", ToBytes(value)), new BinaryDocValuesField("control", ToBytes(value * 2)));
        writer.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir2, conf);
        if (Random().NextBoolean())
        {
            writer.AddIndexes(dir1);
        }
        else
        {
            Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir1);
            TestUtil.AddIndexesSlowly(writer, reader);
            reader.Dispose();
        }

        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir2);
        foreach (LeafReaderContext context in reader.Leaves())
        {
            LeafReader r = context.Reader();
            BinaryDocValues bdv = r.GetBinaryDocValues("bdv");
            BinaryDocValues control = r.GetBinaryDocValues("control");
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                AssertEquals(i, bdv.NextDoc());
                AssertEquals(i, control.NextDoc());
                AssertEquals(GetValue(bdv) * 2, GetValue(control));
            }
        }

        reader.Dispose();
        IOUtils.Dispose(dir1, dir2);
    }

    public virtual void TestDeleteUnusedUpdatesFiles()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "d0", Store.NO));
        doc.Add(new BinaryDocValuesField("f1", ToBytes(1L)));
        doc.Add(new BinaryDocValuesField("f2", ToBytes(1L)));
        writer.AddDocument(doc);
        // update each field twice to make sure all unneeded files are deleted
        foreach (string f in new string[]
        {
            "f1",
            "f2"
        }

        )
        {
            writer.UpdateBinaryDocValue(new Term("id", "d0"), f, ToBytes(2L));
            writer.Commit();
            int numFiles = dir.ListAll().Length;
            // update again, number of files shouldn't change (old field's gen is
            // removed)
            writer.UpdateBinaryDocValue(new Term("id", "d0"), f, ToBytes(3L));
            writer.Commit();
            AssertEquals(numFiles, dir.ListAll().Length);
        }

        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestTonsOfUpdates()
    {
        // LUCENE-5248: make sure that when there are many updates, we don't use too much RAM
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Random random = Random();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(random));
        conf.SetRAMBufferSizeMB(IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB);
        // don't flush by doc
        conf.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        // test data: lots of documents (few 10Ks) and lots of update terms (few hundreds)
        int numDocs = AtLeast(20000);
        int numBinaryFields = AtLeast(5);
        // terms should affect many docs
        int numTerms = TestUtil.NextInt(random, 10, 100);
        HashSet<string> updateTerms = new HashSet();
        while (updateTerms.Count < numTerms)
        {
            updateTerms.Add(TestUtil.RandomSimpleString(random));
        }

        //    System.out.println("numDocs=" + numDocs + " numBinaryFields=" + numBinaryFields + "
        // numTerms=" + numTerms);
        // build a large index with many BDV fields and update terms
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int numUpdateTerms = TestUtil.NextInt(random, 1, numTerms / 10);
            for (int j = 0; j < numUpdateTerms; j++)
            {
                doc.Add(new StringField("upd", RandomPicks.RandomFrom(random, updateTerms), Store.NO));
            }

            for (int j = 0; j < numBinaryFields; j++)
            {
                long val = random.NextInt();
                doc.Add(new BinaryDocValuesField("f" + j, ToBytes(val)));
                doc.Add(new BinaryDocValuesField("cf" + j, ToBytes(val * 2)));
            }

            writer.AddDocument(doc);
        }

        // commit so there's something to apply to
        writer.Commit();
        // set to flush every 2048 bytes (approximately every 12 updates), so we get
        // many flushes during binary updates
        writer.GetConfig().SetRAMBufferSizeMB(2048.0 / 1024 / 1024);
        int numUpdates = AtLeast(100);
        //    System.out.println("numUpdates=" + numUpdates);
        for (int i = 0; i < numUpdates; i++)
        {
            int field = random.NextInt(numBinaryFields);
            Term updateTerm = new Term("upd", RandomPicks.RandomFrom(random, updateTerms));
            long value = random.NextInt();
            writer.UpdateDocValues(updateTerm, new BinaryDocValuesField("f" + field, ToBytes(value)), new BinaryDocValuesField("cf" + field, ToBytes(value * 2)));
        }

        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        foreach (LeafReaderContext context in reader.Leaves())
        {
            for (int i = 0; i < numBinaryFields; i++)
            {
                LeafReader r = context.Reader();
                BinaryDocValues f = r.GetBinaryDocValues("f" + i);
                BinaryDocValues cf = r.GetBinaryDocValues("cf" + i);
                for (int j = 0; j < r.MaxDoc(); j++)
                {
                    AssertEquals(j, f.NextDoc());
                    AssertEquals(j, cf.NextDoc());
                    AssertEquals("reader=" + r + ", field=f" + i + ", doc=" + j, GetValue(cf), GetValue(f) * 2);
                }
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdatesOrder()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("upd", "t1", Store.NO));
        doc.Add(new StringField("upd", "t2", Store.NO));
        doc.Add(new BinaryDocValuesField("f1", ToBytes(1L)));
        doc.Add(new BinaryDocValuesField("f2", ToBytes(1L)));
        writer.AddDocument(doc);
        // update f1 to 2
        writer.UpdateBinaryDocValue(new Term("upd", "t1"), "f1", ToBytes(2L));
        // update f2 to 2
        writer.UpdateBinaryDocValue(new Term("upd", "t1"), "f2", ToBytes(2L));
        // update f1 to 3
        writer.UpdateBinaryDocValue(new Term("upd", "t2"), "f1", ToBytes(3L));
        // update f2 to 3
        writer.UpdateBinaryDocValue(new Term("upd", "t2"), "f2", ToBytes(3L));
        writer.UpdateBinaryDocValue(new Term("upd", "t1"), "f1", ToBytes(4L)); // update f1 to 4 (but not f2)
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        BinaryDocValues bdv = reader.Leaves()[0].Reader().GetBinaryDocValues("f1");
        AssertEquals(0, bdv.NextDoc());
        AssertEquals(4, GetValue(bdv));
        bdv = reader.Leaves()[0].Reader().GetBinaryDocValues("f2");
        AssertEquals(0, bdv.NextDoc());
        AssertEquals(3, GetValue(bdv));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdateAllDeletedSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc", Store.NO));
        doc.Add(new BinaryDocValuesField("f1", ToBytes(1L)));
        writer.AddDocument(doc);
        writer.AddDocument(doc);
        writer.Commit();
        // delete all docs in the first segment
        writer.DeleteDocuments(new Term("id", "doc"));
        writer.AddDocument(doc);
        writer.UpdateBinaryDocValue(new Term("id", "doc"), "f1", ToBytes(2L));
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves().Count);
        BinaryDocValues bdv = reader.Leaves()[0].Reader().GetBinaryDocValues("f1");
        AssertEquals(0, bdv.NextDoc());
        AssertEquals(2L, GetValue(bdv));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdateTwoNonexistingTerms()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc", Store.NO));
        doc.Add(new BinaryDocValuesField("f1", ToBytes(1L)));
        writer.AddDocument(doc);
        // update w/ multiple nonexisting terms in same field
        writer.UpdateBinaryDocValue(new Term("c", "foo"), "f1", ToBytes(2L));
        writer.UpdateBinaryDocValue(new Term("c", "bar"), "f1", ToBytes(2L));
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves().Count);
        BinaryDocValues bdv = reader.Leaves()[0].Reader().GetBinaryDocValues("f1");
        AssertEquals(0, bdv.NextDoc());
        AssertEquals(1L, GetValue(bdv));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestIOContext()
    {
        // LUCENE-5591: make sure we pass an IOContext with an approximate
        // segmentSize in FlushInfo
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // we want a single large enough segment so that a doc-values update writes a large file
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        // manually flush
        conf.SetMaxBufferedDocs(int.MaxValue);
        conf.SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        for (int i = 0; i < 100; i++)
        {
            writer.AddDocument(Doc(i));
        }

        writer.Commit();
        writer.Dispose();
        NRTCachingDirectory cachingDir = new NRTCachingDirectory(dir, 100, 1 / (1024. * 1024.));
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // we want a single large enough segment so that a doc-values update writes a large file
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        // manually flush
        conf.SetMaxBufferedDocs(int.MaxValue);
        conf.SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        writer = new Org.Apache.Lucene.Index.IndexWriter(cachingDir, conf);
        writer.UpdateBinaryDocValue(new Term("id", "doc-0"), "val", ToBytes(100L));
        // flush
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        AssertEquals(0, cachingDir.ListCachedFiles().Length);
        IOUtils.Dispose(reader, writer, cachingDir);
    }
}