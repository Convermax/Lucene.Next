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
public class TestNumericDocValuesUpdates : LuceneTestCase
{
    private Org.Apache.Lucene.Document.Document Doc(int id)
    {
        // make sure we don't set the doc's value to 0, to not confuse with a document that's missing
        // values
        return Doc(id, id + 1);
    }

    private Org.Apache.Lucene.Document.Document Doc(int id, long val)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc-" + id, Store.NO));
        doc.Add(new NumericDocValuesField("val", val));
        return doc;
    }

    public virtual void TestMultipleUpdatesSameDoc()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // small number of docs, so use a tiny maxBufferedDocs
        conf.SetMaxBufferedDocs(3);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.UpdateDocument(new Term("id", "doc-1"), Doc(1, 1000000000L));
        writer.UpdateNumericDocValue(new Term("id", "doc-1"), "val", 1000001111L);
        writer.UpdateDocument(new Term("id", "doc-2"), Doc(2, 2000000000L));
        writer.UpdateDocument(new Term("id", "doc-2"), Doc(2, 2222222222L));
        writer.UpdateNumericDocValue(new Term("id", "doc-1"), "val", 1111111111L);
        Org.Apache.Lucene.Index.DirectoryReader reader;
        if (Random().NextBoolean())
        {
            writer.Commit();
            reader = DirectoryReader.Open(dir);
        }
        else
        {
            reader = DirectoryReader.Open(writer);
        }

        IndexSearcher searcher = new IndexSearcher(reader);
        TopFieldDocs td;
        td = searcher.Search(new TermQuery(new Term("id", "doc-1")), 1, new Sort(new SortField("val", SortField.Type.LONG)));
        AssertEquals("doc-1 missing?", 1, td.scoreDocs.Length);
        AssertEquals("doc-1 value", 1111111111L, ((FieldDoc)(td.scoreDocs[0])).fields[0]);
        td = searcher.Search(new TermQuery(new Term("id", "doc-2")), 1, new Sort(new SortField("val", SortField.Type.LONG)));
        AssertEquals("doc-2 missing?", 1, td.scoreDocs.Length);
        AssertEquals("doc-2 value", 2222222222L, ((FieldDoc)(td.scoreDocs[0])).fields[0]);
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestBiasedMixOfRandomUpdates()
    {
        // 3 types of operations: add, updated, updateDV.
        // rather then randomizing equally, we'll pick (random) cutoffs so each test run is biased,
        // in terms of some ops happen more often then others
        int ADD_CUTOFF = TestUtil.NextInt(Random(), 1, 98);
        int UPD_CUTOFF = TestUtil.NextInt(Random(), ADD_CUTOFF + 1, 99);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        int numOperations = AtLeast(1000);
        Dictionary<int, long> expected = new Dictionary(numOperations / 3);
        // start with at least one doc before any chance of updates
        int numSeedDocs = AtLeast(1);
        for (int i = 0; i < numSeedDocs; i++)
        {
            long val = Random().NextLong();
            expected.Put(i, val);
            writer.AddDocument(Doc(i, val));
        }

        for (int i = 0; i < numOperations; i++)
        {
            int op = TestUtil.NextInt(Random(), 1, 100);
            long val = Random().NextLong();
            if (op <= ADD_CUTOFF)
            {
                int id = expected.Count;
                expected.Put(id, val);
                writer.AddDocument(Doc(id, val));
            }
            else
            {
                int id = TestUtil.NextInt(Random(), 0, expected.Count - 1);
                expected.Put(id, val);
                if (op <= UPD_CUTOFF)
                {
                    writer.UpdateDocument(new Term("id", "doc-" + id), Doc(id, val));
                }
                else
                {
                    writer.UpdateNumericDocValue(new Term("id", "doc-" + id), "val", val);
                }
            }
        }

        writer.Commit();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);
        // TODO: make more efficient if max numOperations is going to be increased much
        foreach (KeyValuePair<int, long> expect in expected.EntrySet())
        {
            string id = "doc-" + expect.GetKey();
            TopFieldDocs td = searcher.Search(new TermQuery(new Term("id", id)), 1, new Sort(new SortField("val", SortField.Type.LONG)));
            AssertEquals(id + " missing?", 1, td.totalHits.Value());
            AssertEquals(id + " value", expect.GetValue(), ((FieldDoc)(td.scoreDocs[0])).fields[0]);
        }

        IOUtils.Dispose(reader, writer, dir);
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
        writer.UpdateNumericDocValue(new Term("id", "doc-0"), "val", 5L);
        AssertEquals(2, writer.GetFlushDeletesCount());
        writer.UpdateNumericDocValue(new Term("id", "doc-1"), "val", 6L);
        AssertEquals(3, writer.GetFlushDeletesCount());
        writer.UpdateNumericDocValue(new Term("id", "doc-2"), "val", 7L);
        AssertEquals(4, writer.GetFlushDeletesCount());
        writer.GetConfig().SetRAMBufferSizeMB(1000D);
        writer.UpdateNumericDocValue(new Term("id", "doc-2"), "val", 7L);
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
        writer.UpdateNumericDocValue(new Term("id", "doc-0"), "val", 2L);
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
        NumericDocValues ndv = r.GetNumericDocValues("val");
        AssertEquals(0, ndv.NextDoc());
        AssertEquals(2, ndv.LongValue());
        AssertEquals(1, ndv.NextDoc());
        AssertEquals(2, ndv.LongValue());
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
                writer.UpdateNumericDocValue(new Term("id", "doc-" + i), "val", value);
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
            NumericDocValues ndv = r.GetNumericDocValues("val");
            AssertNotNull(ndv);
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                long expected = expectedValues[i + context.docBase];
                AssertEquals(i, ndv.NextDoc());
                long actual = ndv.LongValue();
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

        if (VERBOSE)
        {
            System.@out.Println("TEST: isNRT=" + isNRT);
        }

        // update doc
        // update doc-0's value to 10
        writer.UpdateNumericDocValue(new Term("id", "doc-0"), "val", 10L);
        if (!isNRT)
        {
            writer.Commit();
        }

        // reopen reader and assert only it sees the update
        if (VERBOSE)
        {
            System.@out.Println("TEST: openIfChanged");
        }

        Org.Apache.Lucene.Index.DirectoryReader reader2 = DirectoryReader.OpenIfChanged(reader1);
        AssertNotNull(reader2);
        AssertTrue(reader1 != reader2);
        NumericDocValues dvs1 = reader1.Leaves()[0].Reader().GetNumericDocValues("val");
        AssertEquals(0, dvs1.NextDoc());
        AssertEquals(1, dvs1.LongValue());
        NumericDocValues dvs2 = reader2.Leaves()[0].Reader().GetNumericDocValues("val");
        AssertEquals(0, dvs2.NextDoc());
        AssertEquals(10, dvs2.LongValue());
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
        writer.UpdateNumericDocValue(new Term("id", "doc-3"), "val", 17L);
        writer.UpdateNumericDocValue(new Term("id", "doc-5"), "val", 17L);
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
        NumericDocValues ndv = MultiDocValues.GetNumericValues(reader, "val");
        for (int i = 0; i < expectedValues.Length; i++)
        {
            AssertEquals(i, ndv.NextDoc());
            AssertEquals(expectedValues[i], ndv.LongValue());
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdatesWithDeletes()
    {
        // update and delete different documents in the same commit session
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMergePolicy(NoMergePolicy.INSTANCE); // otherwise a singleton merge could get rid of the delete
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
        writer.UpdateNumericDocValue(new Term("id", "doc-1"), "val", 17L);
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
        NumericDocValues values = r.GetNumericDocValues("val");
        AssertEquals(1, values.Advance(1));
        AssertEquals(17, values.LongValue());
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
        // update all docs' ndv field
        writer.UpdateNumericDocValue(new Term("dvUpdateKey", "dv"), "ndv", 17L);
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
            AssertEquals(17, ndv.LongValue());
            AssertEquals(i, bdv.NextDoc());
            BytesRef term = bdv.BinaryValue();
            AssertEquals(NewBytesRef(Convert.ToString(i)), term);
            AssertEquals(i, sdv.NextDoc());
            term = sdv.LookupOrd(sdv.OrdValue());
            AssertEquals(NewBytesRef(Convert.ToString(i)), term);
            AssertEquals(i, ssdv.NextDoc());
            long ord = ssdv.NextOrd();
            term = ssdv.LookupOrd(ord);
            AssertEquals(i, int.Parse(term.Utf8ToString()));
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

    public virtual void TestMultipleNumericDocValues()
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
            doc.Add(new NumericDocValuesField("ndv1", i));
            doc.Add(new NumericDocValuesField("ndv2", i));
            writer.AddDocument(doc);
        }

        writer.Commit();
        // update all docs' ndv1 field
        writer.UpdateNumericDocValue(new Term("dvUpdateKey", "dv"), "ndv1", 17L);
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader r = reader.Leaves()[0].Reader();
        NumericDocValues ndv1 = r.GetNumericDocValues("ndv1");
        NumericDocValues ndv2 = r.GetNumericDocValues("ndv2");
        for (int i = 0; i < r.MaxDoc(); i++)
        {
            AssertEquals(i, ndv1.NextDoc());
            AssertEquals(17, ndv1.LongValue());
            AssertEquals(i, ndv2.NextDoc());
            AssertEquals(i, ndv2.LongValue());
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
                doc.Add(new NumericDocValuesField("ndv", 5));
            }

            writer.AddDocument(doc);
        }

        writer.Commit();
        if (VERBOSE)
        {
            System.@out.Println("TEST: first commit");
        }

        // update all docs' ndv field
        writer.UpdateNumericDocValue(new Term("dvUpdateKey", "dv"), "ndv", 17L);
        if (VERBOSE)
        {
            System.@out.Println("TEST: first close");
        }

        writer.Dispose();
        if (VERBOSE)
        {
            System.@out.Println("TEST: done close");
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        if (VERBOSE)
        {
            System.@out.Println("TEST: got reader=reader");
        }

        LeafReader r = reader.Leaves()[0].Reader();
        NumericDocValues ndv = r.GetNumericDocValues("ndv");
        for (int i = 0; i < r.MaxDoc(); i++)
        {
            AssertEquals(i, ndv.NextDoc());
            AssertEquals("doc=" + i + " has wrong numeric doc value", 17, ndv.LongValue());
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdateNonNumericDocValuesField()
    {
        // we don't support adding new fields or updating existing non-numeric-dv
        // fields through numeric updates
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
            writer.UpdateNumericDocValue(new Term("key", "doc"), "ndv", 17L);
        }));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            writer.UpdateNumericDocValue(new Term("key", "doc"), "foo", 17L);
        }));
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestDifferentDVFormatPerField()
    {
        // test relies on separate instances of the "same thing"
        if (!(TestUtil.GetDefaultDocValuesFormat() != TestUtil.GetDefaultDocValuesFormat()))
            Debug.Fail("TestUtil.GetDefaultDocValuesFormat()!=TestUtil.GetDefaultDocValuesFormat()");
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetCodec(new AnonymousAssertingCodec());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("key", "doc", Store.NO));
        doc.Add(new NumericDocValuesField("ndv", 5));
        doc.Add(new SortedDocValuesField("sorted", NewBytesRef("value")));
        // flushed document
        writer.AddDocument(doc);
        writer.Commit();
        // in-memory document
        writer.AddDocument(doc);
        writer.UpdateNumericDocValue(new Term("key", "doc"), "ndv", 17L);
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        NumericDocValues ndv = MultiDocValues.GetNumericValues(reader, "ndv");
        SortedDocValues sdv = MultiDocValues.GetSortedValues(reader, "sorted");
        for (int i = 0; i < reader.MaxDoc(); i++)
        {
            AssertEquals(i, ndv.NextDoc());
            AssertEquals(17, ndv.LongValue());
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
        doc.Add(new NumericDocValuesField("ndv", 5));
        // flushed document
        writer.AddDocument(doc);
        writer.Commit();
        // in-memory document
        writer.AddDocument(doc);
        // update existing field
        writer.UpdateNumericDocValue(new Term("key", "doc"), "ndv", 17L);
        writer.UpdateNumericDocValue(new Term("key", "doc"), "ndv", 3L); // update existing field 2nd time in this commit
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        NumericDocValues ndv = MultiDocValues.GetNumericValues(reader, "ndv");
        for (int i = 0; i < reader.MaxDoc(); i++)
        {
            AssertEquals(i, ndv.NextDoc());
            AssertEquals(3, ndv.LongValue());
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
        if (VERBOSE)
        {
            System.@out.Println("TEST: " + numRounds + " rounds");
        }

        for (int rnd = 0; rnd < numRounds; rnd++)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: round=" + rnd);
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("key", "doc", Store.NO));
            doc.Add(new NumericDocValuesField("ndv", -1));
            int numDocs = AtLeast(30);
            if (VERBOSE)
            {
                System.@out.Println("TEST: " + numDocs + " docs");
            }

            for (int i = 0; i < numDocs; i++)
            {
                doc.RemoveField("id");
                doc.Add(new StringField("id", Convert.ToString(docid), Store.YES));
                if (VERBOSE)
                {
                    System.@out.Println("TEST: add doc id=" + docid);
                }

                writer.AddDocument(doc);
                docid++;
            }

            long value = rnd + 1;
            if (VERBOSE)
            {
                System.@out.Println("TEST: update all ndv values to " + value);
            }

            writer.UpdateNumericDocValue(new Term("key", "doc"), "ndv", value);
            if (random.NextDouble() < 0.2)
            {
                // randomly delete one doc
                int delID = random.NextInt(docid);
                if (VERBOSE)
                {
                    System.@out.Println("TEST: delete random doc id=" + delID);
                }

                writer.DeleteDocuments(new Term("id", Convert.ToString(delID)));
            }

            // randomly commit or reopen-IW (or nothing), before forceMerge
            if (random.NextDouble() < 0.4)
            {
                if (VERBOSE)
                {
                    System.@out.Println("\nTEST: commit writer");
                }

                writer.Commit();
            }
            else if (random.NextDouble() < 0.1)
            {
                if (VERBOSE)
                {
                    System.@out.Println("\nTEST: close writer");
                }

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
            doc.Add(new StringField("id", Convert.ToString(docid), Store.YES));
            doc.Add(new StringField("key", "doc", Store.NO));
            doc.Add(new NumericDocValuesField("ndv", value));
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: add one more doc id=" + docid);
            }

            writer.AddDocument(doc);
            docid++;
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: force merge");
            }

            writer.ForceMerge(1, true);
            Org.Apache.Lucene.Index.DirectoryReader reader;
            if (random.NextBoolean())
            {
                if (VERBOSE)
                {
                    System.@out.Println("\nTEST: commit and open non-NRT reader");
                }

                writer.Commit();
                reader = DirectoryReader.Open(dir);
            }
            else
            {
                if (VERBOSE)
                {
                    System.@out.Println("\nTEST: open NRT reader");
                }

                reader = DirectoryReader.Open(writer);
            }

            if (VERBOSE)
            {
                System.@out.Println("TEST: got reader=" + reader);
            }

            AssertEquals(1, reader.Leaves().Count);
            LeafReader r = reader.Leaves()[0].Reader();
            AssertNull("index should have no deletes after forceMerge", r.GetLiveDocs());
            NumericDocValues ndv = r.GetNumericDocValues("ndv");
            AssertNotNull(ndv);
            if (VERBOSE)
            {
                System.@out.Println("TEST: maxDoc=" + r.MaxDoc());
            }

            StoredFields storedFields = r.StoredFields();
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                Org.Apache.Lucene.Document.Document rdoc = storedFields.Document(i);
                AssertEquals(i, ndv.NextDoc());
                AssertEquals("docid=" + i + " has wrong ndv value; doc=" + rdoc, value, ndv.LongValue());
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
        doc.Add(new NumericDocValuesField("ndv", 5));
        // flushed document
        writer.AddDocument(doc);
        writer.Commit();
        // in-memory document
        writer.AddDocument(doc);
        writer.UpdateNumericDocValue(new Term("k1", "v1"), "ndv", 17L);
        writer.UpdateNumericDocValue(new Term("k2", "v2"), "ndv", 3L);
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        NumericDocValues ndv = MultiDocValues.GetNumericValues(reader, "ndv");
        for (int i = 0; i < reader.MaxDoc(); i++)
        {
            AssertEquals(i, ndv.NextDoc());
            AssertEquals(3, ndv.LongValue());
        }

        reader.Dispose();
        dir.Dispose();
    }

    internal class OneSortDoc : IComparable<OneSortDoc>
    {
        public long value;
        public readonly long sortValue;
        public readonly int id;
        public bool deleted;
        public OneSortDoc(int id, long value, long sortValue)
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
        int numIters = AtLeast(1000);
        for (int iter = 0; iter < numIters; iter++)
        {
            int value = Random().NextInt(valueRange);
            if (docs.IsEmpty() || Random().NextInt(3) == 1)
            {
                int id = docs.Count;
                // add new doc
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewStringField("id", Convert.ToString(id), Field.Store.YES));
                doc.Add(new NumericDocValuesField("number", value));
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

                w.UpdateNumericDocValue(new Term("id", Convert.ToString(idToUpdate)), "number", (long)(value));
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
                    NumericDocValues values = leafReader.GetNumericDocValues("number");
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
                        AssertEquals(sortDoc.value, values.LongValue());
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
        if (VERBOSE)
        {
            System.@out.Println("TEST: isNRT=" + isNRT);
        }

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
            if (VERBOSE)
            {
                System.@out.Println("TEST: round=" + i + ", numDocs=" + numDocs);
            }

            for (int j = 0; j < numDocs; j++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", "doc-" + docID, Store.YES));
                // update key
                doc.Add(new StringField("key", "all", Store.NO));
                // add all fields with their current value
                for (int f = 0; f < fieldValues.Length; f++)
                {
                    doc.Add(new NumericDocValuesField("f" + f, fieldValues[f]));
                }

                writer.AddDocument(doc);
                if (VERBOSE)
                {
                    System.@out.Println("TEST add doc id=" + docID);
                }

                ++docID;
            }

            int fieldIdx = random.NextInt(fieldValues.Length);
            string updateField = "f" + fieldIdx;
            if (VERBOSE)
            {
                System.@out.Println("TEST: update field=" + updateField + " for all docs to value=" + (fieldValues[fieldIdx] + 1));
            }

            writer.UpdateNumericDocValue(new Term("key", "all"), updateField, ++fieldValues[fieldIdx]);
            if (random.NextDouble() < 0.2)
            {
                int deleteDoc = random.NextInt(numDocs); // might also delete an already deleted document, ok!
                if (VERBOSE)
                {
                    System.@out.Println("TEST: delete doc id=" + deleteDoc);
                }

                writer.DeleteDocuments(new Term("id", "doc-" + deleteDoc));
            }

            // verify reader
            if (isNRT == false)
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: now commit");
                }

                writer.Commit();
            }

            Org.Apache.Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(reader);
            AssertNotNull(newReader);
            reader.Dispose();
            reader = newReader;
            if (VERBOSE)
            {
                System.@out.Println("TEST: got reader maxDoc=" + reader.MaxDoc() + " " + reader);
            }

            // we delete at most one document per round
            AssertTrue(reader.NumDocs() > 0);
            foreach (LeafReaderContext context in reader.Leaves())
            {
                LeafReader r = context.Reader();
                Bits liveDocs = r.GetLiveDocs();
                StoredFields storedFields = r.StoredFields();
                for (int field = 0; field < fieldValues.Length; field++)
                {
                    string f = "f" + field;
                    NumericDocValues ndv = r.GetNumericDocValues(f);
                    AssertNotNull(ndv);
                    int maxDoc = r.MaxDoc();
                    for (int doc = 0; doc < maxDoc; doc++)
                    {
                        if (liveDocs == null || liveDocs[doc])
                        {
                            AssertEquals("advanced to wrong doc in seg=" + r, doc, ndv.Advance(doc));
                            AssertEquals("invalid value for docID=" + doc + " id=" + storedFields.Document(doc)["id"] + ", field=" + f + ", reader=" + r + " doc=" + storedFields.Document(doc), fieldValues[field], ndv.LongValue());
                        }
                    }
                }
            }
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
        // first segment with NDV
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc0", Store.NO));
        doc.Add(new NumericDocValuesField("ndv", 3));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        // document without 'ndv' field
        doc.Add(new StringField("id", "doc4", Store.NO));
        writer.AddDocument(doc);
        writer.Commit();
        // second segment with no NDV
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc1", Store.NO));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        // document that isn't updated
        doc.Add(new StringField("id", "doc2", Store.NO));
        writer.AddDocument(doc);
        writer.Commit();
        // update document in the first segment - should not affect docsWithField of
        // the document without NDV field
        writer.UpdateNumericDocValue(new Term("id", "doc0"), "ndv", 5L);
        // update document in the second segment - field should be added and we should
        // be able to handle the other document correctly (e.g. no NPE)
        writer.UpdateNumericDocValue(new Term("id", "doc1"), "ndv", 5L);
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        foreach (LeafReaderContext context in reader.Leaves())
        {
            LeafReader r = context.Reader();
            NumericDocValues ndv = r.GetNumericDocValues("ndv");
            AssertEquals(0, ndv.NextDoc());
            AssertEquals(5L, ndv.LongValue());
            // docID 1 has no ndv value
            AssertTrue(ndv.NextDoc() > 1);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdateSegmentWithNoDocValues2()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // prevent merges, otherwise by the time updates are applied
        // (writer.close()), the segments might have merged and that update becomes
        // legit.
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        // first segment with NDV
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc0", Store.NO));
        doc.Add(new NumericDocValuesField("ndv", 3));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        // document without 'ndv' field
        doc.Add(new StringField("id", "doc4", Store.NO));
        writer.AddDocument(doc);
        writer.Commit();
        // second segment with no NDV, but another dv field "foo"
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc1", Store.NO));
        doc.Add(new NumericDocValuesField("foo", 3));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        // document that isn't updated
        doc.Add(new StringField("id", "doc2", Store.NO));
        writer.AddDocument(doc);
        writer.Commit();
        // update document in the first segment - should not affect docsWithField of
        // the document without NDV field
        writer.UpdateNumericDocValue(new Term("id", "doc0"), "ndv", 5L);
        // update document in the second segment - field should be added and we should
        // be able to handle the other document correctly (e.g. no NPE)
        writer.UpdateNumericDocValue(new Term("id", "doc1"), "ndv", 5L);
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        foreach (LeafReaderContext context in reader.Leaves())
        {
            LeafReader r = context.Reader();
            NumericDocValues ndv = r.GetNumericDocValues("ndv");
            AssertEquals(0, ndv.NextDoc());
            AssertEquals(5L, ndv.LongValue());
            AssertTrue(ndv.NextDoc() > 1);
        }

        reader.Dispose();
        TestUtil.CheckIndex(dir);
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        reader = DirectoryReader.Open(dir);
        LeafReader ar = GetOnlyLeafReader(reader);
        AssertEquals(DocValuesType.NUMERIC, ar.GetFieldInfos().FieldInfo("foo").GetDocValuesType());
        IndexSearcher searcher = new IndexSearcher(reader);
        TopFieldDocs td;
        // doc0
        td = searcher.Search(new TermQuery(new Term("id", "doc0")), 1, new Sort(new SortField("ndv", SortField.Type.LONG)));
        AssertEquals(5L, ((FieldDoc)(td.scoreDocs[0])).fields[0]);
        // doc1
        td = searcher.Search(new TermQuery(new Term("id", "doc1")), 1, new Sort(new SortField("ndv", SortField.Type.LONG), new SortField("foo", SortField.Type.LONG)));
        AssertEquals(5L, ((FieldDoc)(td.scoreDocs[0])).fields[0]);
        AssertEquals(3L, ((FieldDoc)(td.scoreDocs[0])).fields[1]);
        // doc2
        td = searcher.Search(new TermQuery(new Term("id", "doc2")), 1, new Sort(new SortField("ndv", SortField.Type.LONG)));
        AssertEquals(0L, ((FieldDoc)(td.scoreDocs[0])).fields[0]);
        // doc4
        td = searcher.Search(new TermQuery(new Term("id", "doc4")), 1, new Sort(new SortField("ndv", SortField.Type.LONG)));
        AssertEquals(0L, ((FieldDoc)(td.scoreDocs[0])).fields[0]);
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
        // first segment with ndv and ndv2 fields
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc0", Store.NO));
        doc.Add(new NumericDocValuesField("ndv", 5));
        doc.Add(new StringField("ndv2", "10", Store.NO));
        doc.Add(new NumericDocValuesField("ndv2", 10));
        writer.AddDocument(doc);
        writer.Commit();
        // second segment with no ndv and ndv2 fields
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "doc1", Store.NO));
        writer.AddDocument(doc);
        writer.Commit();
        // update docValues of "ndv" field in the second segment
        // since global "ndv" field is docValues only field this is allowed
        writer.UpdateNumericDocValue(new Term("id", "doc1"), "ndv", 5L);
        // update docValues of "ndv2" field in the second segment
        // since global "ndv2" field is not docValues only field this NOT allowed
        ArgumentException exception = ExpectThrows(typeof(ArgumentException), (() => writer.UpdateNumericDocValue(new Term("id", "doc1"), "ndv2", 10L)));
        string expectedErrMsg = "Can't update [NUMERIC] doc values; the field [ndv2] must be doc values only field, but is also indexed with postings.";
        AssertEquals(expectedErrMsg, exception.GetMessage());
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        foreach (LeafReaderContext context in reader.Leaves())
        {
            LeafReader r = context.Reader();
            NumericDocValues ndv = r.GetNumericDocValues("ndv");
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                AssertEquals(i, ndv.NextDoc());
                AssertEquals(5L, ndv.LongValue());
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdateNumericDVFieldWithSameNameAsPostingField()
    {
        // this used to fail because FieldInfos.Builder neglected to update
        // globalFieldMaps.docValuesTypes map
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("f", "mock-value", Store.NO));
        doc.Add(new NumericDocValuesField("f", 5));
        writer.AddDocument(doc);
        writer.Commit();
        ArgumentException exception = ExpectThrows(typeof(ArgumentException), (() => writer.UpdateNumericDocValue(new Term("f", "mock-value"), "f", 17L)));
        string expectedErrMsg = "Can't update [NUMERIC] doc values; the field [f] must be doc values only field, but is also indexed with postings.";
        AssertEquals(expectedErrMsg, exception.GetMessage());
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        NumericDocValues ndv = r.Leaves()[0].Reader().GetNumericDocValues("f");
        AssertEquals(0, ndv.NextDoc());
        AssertEquals(5, ndv.LongValue());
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
                doc.Add(new NumericDocValuesField("f" + j, value));
                // control, always updated to f * 2
                doc.Add(new NumericDocValuesField("cf" + j, value * 2));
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
                NumericDocValues ndv = r.GetNumericDocValues("f" + i);
                NumericDocValues control = r.GetNumericDocValues("cf" + i);
                Bits liveDocs = r.GetLiveDocs();
                for (int j = 0; j < r.MaxDoc(); j++)
                {
                    if (liveDocs == null || liveDocs[j])
                    {
                        AssertEquals(j, ndv.Advance(j));
                        AssertEquals(j, control.Advance(j));
                        AssertEquals(control.LongValue(), ndv.LongValue() * 2);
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
                    long updValue = random.NextInt();
                    writer.UpdateDocValues(t, new NumericDocValuesField(f, updValue), new NumericDocValuesField(cf, updValue * 2));
                    if (random.NextDouble() < 0.2)
                    {
                        // delete a random document
                        int doc = random.NextInt(numDocs);
                        writer.DeleteDocuments(new Term("id", "doc" + doc));
                    }

                    if (random.NextDouble() < 0.05)
                    {
                        // commit every 20 updates on average
                        writer.Commit();
                    }

                    if (random.NextDouble() < 0.1)
                    {
                        // reopen NRT reader (apply updates), on average once every 10
                        // updates
                        if (reader == null)
                        {
                            reader = DirectoryReader.Open(writer);
                        }
                        else
                        {
                            Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(reader, writer);
                            if (r2 != null)
                            {
                                reader.Dispose();
                                reader = r2;
                            }
                        }
                    }
                }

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
            doc.Add(new NumericDocValuesField("f", value));
            doc.Add(new NumericDocValuesField("cf", value * 2));
            writer.AddDocument(doc);
        }

        int numGens = AtLeast(5);
        for (int i = 0; i < numGens; i++)
        {
            int doc = Random().NextInt(numDocs);
            Term t = new Term("id", "doc" + doc);
            long value = Random().NextLong();
            writer.UpdateDocValues(t, new NumericDocValuesField("f", value), new NumericDocValuesField("cf", value * 2));
            Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
            foreach (LeafReaderContext context in reader.Leaves())
            {
                LeafReader r = context.Reader();
                NumericDocValues fndv = r.GetNumericDocValues("f");
                NumericDocValues cfndv = r.GetNumericDocValues("cf");
                for (int j = 0; j < r.MaxDoc(); j++)
                {
                    AssertEquals(j, fndv.NextDoc());
                    AssertEquals(j, cfndv.NextDoc());
                    AssertEquals(cfndv.LongValue(), fndv.LongValue() * 2);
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
        doc.Add(new NumericDocValuesField("f1", 5L));
        doc.Add(new NumericDocValuesField("f2", 13L));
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
        doc.Add(new NumericDocValuesField("f1", 17L));
        doc.Add(new NumericDocValuesField("f2", 2L));
        writer.AddDocument(doc);
        writer.UpdateNumericDocValue(new Term("id", "d0"), "f1", 12L);
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        NumericDocValues f1 = MultiDocValues.GetNumericValues(reader, "f1");
        NumericDocValues f2 = MultiDocValues.GetNumericValues(reader, "f2");
        AssertEquals(0, f1.NextDoc());
        AssertEquals(12L, f1.LongValue());
        AssertEquals(0, f2.NextDoc());
        AssertEquals(13L, f2.LongValue());
        AssertEquals(1, f1.NextDoc());
        AssertEquals(17L, f1.LongValue());
        AssertEquals(1, f2.NextDoc());
        AssertEquals(2L, f2.LongValue());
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
            doc.Add(new NumericDocValuesField("ndv", 4L));
            doc.Add(new NumericDocValuesField("control", 8L));
            writer.AddDocument(doc);
        }

        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        // update some docs to a random value
        long value = Random().NextInt();
        Term term = new Term("id", RandomPicks.RandomFrom(Random(), randomTerms));
        writer.UpdateDocValues(term, new NumericDocValuesField("ndv", value), new NumericDocValuesField("control", value * 2));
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
            NumericDocValues ndv = r.GetNumericDocValues("ndv");
            NumericDocValues control = r.GetNumericDocValues("control");
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                AssertEquals(i, ndv.NextDoc());
                AssertEquals(i, control.NextDoc());
                AssertEquals(ndv.LongValue() * 2, control.LongValue());
            }
        }

        reader.Dispose();
        IOUtils.Dispose(dir1, dir2);
    }

    public virtual void TestAddNewFieldAfterAddIndexes()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        int numDocs = AtLeast(50);
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, conf))
        {
            // create first index
            for (int i = 0; i < numDocs; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", Convert.ToString(i), Store.NO));
                doc.Add(new NumericDocValuesField("a1", 0L));
                doc.Add(new NumericDocValuesField("a2", 1L));
                writer.AddDocument(doc);
            }
        }

        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir2, conf))
        {
            // create second index
            for (int i = 0; i < numDocs; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", Convert.ToString(i), Store.NO));
                doc.Add(new NumericDocValuesField("i1", 0L));
                doc.Add(new NumericDocValuesField("i2", 1L));
                doc.Add(new NumericDocValuesField("i3", 2L));
                writer.AddDocument(doc);
            }
        }

        Org.Apache.Lucene.Store.Directory mainDir = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(mainDir, conf))
        {
            writer.AddIndexes(dir1, dir2);
            IList<FieldInfos> originalFieldInfos = new List();
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                foreach (LeafReaderContext leaf in reader.Leaves())
                {
                    originalFieldInfos.Add(leaf.Reader().GetFieldInfos());
                }
            }

            AssertTrue(originalFieldInfos.Count > 0);
            // update all doc values
            long value = Random().NextInt();
            for (int i = 0; i < numDocs; i++)
            {
                Term term = new Term("id", NewBytesRef(Convert.ToString(i)));
                writer.UpdateDocValues(term, new NumericDocValuesField("ndv", value));
            }

            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                for (int i = 0; i < reader.Leaves().Count; i++)
                {
                    LeafReader leafReader = reader.Leaves()[i].Reader();
                    FieldInfos origFieldInfos = originalFieldInfos[i];
                    FieldInfos newFieldInfos = leafReader.GetFieldInfos();
                    EnsureConsistentFieldInfos(origFieldInfos, newFieldInfos);
                    AssertEquals(DocValuesType.NUMERIC, newFieldInfos.FieldInfo("ndv").GetDocValuesType());
                    NumericDocValues ndv = leafReader.GetNumericDocValues("ndv");
                    for (int docId = 0; docId < leafReader.MaxDoc(); docId++)
                    {
                        AssertEquals(docId, ndv.NextDoc());
                        AssertEquals(ndv.LongValue(), value);
                    }
                }
            }
        }

        IOUtils.Dispose(dir1, dir2, mainDir);
    }

    public virtual void TestUpdatesAfterAddIndexes()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        int numDocs = AtLeast(50);
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, conf))
        {
            // create first index
            for (int i = 0; i < numDocs; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", Convert.ToString(i), Store.NO));
                doc.Add(new NumericDocValuesField("ndv", 4L));
                doc.Add(new NumericDocValuesField("control", 8L));
                doc.Add(new LongPoint("i1", 4L));
                writer.AddDocument(doc);
            }
        }

        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir2, conf))
        {
            // create second index
            for (int i = numDocs; i < numDocs * 2; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", Convert.ToString(i), Store.NO));
                doc.Add(new NumericDocValuesField("ndv", 2L));
                doc.Add(new NumericDocValuesField("control", 4L));
                doc.Add(new LongPoint("i2", 16L));
                doc.Add(new LongPoint("i2", 24L));
                writer.AddDocument(doc);
            }
        }

        Org.Apache.Lucene.Store.Directory mainDir = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(mainDir, conf))
        {
            writer.AddIndexes(dir1, dir2);
            IList<FieldInfos> originalFieldInfos = new List();
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                foreach (LeafReaderContext leaf in reader.Leaves())
                {
                    originalFieldInfos.Add(leaf.Reader().GetFieldInfos());
                }
            }

            AssertTrue(originalFieldInfos.Count > 0);
            // update some docs to a random value
            long value = Random().NextInt();
            Term term = new Term("id", NewBytesRef(Convert.ToString(Random().NextInt(numDocs) * 2)));
            writer.UpdateDocValues(term, new NumericDocValuesField("ndv", value), new NumericDocValuesField("control", value * 2));
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                for (int i = 0; i < reader.Leaves().Count; i++)
                {
                    LeafReader leafReader = reader.Leaves()[i].Reader();
                    FieldInfos origFieldInfos = originalFieldInfos[i];
                    FieldInfos newFieldInfos = leafReader.GetFieldInfos();
                    EnsureConsistentFieldInfos(origFieldInfos, newFieldInfos);
                    AssertNotNull(newFieldInfos.FieldInfo("ndv"));
                    AssertEquals(DocValuesType.NUMERIC, newFieldInfos.FieldInfo("ndv").GetDocValuesType());
                    AssertEquals(DocValuesType.NUMERIC, newFieldInfos.FieldInfo("control").GetDocValuesType());
                    NumericDocValues ndv = leafReader.GetNumericDocValues("ndv");
                    NumericDocValues control = leafReader.GetNumericDocValues("control");
                    for (int docId = 0; docId < leafReader.MaxDoc(); docId++)
                    {
                        AssertEquals(docId, ndv.NextDoc());
                        AssertEquals(docId, control.NextDoc());
                        AssertEquals(ndv.LongValue() * 2, control.LongValue());
                    }
                }

                IndexSearcher searcher = new IndexSearcher(reader);
                AssertEquals(numDocs, searcher.Count(LongPoint.NewExactQuery("i1", 4L)));
                AssertEquals(numDocs, searcher.Count(LongPoint.NewExactQuery("i2", 16L)));
                AssertEquals(numDocs, searcher.Count(LongPoint.NewExactQuery("i2", 24L)));
            }
        }

        IOUtils.Dispose(dir1, dir2, mainDir);
    }

    private void EnsureConsistentFieldInfos(FieldInfos old, FieldInfos after)
    {
        foreach (FieldInfo fi in old)
        {
            AssertNotNull(after.FieldInfo(fi.number));
            AssertNotNull(after.FieldInfo(fi.name));
            AssertEquals(fi.number, after.FieldInfo(fi.name).number);
            AssertTrue(fi.GetDocValuesGen() <= after.FieldInfo(fi.name).GetDocValuesGen());
        }
    }

    public virtual void TestDeleteUnusedUpdatesFiles()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "d0", Store.NO));
        doc.Add(new NumericDocValuesField("f1", 1L));
        doc.Add(new NumericDocValuesField("f2", 1L));
        writer.AddDocument(doc);
        // update each field twice to make sure all unneeded files are deleted
        foreach (string f in new string[]
        {
            "f1",
            "f2"
        }

        )
        {
            writer.UpdateNumericDocValue(new Term("id", "d0"), f, 2L);
            writer.Commit();
            int numFiles = dir.ListAll().Length;
            // update again, number of files shouldn't change (old field's gen is
            // removed)
            writer.UpdateNumericDocValue(new Term("id", "d0"), f, 3L);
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
        int numDocs = TEST_NIGHTLY ? AtLeast(20000) : AtLeast(200);
        int numNumericFields = AtLeast(5);
        // terms should affect many docs
        int numTerms = TestUtil.NextInt(random, 10, 100);
        HashSet<string> updateTerms = new HashSet();
        while (updateTerms.Count < numTerms)
        {
            updateTerms.Add(TestUtil.RandomSimpleString(random));
        }

        // build a large index with many NDV fields and update terms
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int numUpdateTerms = TestUtil.NextInt(random, 1, numTerms / 10);
            for (int j = 0; j < numUpdateTerms; j++)
            {
                doc.Add(new StringField("upd", RandomPicks.RandomFrom(random, updateTerms), Store.NO));
            }

            for (int j = 0; j < numNumericFields; j++)
            {
                long val = random.NextInt();
                doc.Add(new NumericDocValuesField("f" + j, val));
                doc.Add(new NumericDocValuesField("cf" + j, val * 2));
            }

            writer.AddDocument(doc);
        }

        // commit so there's something to apply to
        writer.Commit();
        // set to flush every 2048 bytes (approximately every 12 updates), so we get
        // many flushes during numeric updates
        writer.GetConfig().SetRAMBufferSizeMB(2048.0 / 1024 / 1024);
        int numUpdates = AtLeast(100);
        for (int i = 0; i < numUpdates; i++)
        {
            int field = random.NextInt(numNumericFields);
            Term updateTerm = new Term("upd", RandomPicks.RandomFrom(random, updateTerms));
            long value = random.NextInt();
            writer.UpdateDocValues(updateTerm, new NumericDocValuesField("f" + field, value), new NumericDocValuesField("cf" + field, value * 2));
        }

        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        foreach (LeafReaderContext context in reader.Leaves())
        {
            for (int i = 0; i < numNumericFields; i++)
            {
                LeafReader r = context.Reader();
                NumericDocValues f = r.GetNumericDocValues("f" + i);
                NumericDocValues cf = r.GetNumericDocValues("cf" + i);
                for (int j = 0; j < r.MaxDoc(); j++)
                {
                    AssertEquals(j, f.NextDoc());
                    AssertEquals(j, cf.NextDoc());
                    AssertEquals("reader=" + r + ", field=f" + i + ", doc=" + j, cf.LongValue(), f.LongValue() * 2);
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
        doc.Add(new NumericDocValuesField("f1", 1L));
        doc.Add(new NumericDocValuesField("f2", 1L));
        writer.AddDocument(doc);
        // update f1 to 2
        writer.UpdateNumericDocValue(new Term("upd", "t1"), "f1", 2L);
        // update f2 to 2
        writer.UpdateNumericDocValue(new Term("upd", "t1"), "f2", 2L);
        // update f1 to 3
        writer.UpdateNumericDocValue(new Term("upd", "t2"), "f1", 3L);
        // update f2 to 3
        writer.UpdateNumericDocValue(new Term("upd", "t2"), "f2", 3L);
        // update f1 to 4 (but not f2)
        writer.UpdateNumericDocValue(new Term("upd", "t1"), "f1", 4L);
        if (VERBOSE)
        {
            System.@out.Println("TEST: now close");
        }

        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        NumericDocValues dvs = reader.Leaves()[0].Reader().GetNumericDocValues("f1");
        AssertEquals(0, dvs.NextDoc());
        AssertEquals(4, dvs.LongValue());
        dvs = reader.Leaves()[0].Reader().GetNumericDocValues("f2");
        AssertEquals(0, dvs.NextDoc());
        AssertEquals(3, dvs.LongValue());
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
        doc.Add(new NumericDocValuesField("f1", 1L));
        writer.AddDocument(doc);
        writer.AddDocument(doc);
        writer.Commit();
        // delete all docs in the first segment
        writer.DeleteDocuments(new Term("id", "doc"));
        writer.AddDocument(doc);
        writer.UpdateNumericDocValue(new Term("id", "doc"), "f1", 2L);
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves().Count);
        NumericDocValues dvs = reader.Leaves()[0].Reader().GetNumericDocValues("f1");
        AssertEquals(0, dvs.NextDoc());
        AssertEquals(2, dvs.LongValue());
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
        doc.Add(new NumericDocValuesField("f1", 1L));
        writer.AddDocument(doc);
        // update w/ multiple nonexisting terms in same field
        writer.UpdateNumericDocValue(new Term("c", "foo"), "f1", 2L);
        writer.UpdateNumericDocValue(new Term("c", "bar"), "f1", 2L);
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves().Count);
        NumericDocValues dvs = reader.Leaves()[0].Reader().GetNumericDocValues("f1");
        AssertEquals(0, dvs.NextDoc());
        AssertEquals(1, dvs.LongValue());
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
        writer.UpdateNumericDocValue(new Term("id", "doc-0"), "val", 100L);
        // flush
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        AssertEquals(0, cachingDir.ListCachedFiles().Length);
        IOUtils.Dispose(reader, writer, cachingDir);
    }
}