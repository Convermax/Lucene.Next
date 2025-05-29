using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestDocValuesIndexing : LuceneTestCase
{
    public virtual void TestAddIndexes()
    {
        Org.Apache.Lucene.Store.Directory d1 = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d1);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv", 1));
        w.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader r1 = w.GetReader();
        w.Dispose();
        Org.Apache.Lucene.Store.Directory d2 = NewDirectory();
        w = new RandomIndexWriter(Random(), d2);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv", 2));
        w.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader r2 = w.GetReader();
        w.Dispose();
        Org.Apache.Lucene.Store.Directory d3 = NewDirectory();
        w = new RandomIndexWriter(Random(), d3);
        w.AddIndexes(SlowCodecReaderWrapper.Wrap(GetOnlyLeafReader(r1)), SlowCodecReaderWrapper.Wrap(GetOnlyLeafReader(r2)));
        r1.Dispose();
        d1.Dispose();
        r2.Dispose();
        d2.Dispose();
        w.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader r3 = w.GetReader();
        w.Dispose();
        LeafReader sr = GetOnlyLeafReader(r3);
        AssertEquals(2, sr.NumDocs());
        NumericDocValues docValues = sr.GetNumericDocValues("dv");
        AssertNotNull(docValues);
        r3.Dispose();
        d3.Dispose();
    }

    public virtual void TestMultiValuedDocValuesField()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field f = new NumericDocValuesField("field", 17);
        doc.Add(f);
        // add the doc
        w.AddDocument(doc);
        // Index doc values are single-valued so we should not
        // be able to add same field more than once:
        doc.Add(f);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
            Fail("didn't hit expected exception");
        }));
        Org.Apache.Lucene.Index.DirectoryReader r = w.GetReader();
        w.Dispose();
        NumericDocValues values = DocValues.GetNumeric(GetOnlyLeafReader(r), "field");
        AssertEquals(0, values.NextDoc());
        AssertEquals(17, values.LongValue());
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestDifferentTypedDocValuesField()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("field", 17));
        w.AddDocument(doc);
        // Index doc values are single-valued so we should not
        // be able to add same field more than once:
        doc.Add(new BinaryDocValuesField("field", NewBytesRef("blah")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        Org.Apache.Lucene.Index.DirectoryReader r = w.GetReader();
        w.Dispose();
        NumericDocValues values = DocValues.GetNumeric(GetOnlyLeafReader(r), "field");
        AssertEquals(0, values.NextDoc());
        AssertEquals(17, values.LongValue());
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestDifferentTypedDocValuesField2()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("field", 17));
        w.AddDocument(doc);
        // Index doc values are single-valued so we should not
        // be able to add same field more than once:
        doc.Add(new SortedDocValuesField("field", NewBytesRef("hello")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        Org.Apache.Lucene.Index.DirectoryReader r = w.GetReader();
        NumericDocValues values = DocValues.GetNumeric(GetOnlyLeafReader(r), "field");
        AssertEquals(0, values.NextDoc());
        AssertEquals(17, values.LongValue());
        r.Dispose();
        w.Dispose();
        d.Dispose();
    }

    // LUCENE-3870
    public virtual void TestLengthPrefixAcrossTwoPages()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        byte[] bytes = new byte[32764];
        BytesRef b = new BytesRef();
        b.bytes = bytes;
        b.length = bytes.Length;
        doc.Add(new SortedDocValuesField("field", b));
        w.AddDocument(doc);
        bytes[0] = 1;
        w.AddDocument(doc);
        w.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        SortedDocValues s = DocValues.GetSorted(GetOnlyLeafReader(r), "field");
        AssertEquals(0, s.NextDoc());
        BytesRef bytes1 = s.LookupOrd(s.OrdValue());
        AssertEquals(bytes.Length, bytes1.length);
        bytes[0] = 0;
        AssertEquals(b, bytes1);
        AssertEquals(1, s.NextDoc());
        bytes1 = s.LookupOrd(s.OrdValue());
        AssertEquals(bytes.Length, bytes1.length);
        bytes[0] = 1;
        AssertEquals(b, bytes1);
        r.Dispose();
        w.Dispose();
        d.Dispose();
    }

    public virtual void TestDocValuesUnstored()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwconfig);
        for (int i = 0; i < 50; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("dv", i));
            doc.Add(new TextField("docId", "" + i, Field.Store.YES));
            writer.AddDocument(doc);
        }

        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer);
        FieldInfos fi = FieldInfos.GetMergedFieldInfos(r);
        FieldInfo dvInfo = fi.FieldInfo("dv");
        AssertTrue(dvInfo.GetDocValuesType() != DocValuesType.NONE);
        NumericDocValues dv = MultiDocValues.GetNumericValues(r, "dv");
        StoredFields storedFields = r.StoredFields();
        for (int i = 0; i < 50; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(i, dv.LongValue());
            Org.Apache.Lucene.Document.Document d = storedFields.Document(i);
            // cannot use d.get("dv") due to another bug!
            AssertNull(d.GetField("dv"));
            AssertEquals(Convert.ToString(i), d["docId"]);
        }

        r.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    // Same field in one document as different types:
    public virtual void TestMixedTypesSameDocument()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        doc.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        IndexReader ir = DirectoryReader.Open(w);
        AssertEquals(1, ir.NumDocs());
        ir.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // Two documents with same field as different types:
    public virtual void TestMixedTypesDifferentDocuments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc2);
        }));
        IndexReader ir = DirectoryReader.Open(w);
        AssertEquals(1, ir.NumDocs());
        ir.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestAddSortedTwice()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!1
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NewLogMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo!")));
        iwriter.AddDocument(doc);
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("bar!")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            iwriter.AddDocument(doc);
        }));
        IndexReader ir = DirectoryReader.Open(iwriter);
        AssertEquals(1, ir.NumDocs());
        ir.Dispose();
        iwriter.Dispose();
        directory.Dispose();
    }

    public virtual void TestAddBinaryTwice()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!1
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NewLogMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("dv", NewBytesRef("foo!")));
        iwriter.AddDocument(doc);
        doc.Add(new BinaryDocValuesField("dv", NewBytesRef("bar!")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            iwriter.AddDocument(doc);
        }));
        IndexReader ir = DirectoryReader.Open(iwriter);
        AssertEquals(1, ir.NumDocs());
        ir.Dispose();
        iwriter.Dispose();
        directory.Dispose();
    }

    public virtual void TestAddNumericTwice()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!1
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NewLogMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 1));
        iwriter.AddDocument(doc);
        doc.Add(new NumericDocValuesField("dv", 2));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            iwriter.AddDocument(doc);
        }));
        IndexReader ir = DirectoryReader.Open(iwriter);
        AssertEquals(1, ir.NumDocs());
        ir.Dispose();
        iwriter.Dispose();
        directory.Dispose();
    }

    public virtual void TestTooLargeSortedBytes()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!1
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NewLogMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("just fine")));
        iwriter.AddDocument(doc);
        Org.Apache.Lucene.Document.Document hugeDoc = new Org.Apache.Lucene.Document.Document();
        byte[] bytes = new byte[100000];
        BytesRef b = NewBytesRef(bytes);
        Random().NextBytes(bytes);
        hugeDoc.Add(new SortedDocValuesField("dv", b));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            iwriter.AddDocument(hugeDoc);
        }));
        IndexReader ir = DirectoryReader.Open(iwriter);
        AssertEquals(1, ir.NumDocs());
        ir.Dispose();
        iwriter.Dispose();
        directory.Dispose();
    }

    public virtual void TestTooLargeTermSortedSetBytes()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!1
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NewLogMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("dv", NewBytesRef("just fine")));
        iwriter.AddDocument(doc);
        Org.Apache.Lucene.Document.Document hugeDoc = new Org.Apache.Lucene.Document.Document();
        byte[] bytes = new byte[100000];
        BytesRef b = NewBytesRef(bytes);
        Random().NextBytes(bytes);
        hugeDoc.Add(new SortedSetDocValuesField("dv", b));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            iwriter.AddDocument(hugeDoc);
        }));
        IndexReader ir = DirectoryReader.Open(iwriter);
        AssertEquals(1, ir.NumDocs());
        ir.Dispose();
        iwriter.Dispose();
        directory.Dispose();
    }

    // Two documents across segments
    public virtual void TestMixedTypesDifferentSegments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        w.Commit();
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc2);
        }));
        w.Dispose();
        dir.Dispose();
    }

    // Add inconsistent document after deleteAll
    public virtual void TestMixedTypesAfterDeleteAll()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        w.DeleteAll();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        w.AddDocument(doc);
        w.Dispose();
        dir.Dispose();
    }

    // Add inconsistent document after reopening IW w/ create
    public virtual void TestMixedTypesAfterReopenCreate()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        w.Dispose();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        doc = new Org.Apache.Lucene.Document.Document();
        w.AddDocument(doc);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMixedTypesAfterReopenAppend1()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        w.Dispose();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w2.AddDocument(doc2);
        }));
        w2.Dispose();
        dir.Dispose();
    }

    public virtual void TestMixedTypesAfterReopenAppend2()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("foo")));
        w.AddDocument(doc);
        w.Dispose();
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        doc2.Add(new StringField("foo", "bar", Field.Store.NO));
        doc2.Add(new BinaryDocValuesField("foo", NewBytesRef("foo")));
        // NOTE: this case follows a different code path inside
        // DefaultIndexingChain/FieldInfos, because the field (foo)
        // is first added without DocValues:
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w2.AddDocument(doc2);
        }));
        w2.ForceMerge(1);
        w2.Dispose();
        dir.Dispose();
    }

    public virtual void TestMixedTypesAfterReopenAppend3()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("foo")));
        w.AddDocument(doc);
        w.Dispose();
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        doc2.Add(new StringField("foo", "bar", Field.Store.NO));
        doc2.Add(new BinaryDocValuesField("foo", NewBytesRef("foo")));
        // NOTE: this case follows a different code path inside
        // DefaultIndexingChain/FieldInfos, because the field (foo)
        // is first added without DocValues:
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w2.AddDocument(doc2);
        }));
        // Also add another document so there is a segment to write here:
        w2.AddDocument(new Org.Apache.Lucene.Document.Document());
        w2.ForceMerge(1);
        w2.Dispose();
        dir.Dispose();
    }

    // Two documents with same field as different types, added
    // from separate threads:
    public virtual void TestMixedTypesDifferentThreads()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        CountDownLatch startingGun = new CountDownLatch(1);
        AtomicBoolean hitExc = new AtomicBoolean();
        ThreadWrapper[] threads = new ThreadWrapper[3];
        for (int i = 0; i < 3; i++)
        {
            Org.Apache.Lucene.Document.Field field;
            if (i == 0)
            {
                field = new SortedDocValuesField("foo", NewBytesRef("hello"));
            }
            else if (i == 1)
            {
                field = new NumericDocValuesField("foo", 0);
            }
            else
            {
                field = new BinaryDocValuesField("foo", NewBytesRef("bazz"));
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(field);
            threads[i] = new AnonymousThreadWrapper(startingGun, w, doc, hitExc);
            threads[i].Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        AssertTrue(hitExc.Get());
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                startingGun.Await();
                w.AddDocument(doc);
            }
            catch (ArgumentException iae)
            {
                // expected
                hitExc.Set(true);
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly Org.Apache.Lucene.Index.IndexWriter w;
        private readonly Org.Apache.Lucene.Document.Document doc;
        private readonly AtomicBoolean hitExc;
        public AnonymousThreadWrapper(CountDownLatch startingGun, Org.Apache.Lucene.Index.IndexWriter w, Org.Apache.Lucene.Document.Document doc, AtomicBoolean hitExc)
        {
            this.startingGun = startingGun;
            this.w = w;
            this.doc = doc;
            this.hitExc = hitExc;
        }
    }

    // Adding documents via addIndexes
    public virtual void TestMixedTypesViaAddIndexes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        // Make 2nd index w/ inconsistent field
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random())));
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        w2.AddDocument(doc);
        w2.Dispose();
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddIndexes(new Org.Apache.Lucene.Store.Directory[] { dir2 });
        }));
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir2);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            TestUtil.AddIndexesSlowly(w, r);
        }));
        r.Dispose();
        dir2.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalTypeChange()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            writer.AddDocument(doc2);
        }));
        IndexReader ir = DirectoryReader.Open(writer);
        AssertEquals(1, ir.NumDocs());
        ir.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalTypeChangeAcrossSegments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer2 = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            writer2.AddDocument(doc2);
        }));
        writer2.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeAfterCloseAndDeleteAll()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.DeleteAll();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer.AddDocument(doc);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeAfterDeleteAll()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.DeleteAll();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer.AddDocument(doc);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeAfterCommitAndDeleteAll()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Commit();
        writer.DeleteAll();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer.AddDocument(doc);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeAfterOpenCreate()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer.AddDocument(doc);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeViaAddIndexes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, conf);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer2.AddDocument(doc);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            writer2.AddIndexes(dir);
        }));
        writer2.Dispose();
        dir.Dispose();
        dir2.Dispose();
    }

    public virtual void TestTypeChangeViaAddIndexesIR()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, conf);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer2.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            TestUtil.AddIndexesSlowly(writer2, reader);
        }));
        reader.Dispose();
        writer2.Dispose();
        dir.Dispose();
        dir2.Dispose();
    }

    public virtual void TestTypeChangeViaAddIndexes2()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, conf);
        writer2.AddIndexes(dir);
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            writer2.AddDocument(doc2);
        }));
        writer2.Dispose();
        dir2.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeViaAddIndexesIR2()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, conf);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        TestUtil.AddIndexesSlowly(writer2, reader);
        reader.Dispose();
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            writer2.AddDocument(doc2);
        }));
        writer2.Dispose();
        dir2.Dispose();
        dir.Dispose();
    }

    public virtual void TestSameFieldNameForPostingAndDocValue()
    {
        // LUCENE-5192: FieldInfos.Builder neglected to update
        // globalFieldNumbers.docValuesType map if the field existed, resulting in
        // potentially adding the same field with different DV types.
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("f", "mock-value", Store.NO));
        doc.Add(new NumericDocValuesField("f", 5));
        writer.AddDocument(doc);
        writer.Commit();
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new BinaryDocValuesField("f", NewBytesRef("mock")));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            writer.AddDocument(doc2);
        }));
        writer.Rollback();
        dir.Dispose();
    }

    // LUCENE-6049
    public virtual void TestExcIndexingDocBeforeDocValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(StringField.TYPE_NOT_STORED);
        ft.SetDocValuesType(DocValuesType.SORTED);
        ft.Freeze();
        Org.Apache.Lucene.Document.Field field = new AnonymousOrgApacheLuceneDocumentField("test", new BytesRef("value"), ft);
        doc.Add(field);
        ExpectThrows(typeof(Exception), (() =>
        {
            w.AddDocument(doc);
        }));
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousTokenStream : TokenStream
    {
        public override bool IncrementToken()
        {
            throw new Exception();
        }
    }

    private sealed class AnonymousOrgApacheLuceneDocumentField : Org.Apache.Lucene.Document.Field
    {
        public override TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
        {
            return new AnonymousTokenStream();
        }
    }
}