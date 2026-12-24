using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestDocValuesIndexing : LuceneTestCase
{
    public virtual void TestAddIndexes()
    {
        Directory d1 = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d1);
        Document doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv", 1));
        w.AddDocument(doc);
        DirectoryReader r1 = w.GetReader();
        w.Dispose();
        Directory d2 = NewDirectory();
        w = new RandomIndexWriter(Random(), d2);
        doc = new Document();
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv", 2));
        w.AddDocument(doc);
        DirectoryReader r2 = w.GetReader();
        w.Dispose();
        Directory d3 = NewDirectory();
        w = new RandomIndexWriter(Random(), d3);
        w.AddIndexes(SlowCodecReaderWrapper.Wrap(GetOnlyLeafReader(r1)), SlowCodecReaderWrapper.Wrap(GetOnlyLeafReader(r2)));
        r1.Dispose();
        d1.Dispose();
        r2.Dispose();
        d2.Dispose();
        w.ForceMerge(1);
        DirectoryReader r3 = w.GetReader();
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
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        Field f = new NumericDocValuesField("field", 17);
        doc.Add(f);
        // add the doc
        w.AddDocument(doc);
        // Index doc values are single-valued so we should not
        // be able to add same field more than once:
        doc.Add(f);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        DirectoryReader r = w.GetReader();
        w.Dispose();
        NumericDocValues values = DocValues.GetNumeric(GetOnlyLeafReader(r), "field");
        AssertEquals(0, values.NextDoc());
        AssertEquals(17, values.LongValue());
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestDifferentTypedDocValuesField()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("field", 17));
        w.AddDocument(doc);
        // Index doc values are single-valued so we should not
        // be able to add same field more than once:
        doc.Add(new BinaryDocValuesField("field", NewBytesRef("blah")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        DirectoryReader r = w.GetReader();
        w.Dispose();
        NumericDocValues values = DocValues.GetNumeric(GetOnlyLeafReader(r), "field");
        AssertEquals(0, values.NextDoc());
        AssertEquals(17, values.LongValue());
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestDifferentTypedDocValuesField2()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("field", 17));
        w.AddDocument(doc);
        // Index doc values are single-valued so we should not
        // be able to add same field more than once:
        doc.Add(new SortedDocValuesField("field", NewBytesRef("hello")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        DirectoryReader r = w.GetReader();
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
        Directory d = NewDirectory();
        IndexWriter w = new IndexWriter(d, new IndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        byte[] bytes = new byte[32764];
        BytesRef b = new BytesRef();
        b.bytes = bytes;
        b.length = bytes.Length;
        doc.Add(new SortedDocValuesField("field", b));
        w.AddDocument(doc);
        bytes[0] = 1;
        w.AddDocument(doc);
        w.ForceMerge(1);
        DirectoryReader r = DirectoryReader.Open(w);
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwconfig = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        IndexWriter writer = new IndexWriter(dir, iwconfig);
        for (int i = 0; i < 50; i++)
        {
            Document doc = new Document();
            doc.Add(new NumericDocValuesField("dv", i));
            doc.Add(new TextField("docId", "" + i, Field.Store.YES));
            writer.AddDocument(doc);
        }

        DirectoryReader r = DirectoryReader.Open(writer);
        FieldInfos fi = FieldInfos.GetMergedFieldInfos(r);
        FieldInfo dvInfo = fi.FieldInfo("dv");
        AssertTrue(dvInfo.GetDocValuesType() != DocValuesType.NONE);
        NumericDocValues dv = MultiDocValues.GetNumericValues(r, "dv");
        StoredFields storedFields = r.StoredFields();
        for (int i = 0; i < 50; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(i, dv.LongValue());
            Document d = storedFields.Document(i);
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
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        w.AddDocument(new Document());
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        doc.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        Document doc2 = new Document();
        doc2.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!1
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NewLogMergePolicy());
        IndexWriter iwriter = new IndexWriter(directory, iwc);
        Document doc = new Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo!")));
        iwriter.AddDocument(doc);
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("bar!")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!1
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NewLogMergePolicy());
        IndexWriter iwriter = new IndexWriter(directory, iwc);
        Document doc = new Document();
        doc.Add(new BinaryDocValuesField("dv", NewBytesRef("foo!")));
        iwriter.AddDocument(doc);
        doc.Add(new BinaryDocValuesField("dv", NewBytesRef("bar!")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!1
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NewLogMergePolicy());
        IndexWriter iwriter = new IndexWriter(directory, iwc);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("dv", 1));
        iwriter.AddDocument(doc);
        doc.Add(new NumericDocValuesField("dv", 2));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!1
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NewLogMergePolicy());
        IndexWriter iwriter = new IndexWriter(directory, iwc);
        Document doc = new Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("just fine")));
        iwriter.AddDocument(doc);
        Document hugeDoc = new Document();
        byte[] bytes = new byte[100000];
        BytesRef b = NewBytesRef(bytes);
        Random().NextBytes(bytes);
        hugeDoc.Add(new SortedDocValuesField("dv", b));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!1
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NewLogMergePolicy());
        IndexWriter iwriter = new IndexWriter(directory, iwc);
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("dv", NewBytesRef("just fine")));
        iwriter.AddDocument(doc);
        Document hugeDoc = new Document();
        byte[] bytes = new byte[100000];
        BytesRef b = NewBytesRef(bytes);
        Random().NextBytes(bytes);
        hugeDoc.Add(new SortedSetDocValuesField("dv", b));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        w.Commit();
        Document doc2 = new Document();
        doc2.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc2);
        }));
        w.Dispose();
        dir.Dispose();
    }

    // Add inconsistent document after deleteAll
    public virtual void TestMixedTypesAfterDeleteAll()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        w.DeleteAll();
        doc = new Document();
        doc.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        w.AddDocument(doc);
        w.Dispose();
        dir.Dispose();
    }

    // Add inconsistent document after reopening IW w/ create
    public virtual void TestMixedTypesAfterReopenCreate()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        w.Dispose();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
        w = new IndexWriter(dir, iwc);
        doc = new Document();
        w.AddDocument(doc);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMixedTypesAfterReopenAppend1()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        w.Dispose();
        IndexWriter w2 = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc2 = new Document();
        doc2.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w2.AddDocument(doc2);
        }));
        w2.Dispose();
        dir.Dispose();
    }

    public virtual void TestMixedTypesAfterReopenAppend2()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("foo")));
        w.AddDocument(doc);
        w.Dispose();
        Document doc2 = new Document();
        IndexWriter w2 = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        doc2.Add(new StringField("foo", "bar", Field.Store.NO));
        doc2.Add(new BinaryDocValuesField("foo", NewBytesRef("foo")));
        // NOTE: this case follows a different code path inside
        // DefaultIndexingChain/FieldInfos, because the field (foo)
        // is first added without DocValues:
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w2.AddDocument(doc2);
        }));
        w2.ForceMerge(1);
        w2.Dispose();
        dir.Dispose();
    }

    public virtual void TestMixedTypesAfterReopenAppend3()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("foo")));
        w.AddDocument(doc);
        w.Dispose();
        Document doc2 = new Document();
        IndexWriter w2 = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        doc2.Add(new StringField("foo", "bar", Field.Store.NO));
        doc2.Add(new BinaryDocValuesField("foo", NewBytesRef("foo")));
        // NOTE: this case follows a different code path inside
        // DefaultIndexingChain/FieldInfos, because the field (foo)
        // is first added without DocValues:
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w2.AddDocument(doc2);
        }));
        // Also add another document so there is a segment to write here:
        w2.AddDocument(new Document());
        w2.ForceMerge(1);
        w2.Dispose();
        dir.Dispose();
    }

    // Two documents with same field as different types, added
    // from separate threads:
    public virtual void TestMixedTypesDifferentThreads()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        CountDownLatch startingGun = new CountDownLatch(1);
        AtomicBoolean hitExc = new AtomicBoolean();
        ThreadWrapper[] threads = new ThreadWrapper[3];
        for (int i = 0; i < 3; i++)
        {
            Field field;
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

            Document doc = new Document();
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
        public override void Run()
        {
            try
            {
                startingGun.Await();
                w.AddDocument(doc);
            }
            catch (ArgumentException _)
            {
                // expected
                hitExc.Set(true);
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly IndexWriter w;
        private readonly Document doc;
        private readonly AtomicBoolean hitExc;
        public AnonymousThreadWrapper(CountDownLatch startingGun, IndexWriter w, Document doc, AtomicBoolean hitExc)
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
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("foo", 0));
        w.AddDocument(doc);
        // Make 2nd index w/ inconsistent field
        Directory dir2 = NewDirectory();
        IndexWriter w2 = new IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random())));
        doc = new Document();
        doc.Add(new SortedDocValuesField("foo", NewBytesRef("hello")));
        w2.AddDocument(doc);
        w2.Dispose();
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w.AddIndexes(new Directory[] { dir2 });
        }));
        DirectoryReader r = DirectoryReader.Open(dir2);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, conf);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        Document doc2 = new Document();
        doc2.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, conf);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer2 = new IndexWriter(dir, conf);
        Document doc2 = new Document();
        doc2.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            writer2.AddDocument(doc2);
        }));
        writer2.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeAfterCloseAndDeleteAll()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, conf);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        writer = new IndexWriter(dir, conf);
        writer.DeleteAll();
        doc = new Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer.AddDocument(doc);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeAfterDeleteAll()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, conf);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.DeleteAll();
        doc = new Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer.AddDocument(doc);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeAfterCommitAndDeleteAll()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, conf);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Commit();
        writer.DeleteAll();
        doc = new Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer.AddDocument(doc);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeAfterOpenCreate()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, conf);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
        writer = new IndexWriter(dir, conf);
        doc = new Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer.AddDocument(doc);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeViaAddIndexes()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, conf);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        Directory dir2 = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer2 = new IndexWriter(dir2, conf);
        doc = new Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer2.AddDocument(doc);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            writer2.AddIndexes(dir);
        }));
        writer2.Dispose();
        dir.Dispose();
        dir2.Dispose();
    }

    public virtual void TestTypeChangeViaAddIndexesIR()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, conf);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        Directory dir2 = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer2 = new IndexWriter(dir2, conf);
        doc = new Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        writer2.AddDocument(doc);
        DirectoryReader reader = DirectoryReader.Open(dir);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, conf);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        Directory dir2 = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer2 = new IndexWriter(dir2, conf);
        writer2.AddIndexes(dir);
        Document doc2 = new Document();
        doc2.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            writer2.AddDocument(doc2);
        }));
        writer2.Dispose();
        dir2.Dispose();
        dir.Dispose();
    }

    public virtual void TestTypeChangeViaAddIndexesIR2()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, conf);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("dv", 0L));
        writer.AddDocument(doc);
        writer.Dispose();
        Directory dir2 = NewDirectory();
        conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer2 = new IndexWriter(dir2, conf);
        DirectoryReader reader = DirectoryReader.Open(dir);
        TestUtil.AddIndexesSlowly(writer2, reader);
        reader.Dispose();
        Document doc2 = new Document();
        doc2.Add(new SortedDocValuesField("dv", NewBytesRef("foo")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dir, conf);
        Document doc = new Document();
        doc.Add(new StringField("f", "mock-value", Field.Store.NO));
        doc.Add(new NumericDocValuesField("f", 5));
        writer.AddDocument(doc);
        writer.Commit();
        Document doc2 = new Document();
        doc2.Add(new BinaryDocValuesField("f", NewBytesRef("mock")));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            writer.AddDocument(doc2);
        }));
        writer.Rollback();
        dir.Dispose();
    }

    // LUCENE-6049
    public virtual void TestExcIndexingDocBeforeDocValues()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter w = new IndexWriter(dir, iwc);
        Document doc = new Document();
        FieldType ft = new FieldType(StringField.TYPE_NOT_STORED);
        ft.SetDocValuesType(DocValuesType.SORTED);
        ft.Freeze();
        Field field = new AnonymousLuceneDocumentField("test", new BytesRef("value"), ft);
        doc.Add(field);
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            w.AddDocument(doc);
        }));
        w.AddDocument(new Document());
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

    private sealed class AnonymousLuceneDocumentField : Field
    {
        public AnonymousLuceneDocumentField(string name, BytesRef bytes, IndexableFieldType type) : base(name, bytes, type)
        {
        }

        public override TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
        {
            return new AnonymousTokenStream();
        }
    }
}
