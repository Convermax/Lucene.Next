using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Simpletext;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
using static Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper;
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

namespace Org.Apache.Lucene.Tests.Index;
public abstract class BaseStoredFieldsFormatTestCase : BaseIndexFileFormatTestCase
{
    protected override void AddRandomFields(Org.Apache.Lucene.Document.Document d)
    {
        int numValues = Random().NextInt(3);
        for (int i = 0; i < numValues; ++i)
        {
            d.Add(new StoredField("f", TestUtil.RandomSimpleString(Random(), 100)));
        }
    }

    public virtual void TestRandomStoredFields()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Random rand = Random();
        RandomIndexWriter w = new RandomIndexWriter(rand, dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(TestUtil.NextInt(rand, 5, 20)));
        // w.w.setNoCFSRatio(0.0);
        int docCount = AtLeast(200);
        int fieldCount = TestUtil.NextInt(rand, 1, 5);
        IList<int> fieldIDs = new List();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetTokenized(false);
        Org.Apache.Lucene.Document.Field idField = NewField("id", "", customType);
        for (int i = 0; i < fieldCount; i++)
        {
            fieldIDs.Add(i);
        }

        Dictionary<string, Org.Apache.Lucene.Document.Document> docs = new Dictionary();
        if (VERBOSE)
        {
            System.@out.Println("TEST: build index docCount=" + docCount);
        }

        FieldType customType2 = new FieldType();
        customType2.SetStored(true);
        for (int i = 0; i < docCount; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(idField);
            string id = "" + i;
            idField.SetStringValue(id);
            docs.Put(id, doc);
            if (VERBOSE)
            {
                System.@out.Println("TEST: add doc id=" + id);
            }

            foreach (int field in fieldIDs)
            {
                if (rand.NextInt(4) != 3)
                {
                    string s = TestUtil.RandomUnicodeString(rand, 1000);
                    doc.Add(NewField("f" + field, s, customType2));
                }
            }

            w.AddDocument(doc);
            if (rand.NextInt(50) == 17)
            {
                // mixup binding of field name -> Number every so often
                Collections.Shuffle(fieldIDs, Random());
            }

            if (rand.NextInt(5) == 3 && i > 0)
            {
                string delID = "" + rand.NextInt(i);
                if (VERBOSE)
                {
                    System.@out.Println("TEST: delete doc id=" + delID);
                }

                w.DeleteDocuments(new Term("id", delID));
                docs.Remove(delID);
            }
        }

        if (VERBOSE)
        {
            System.@out.Println("TEST: " + docs.Count + " docs in index; now load fields");
        }

        if (docs.Count > 0)
        {
            string[] idsList = docs.KeySet().ToArray(new string[0]);
            for (int x = 0; x < 2; x++)
            {
                Org.Apache.Lucene.Index.DirectoryReader r = MaybeWrapWithMergingReader(w.GetReader());
                IndexSearcher s = NewSearcher(r);
                StoredFields storedFields = r.StoredFields();
                if (VERBOSE)
                {
                    System.@out.Println("TEST: cycle x=" + x + " r=" + r);
                }

                int num = AtLeast(100);
                for (int iter = 0; iter < num; iter++)
                {
                    string testID = idsList[rand.NextInt(idsList.Length)];
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: test id=" + testID);
                    }

                    TopDocs hits = s.Search(new TermQuery(new Term("id", testID)), 1);
                    AssertEquals(1, hits.totalHits.Value());
                    Org.Apache.Lucene.Document.Document doc = storedFields.Document(hits.scoreDocs[0].doc);
                    Org.Apache.Lucene.Document.Document docExp = docs[testID];
                    for (int i = 0; i < fieldCount; i++)
                    {
                        AssertEquals("doc " + testID + ", field f" + fieldCount + " is wrong", docExp["f" + i], doc["f" + i]);
                    }
                }

                r.Dispose();
                w.ForceMerge(1);
            }
        }

        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-1727: make sure doc fields are stored in order
    public virtual void TestStoredFieldsOrder()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType();
        customType.SetStored(true);
        doc.Add(NewField("zzz", "a b c", customType));
        doc.Add(NewField("aaa", "a b c", customType));
        doc.Add(NewField("zzz", "1 2 3", customType));
        w.AddDocument(doc);
        IndexReader r = MaybeWrapWithMergingReader(DirectoryReader.Open(w));
        StoredFields storedFields = r.StoredFields();
        Org.Apache.Lucene.Document.Document doc2 = storedFields.Document(0);
        IEnumerator<IndexableField> it = doc2.GetFields().GetEnumerator();
        AssertTrue(it.HasNext());
        Org.Apache.Lucene.Document.Field f = (Org.Apache.Lucene.Document.Field)(it.Next());
        AssertEquals(f.Name(), "zzz");
        AssertEquals(f.StringValue(), "a b c");
        AssertTrue(it.HasNext());
        f = (Org.Apache.Lucene.Document.Field)(it.Next());
        AssertEquals(f.Name(), "aaa");
        AssertEquals(f.StringValue(), "a b c");
        AssertTrue(it.HasNext());
        f = (Org.Apache.Lucene.Document.Field)(it.Next());
        AssertEquals(f.Name(), "zzz");
        AssertEquals(f.StringValue(), "1 2 3");
        AssertFalse(it.HasNext());
        r.Dispose();
        w.Dispose();
        d.Dispose();
    }

    // LUCENE-1219
    public virtual void TestBinaryFieldOffsetLength()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        byte[] b = new byte[50];
        for (int i = 0; i < 50; i++)
            b[i] = (byte)((i + 77));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field f = new StoredField("binary", b, 10, 17);
        byte[] bx = f.BinaryValue().bytes;
        AssertTrue(bx != null);
        AssertEquals(50, bx.Length);
        AssertEquals(10, f.BinaryValue().offset);
        AssertEquals(17, f.BinaryValue().length);
        doc.Add(f);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        StoredFields storedFields = ir.StoredFields();
        Org.Apache.Lucene.Document.Document doc2 = storedFields.Document(0);
        IndexableField f2 = doc2.GetField("binary");
        b = f2.BinaryValue().bytes;
        AssertTrue(b != null);
        AssertEquals(17, b.Length, 17);
        AssertEquals(87, b[0]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(500);
        Number[] answers = new Number[numDocs];
        Type[] typeAnswers = new Type[numDocs];
        for (int id = 0; id < numDocs; id++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            Org.Apache.Lucene.Document.Field nf;
            Number answer;
            Type typeAnswer;
            if (Random().NextBoolean())
            {
                // float/double
                if (Random().NextBoolean())
                {
                    float f = Random().NextFloat();
                    answer = Float.ValueOf(f);
                    nf = new StoredField("nf", f);
                    typeAnswer = typeof(float);
                }
                else
                {
                    double d = Random().NextDouble();
                    answer = Double.ValueOf(d);
                    nf = new StoredField("nf", d);
                    typeAnswer = typeof(double);
                }
            }
            else
            {
                // int/long
                if (Random().NextBoolean())
                {
                    int i = Random().NextInt();
                    answer = Integer.ValueOf(i);
                    nf = new StoredField("nf", i);
                    typeAnswer = typeof(int);
                }
                else
                {
                    long l = Random().NextLong();
                    answer = Long.ValueOf(l);
                    nf = new StoredField("nf", l);
                    typeAnswer = typeof(long);
                }
            }

            doc.Add(nf);
            answers[id] = answer;
            typeAnswers[id] = typeAnswer;
            doc.Add(new StoredField("id", id));
            doc.Add(new IntPoint("id", id));
            doc.Add(new NumericDocValuesField("id", id));
            w.AddDocument(doc);
        }

        Org.Apache.Lucene.Index.DirectoryReader r = MaybeWrapWithMergingReader(w.GetReader());
        w.Dispose();
        AssertEquals(numDocs, r.NumDocs());
        foreach (LeafReaderContext ctx in r.Leaves())
        {
            LeafReader sub = ctx.Reader();
            NumericDocValues ids = DocValues.GetNumeric(sub, "id");
            StoredFields storedFields = sub.StoredFields();
            for (int docID = 0; docID < sub.NumDocs(); docID++)
            {
                Org.Apache.Lucene.Document.Document doc = storedFields.Document(docID);
                Org.Apache.Lucene.Document.Field f = (Org.Apache.Lucene.Document.Field)(doc.GetField("nf"));
                AssertTrue("got f=" + f, f is StoredField);
                AssertEquals(docID, ids.NextDoc());
                AssertEquals(answers[(int)(ids.LongValue())], f.NumericValue());
                AssertEquals(typeAnswers[(int)(ids.LongValue())], f.NumericValue().GetType());
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestIndexedBit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType onlyStored = new FieldType();
        onlyStored.SetStored(true);
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value", onlyStored));
        doc.Add(new StringField("field2", "value", Field.Store.YES));
        w.AddDocument(doc);
        IndexReader r = MaybeWrapWithMergingReader(w.GetReader());
        StoredFields storedFields = r.StoredFields();
        w.Dispose();
        AssertEquals(IndexOptions.NONE, storedFields.Document(0).GetField("field").FieldType().IndexOptions());
        AssertNotNull(storedFields.Document(0).GetField("field2").FieldType().IndexOptions());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestReadSkip()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwConf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwConf.SetMaxBufferedDocs(RandomNumbers.RandomIntBetween(Random(), 2, 30));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConf);
        FieldType ft = new FieldType();
        ft.SetStored(true);
        ft.Freeze();
        string @string = TestUtil.RandomSimpleString(Random(), 50);
        byte[] bytes = @string.GetBytes(StandardCharsets.UTF_8);
        long l = Random().NextBoolean() ? Random().NextInt(42) : Random().NextLong();
        int i = Random().NextBoolean() ? Random().NextInt(42) : Random().NextInt();
        float f = Random().NextFloat();
        double d = Random().NextDouble();
        IList<Org.Apache.Lucene.Document.Field> fields = DummyArrays.AsList(new Org.Apache.Lucene.Document.Field("bytes", bytes, ft), new Org.Apache.Lucene.Document.Field("string", @string, ft), new StoredField("long", l), new StoredField("int", i), new StoredField("float", f), new StoredField("double", d));
        for (int k = 0; k < 100; ++k)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            foreach (Org.Apache.Lucene.Document.Field fld in fields)
            {
                doc.Add(fld);
            }

            iw.w.AddDocument(doc);
        }

        iw.Commit();
        Org.Apache.Lucene.Index.DirectoryReader reader = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
        StoredFields storedFields = reader.StoredFields();
        int docID = Random().NextInt(100);
        foreach (Org.Apache.Lucene.Document.Field fld in fields)
        {
            string fldName = fld.Name();
            Org.Apache.Lucene.Document.Document sDoc = storedFields.Document(docID, Collections.Singleton(fldName));
            IndexableField sField = sDoc.GetField(fldName);
            if (typeof(Org.Apache.Lucene.Document.Field).Equals(fld.GetType()))
            {
                AssertEquals(fld.BinaryValue(), sField.BinaryValue());
                AssertEquals(fld.StringValue(), sField.StringValue());
            }
            else
            {
                AssertEquals(fld.NumericValue(), sField.NumericValue());
            }
        }

        reader.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwConf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwConf.SetMaxBufferedDocs(RandomNumbers.RandomIntBetween(Random(), 2, 30));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConf);
        // make sure that the fact that documents might be empty is not a problem
        Org.Apache.Lucene.Document.Document emptyDoc = new Org.Apache.Lucene.Document.Document();
        int numDocs = Random().NextBoolean() ? 1 : AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            iw.AddDocument(emptyDoc);
        }

        iw.Commit();
        Org.Apache.Lucene.Index.DirectoryReader rd = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
        StoredFields storedFields = rd.StoredFields();
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = storedFields.Document(i);
            AssertNotNull(doc);
            AssertTrue(doc.GetFields().IsEmpty());
        }

        rd.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestConcurrentReads()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwConf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwConf.SetMaxBufferedDocs(RandomNumbers.RandomIntBetween(Random(), 2, 30));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConf);
        // make sure the readers are properly cloned
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = new StringField("fld", "", Store.YES);
        doc.Add(field);
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            field.SetStringValue("" + i);
            iw.AddDocument(doc);
        }

        iw.Commit();
        Org.Apache.Lucene.Index.DirectoryReader rd = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
        IndexSearcher searcher = new IndexSearcher(rd);
        int concurrentReads = AtLeast(5);
        int readsPerThread = AtLeast(50);
        IList<ThreadWrapper> readThreads = new List();
        AtomicReference<Exception> ex = new AtomicReference();
        for (int i = 0; i < concurrentReads; ++i)
        {
            readThreads.Add(new AnonymousThreadWrapper());
        }

        foreach (ThreadWrapper thread in readThreads)
        {
            thread.Start();
        }

        foreach (ThreadWrapper thread in readThreads)
        {
            thread.Join();
        }

        rd.Dispose();
        if (ex.Get() != null)
        {
            throw ex.Get();
        }

        iw.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        internal readonly int[] queries;
        AnonymousThreadWrapper()
        {
            queries = new int[readsPerThread];
            for (int i = 0; i < queries.Length; ++i)
            {
                queries[i] = Random().NextInt(numDocs);
            }
        }

        public void Run()
        {
            foreach (int q in queries)
            {
                Query query = new TermQuery(new Term("fld", "" + q));
                try
                {
                    StoredFields storedFields = rd.StoredFields();
                    TopDocs topDocs = searcher.Search(query, 1);
                    if (topDocs.totalHits.Value() != 1)
                    {
                        throw new InvalidOperationException("Expected 1 hit, got " + topDocs.totalHits.Value());
                    }

                    Org.Apache.Lucene.Document.Document sdoc = storedFields.Document(topDocs.scoreDocs[0].doc);
                    if (sdoc == null || sdoc["fld"] == null)
                    {
                        throw new InvalidOperationException("Could not find document " + q);
                    }

                    if (!Convert.ToString(q).Equals(sdoc["fld"]))
                    {
                        throw new InvalidOperationException("Expected " + q + ", but got " + sdoc["fld"]);
                    }
                }
                catch (Exception e)
                {
                    ex.CompareAndSet(null, e);
                }
            }
        }
    }

    private byte[] RandomByteArray(int length, int max)
    {
        byte[] result = new byte[length];
        for (int i = 0; i < length; ++i)
        {
            result[i] = (byte)(Random().NextInt(max));
        }

        return result;
    }

    public virtual void TestWriteReadMerge()
    {
        // get another codec, other than the default: so we are merging segments across different codecs
        Codec otherCodec;
        if ("SimpleText".Equals(Codec.GetDefault().GetName()))
        {
            otherCodec = TestUtil.GetDefaultCodec();
        }
        else
        {
            otherCodec = new SimpleTextCodec();
        }

        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwConf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwConf.SetMaxBufferedDocs(RandomNumbers.RandomIntBetween(Random(), 2, 30));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConf);
        int docCount = AtLeast(200);
        byte[][][] data = new byte[docCount][][];
        for (int i = 0; i < docCount; ++i)
        {
            int fieldCount = Rarely() ? RandomNumbers.RandomIntBetween(Random(), 1, 500) : RandomNumbers.RandomIntBetween(Random(), 1, 5);
            data[i] = new byte[fieldCount][];
            for (int j = 0; j < fieldCount; ++j)
            {
                int length = Rarely() ? Random().NextInt(1000) : Random().NextInt(10);
                int max = Rarely() ? 256 : 2;
                data[i][j] = RandomByteArray(length, max);
            }
        }

        FieldType type = new FieldType(StringField.TYPE_STORED);
        type.SetIndexOptions(IndexOptions.NONE);
        type.Freeze();
        IntPoint id = new IntPoint("id", 0);
        StoredField idStored = new StoredField("id", 0);
        for (int i = 0; i < data.Length; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(id);
            doc.Add(idStored);
            id.SetIntValue(i);
            idStored.SetIntValue(i);
            for (int j = 0; j < data[i].Length; ++j)
            {
                Org.Apache.Lucene.Document.Field f = new Org.Apache.Lucene.Document.Field("bytes" + j, data[i][j], type);
                doc.Add(f);
            }

            iw.w.AddDocument(doc);
            if (Random().NextBoolean() && (i % (data.Length / 10) == 0))
            {
                iw.w.Dispose();
                Org.Apache.Lucene.Index.IndexWriterConfig iwConfNew = NewIndexWriterConfig(new MockAnalyzer(Random()));
                // test merging against a non-compressing codec
                if (iwConf.GetCodec() == otherCodec)
                {
                    iwConfNew.SetCodec(Codec.GetDefault());
                }
                else
                {
                    iwConfNew.SetCodec(otherCodec);
                }

                iwConf = iwConfNew;
                iw = new RandomIndexWriter(Random(), dir, iwConf);
            }
        }

        for (int i = 0; i < 10; ++i)
        {
            int min = Random().NextInt(data.Length);
            int max = min + Random().NextInt(20);
            iw.DeleteDocuments(IntPoint.NewRangeQuery("id", min, max - 1));
        }

        // force merges with deletions
        iw.ForceMerge(2);
        iw.Commit();
        Org.Apache.Lucene.Index.DirectoryReader ir = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
        StoredFields storedFields = ir.StoredFields();
        AssertTrue(ir.NumDocs() > 0);
        int numDocs = 0;
        for (int i = 0; i < ir.MaxDoc(); ++i)
        {
            Org.Apache.Lucene.Document.Document doc = storedFields.Document(i);
            if (doc == null)
            {
                continue;
            }

            ++numDocs;
            int docId = doc.GetField("id").NumericValue().IntValue();
            AssertEquals(data[docId].Length + 1, doc.GetFields().Count);
            for (int j = 0; j < data[docId].Length; ++j)
            {
                byte[] arr = data[docId][j];
                BytesRef arr2Ref = doc.GetBinaryValue("bytes" + j);
                byte[] arr2 = BytesRef.DeepCopyOf(arr2Ref).bytes;
                AssertArrayEquals(arr, arr2);
            }
        }

        AssertTrue(ir.NumDocs() <= numDocs);
        ir.Dispose();
        iw.DeleteAll();
        iw.Commit();
        iw.ForceMerge(1);
        iw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// A dummy filter reader that reverse the order of documents in stored fields.
    /// </summary>
    private class DummyFilterLeafReader : FilterLeafReader
    {
        public DummyFilterLeafReader(LeafReader @in) : base(@in)
        {
        }

        public override StoredFields StoredFields()
        {
            StoredFields orig = @in.StoredFields();
            return new AnonymousStoredFields(this, orig);
        }

        private sealed class AnonymousStoredFields : StoredFields
        {
            public override void Document(int docID, StoredFieldVisitor visitor)
            {
                orig.Document(this.pclass.pclass.MaxDoc() - 1 - docID, visitor);
            }

            private readonly DummyFilterLeafReader pclass;
            private readonly StoredFields orig;
            public AnonymousStoredFields(DummyFilterLeafReader pclass, StoredFields orig)
            {
                this.pclass = pclass;
                this.orig = orig;
            }
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return null;
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }

        private readonly BaseStoredFieldsFormatTestCase pclass;
    }

    private class DummyFilterDirectoryReader : FilterDirectoryReader
    {
        public DummyFilterDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper())
        {
        }

        private sealed class AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper : Org.Apache.Lucene.Index.FilterDirectoryReader.SubReaderWrapper
        {
            public override LeafReader Wrap(LeafReader reader)
            {
                return new DummyFilterLeafReader(reader);
            }
        }

        protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
        {
            return new DummyFilterDirectoryReader(@in);
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }

    public virtual void TestMergeFilterReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(200);
        string[] stringValues = new string[10];
        for (int i = 0; i < stringValues.Length; ++i)
        {
            stringValues[i] = RandomStrings.RandomRealisticUnicodeOfLength(Random(), 10);
        }

        Org.Apache.Lucene.Document.Document[] docs = new Org.Apache.Lucene.Document.Document[numDocs];
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("to_delete", Random().NextBoolean() ? "yes" : "no", Store.NO));
            doc.Add(new StoredField("id", i));
            doc.Add(new StoredField("i", Random().NextInt(50)));
            doc.Add(new StoredField("l", Random().NextLong()));
            doc.Add(new StoredField("d", Random().NextDouble()));
            doc.Add(new StoredField("f", Random().NextFloat()));
            doc.Add(new StoredField("s", RandomPicks.RandomFrom(Random(), stringValues)));
            doc.Add(new StoredField("b", new BytesRef(RandomPicks.RandomFrom(Random(), stringValues))));
            docs[i] = doc;
            w.AddDocument(doc);
        }

        if (Random().NextBoolean())
        {
            w.DeleteDocuments(new Term("to_delete", "yes"));
        }

        w.Commit();
        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = new DummyFilterDirectoryReader(MaybeWrapWithMergingReader(DirectoryReader.Open(dir)));
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        w = new RandomIndexWriter(Random(), dir2);
        TestUtil.AddIndexesSlowly(w.w, reader);
        reader.Dispose();
        dir.Dispose();
        reader = MaybeWrapWithMergingReader(w.GetReader());
        StoredFields storedFields = reader.StoredFields();
        for (int i = 0; i < reader.MaxDoc(); ++i)
        {
            Org.Apache.Lucene.Document.Document doc = storedFields.Document(i);
            int id = doc.GetField("id").NumericValue().IntValue();
            Org.Apache.Lucene.Document.Document expected = docs[id];
            AssertEquals(expected["s"], doc["s"]);
            AssertEquals(expected.GetField("i").NumericValue(), doc.GetField("i").NumericValue());
            AssertEquals(expected.GetField("l").NumericValue(), doc.GetField("l").NumericValue());
            AssertEquals(expected.GetField("d").NumericValue(), doc.GetField("d").NumericValue());
            AssertEquals(expected.GetField("f").NumericValue(), doc.GetField("f").NumericValue());
            AssertEquals(expected.GetField("b").BinaryValue(), doc.GetField("b").BinaryValue());
        }

        reader.Dispose();
        w.Dispose();
        TestUtil.CheckIndex(dir2);
        dir2.Dispose();
    }

    public virtual void TestBigDocuments()
    {
        // "big" as "much bigger than the chunk size"
        // for this test we force an FS dir
        // we can't just use newFSDirectory, because this test doesn't really index anything.
        // so if we get NRTCachingDir+SimpleText, we make massive stored fields and OOM (LUCENE-4484)
        Org.Apache.Lucene.Store.Directory dir = new MockDirectoryWrapper(Random(), new MMapDirectory(CreateTempDir("testBigDocuments")));
        Org.Apache.Lucene.Index.IndexWriterConfig iwConf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwConf.SetMaxBufferedDocs(RandomNumbers.RandomIntBetween(Random(), 2, 30));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConf);
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(Throttling.NEVER);
        }

        // emptyDoc
        Org.Apache.Lucene.Document.Document emptyDoc = new Org.Apache.Lucene.Document.Document();
        // lot of small fields
        Org.Apache.Lucene.Document.Document bigDoc1 = new Org.Apache.Lucene.Document.Document();
        // 1 very big field
        Org.Apache.Lucene.Document.Document bigDoc2 = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field idField = new StringField("id", "", Store.NO);
        emptyDoc.Add(idField);
        bigDoc1.Add(idField);
        bigDoc2.Add(idField);
        FieldType onlyStored = new FieldType(StringField.TYPE_STORED);
        onlyStored.SetIndexOptions(IndexOptions.NONE);
        Org.Apache.Lucene.Document.Field smallField = new Org.Apache.Lucene.Document.Field("fld", RandomByteArray(Random().NextInt(10), 256), onlyStored);
        int numFields = RandomNumbers.RandomIntBetween(Random(), 500000, 1000000);
        for (int i = 0; i < numFields; ++i)
        {
            bigDoc1.Add(smallField);
        }

        Org.Apache.Lucene.Document.Field bigField = new Org.Apache.Lucene.Document.Field("fld", RandomByteArray(RandomNumbers.RandomIntBetween(Random(), 1000000, 5000000), 2), onlyStored);
        bigDoc2.Add(bigField);
        int numDocs = AtLeast(5);
        Org.Apache.Lucene.Document.Document[] docs = new Org.Apache.Lucene.Document.Document[numDocs];
        for (int i = 0; i < numDocs; ++i)
        {
            docs[i] = RandomPicks.RandomFrom(Random(), DummyArrays.AsList(emptyDoc, bigDoc1, bigDoc2));
        }

        for (int i = 0; i < numDocs; ++i)
        {
            idField.SetStringValue("" + i);
            iw.AddDocument(docs[i]);
            if (Random().NextInt(numDocs) == 0)
            {
                iw.Commit();
            }
        }

        iw.Commit();
        // look at what happens when big docs are merged
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader rd = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
        IndexSearcher searcher = new IndexSearcher(rd);
        StoredFields storedFields = rd.StoredFields();
        for (int i = 0; i < numDocs; ++i)
        {
            Query query = new TermQuery(new Term("id", "" + i));
            TopDocs topDocs = searcher.Search(query, 1);
            AssertEquals("" + i, 1, topDocs.totalHits.Value());
            Org.Apache.Lucene.Document.Document doc = storedFields.Document(topDocs.scoreDocs[0].doc);
            AssertNotNull(doc);
            IndexableField[] fieldValues = doc.GetFields("fld");
            AssertEquals(docs[i].GetFields("fld").Length, fieldValues.Length);
            if (fieldValues.Length > 0)
            {
                AssertEquals(docs[i].GetFields("fld")[0].BinaryValue(), fieldValues[0].BinaryValue());
            }
        }

        rd.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestBulkMergeWithDeletes()
    {
        int numDocs = AtLeast(200);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Store.YES));
            doc.Add(new StoredField("f", TestUtil.RandomSimpleString(Random())));
            w.AddDocument(doc);
        }

        int deleteCount = TestUtil.NextInt(Random(), 5, numDocs);
        for (int i = 0; i < deleteCount; ++i)
        {
            int id = Random().NextInt(numDocs);
            w.DeleteDocuments(new Term("id", Convert.ToString(id)));
        }

        w.Commit();
        w.Dispose();
        w = new RandomIndexWriter(Random(), dir);
        w.ForceMerge(TestUtil.NextInt(Random(), 1, 3));
        w.Commit();
        w.Dispose();
        TestUtil.CheckIndex(dir);
        dir.Dispose();
    }

    /// <summary>
    /// mix up field numbers, merge, and check that data is correct
    /// </summary>
    public virtual void TestMismatchedFields()
    {
        Org.Apache.Lucene.Store.Directory[] dirs = new Org.Apache.Lucene.Store.Directory[10];
        for (int i = 0; i < dirs.Length; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
            Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            for (int j = 0; j < 10; j++)
            {
                // add fields where name=value (e.g. 3=3) so we can detect if stuff gets screwed up.
                doc.Add(new StringField(Convert.ToString(j), Convert.ToString(j), Field.Store.YES));
            }

            for (int j = 0; j < 10; j++)
            {
                iw.AddDocument(doc);
            }

            Org.Apache.Lucene.Index.DirectoryReader reader = MaybeWrapWithMergingReader(DirectoryReader.Open(iw));
            // mix up fields explicitly
            if (Random().NextBoolean())
            {
                reader = new MismatchedDirectoryReader(reader, Random());
            }

            dirs[i] = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter adder = new Org.Apache.Lucene.Index.IndexWriter(dirs[i], new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            TestUtil.AddIndexesSlowly(adder, reader);
            adder.Commit();
            adder.Dispose();
            IOUtils.Dispose(reader, iw, dir);
        }

        Org.Apache.Lucene.Store.Directory everything = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(everything, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        iw.AddIndexes(dirs);
        iw.ForceMerge(1);
        LeafReader ir = GetOnlyLeafReader(DirectoryReader.Open(iw));
        StoredFields storedFields = ir.StoredFields();
        for (int i = 0; i < ir.MaxDoc(); i++)
        {
            Org.Apache.Lucene.Document.Document doc = storedFields.Document(i);
            AssertEquals(10, doc.GetFields().Count);
            for (int j = 0; j < 10; j++)
            {
                AssertEquals(Convert.ToString(j), doc[Convert.ToString(j)]);
            }
        }

        IOUtils.Dispose(iw, ir, everything);
        IOUtils.Dispose(dirs);
    }

    public virtual void TestRandomStoredFieldsWithIndexSort()
    {
        SortField[] sortFields;
        if (Random().NextBoolean())
        {
            sortFields = new SortField[]
            {
                new SortField("sort-1", SortField.Type.LONG),
                new SortField("sort-2", SortField.Type.INT)
            };
        }
        else
        {
            sortFields = new SortField[]
            {
                new SortField("sort-1", SortField.Type.LONG)
            };
        }

        IList<string> storedFields = new List();
        int numFields = TestUtil.NextInt(Random(), 1, 10);
        for (int i = 0; i < numFields; i++)
        {
            storedFields.Add("f-" + i);
        }

        FieldType storeType = new FieldType(TextField.TYPE_STORED);
        storeType.SetStored(true);
        Func<string, Org.Apache.Lucene.Document.Document> documentFactory = ((id) =>
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", id, Random().NextBoolean() ? Store.YES : Store.NO));
            if (Random().NextInt(100) <= 5)
            {
                Collections.Shuffle(storedFields, Random());
            }

            foreach (string fieldName in storedFields)
            {
                if (Random().NextBoolean())
                {
                    string s = TestUtil.RandomUnicodeString(Random(), 100);
                    doc.Add(NewField(fieldName, s, storeType));
                }
            }

            foreach (SortField sortField in sortFields)
            {
                doc.Add(new NumericDocValuesField(sortField.GetField(), TestUtil.NextInt(Random(), 0, 10000)));
            }

            return doc;
        });
        Dictionary<string, Org.Apache.Lucene.Document.Document> docs = new Dictionary();
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            string id = Convert.ToString(i);
            docs.Put(id, documentFactory.Apply(id));
        }

        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 5, 20));
        iwc.SetIndexSort(new Sort(sortFields));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        IList<string> addedIds = new List();
        Runnable verifyStoreFields = (() =>
        {
            if (addedIds.IsEmpty())
            {
                return;
            }

            try
            {
                using (Org.Apache.Lucene.Index.DirectoryReader reader = MaybeWrapWithMergingReader(iw.GetReader()))
                {
                    StoredFields actualStoredFields = reader.StoredFields();
                    IndexSearcher searcher = new IndexSearcher(reader);
                    int iters = TestUtil.NextInt(Random(), 1, 10);
                    for (int i = 0; i < iters; i++)
                    {
                        string testID = addedIds[Random().NextInt(addedIds.Count)];
                        if (VERBOSE)
                        {
                            System.@out.Println("TEST: test id=" + testID);
                        }

                        TopDocs hits = searcher.Search(new TermQuery(new Term("id", testID)), 1);
                        AssertEquals(1, hits.totalHits.Value());
                        IList<IndexableField> expectedFields = docs[testID].GetFields().Stream().Filter(((f) => f.FieldType().Stored())).ToList();
                        Org.Apache.Lucene.Document.Document actualDoc = actualStoredFields.Document(hits.scoreDocs[0].doc);
                        AssertEquals(expectedFields.Count, actualDoc.GetFields().Count);
                        foreach (IndexableField expectedField in expectedFields)
                        {
                            IndexableField[] actualFields = actualDoc.GetFields(expectedField.Name());
                            AssertEquals(1, actualFields.length);
                            AssertEquals(expectedField.StringValue(), actualFields[0].StringValue());
                        }
                    }
                }
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(e);
            }
        });
        IList<string> ids = new List(docs.KeySet());
        Collections.Shuffle(ids, Random());
        foreach (string id in ids)
        {
            if (Random().NextInt(100) < 5)
            {
                // add via foreign reader
                Org.Apache.Lucene.Index.IndexWriterConfig otherIwc = NewIndexWriterConfig();
                otherIwc.SetIndexSort(new Sort(sortFields));
                using (Org.Apache.Lucene.Store.Directory otherDir = NewDirectory())
                using (RandomIndexWriter otherIw = new RandomIndexWriter(Random(), otherDir, otherIwc))
                {
                    otherIw.AddDocument(docs[id]);
                    using (Org.Apache.Lucene.Index.DirectoryReader otherReader = otherIw.GetReader())
                    {
                        TestUtil.AddIndexesSlowly(iw.w, otherReader);
                    }
                }
            }
            else
            {
                // add normally
                iw.AddDocument(docs[id]);
            }

            addedIds.Add(id);
            if (Random().NextInt(100) < 5)
            {
                string deletingId = addedIds.Remove(Random().NextInt(addedIds.Count));
                if (Random().NextBoolean())
                {
                    iw.DeleteDocuments(new TermQuery(new Term("id", deletingId)));
                    addedIds.Remove(deletingId);
                }
                else
                {
                    Org.Apache.Lucene.Document.Document newDoc = documentFactory.Apply(deletingId);
                    docs.Put(deletingId, newDoc);
                    iw.UpdateDocument(new Term("id", deletingId), newDoc);
                }
            }

            if (Random().NextInt(100) < 5)
            {
                verifyStoreFields.Run();
            }

            if (Random().NextInt(100) < 2)
            {
                iw.ForceMerge(TestUtil.NextInt(Random(), 1, 3));
            }
        }

        verifyStoreFields.Run();
        iw.ForceMerge(TestUtil.NextInt(Random(), 1, 3));
        verifyStoreFields.Run();
        IOUtils.Dispose(iw, dir);
    }

    /// <summary>
    /// Test realistic data, which typically compresses better than random data.
    /// </summary>
    public virtual void TestLineFileDocs()
    {
        // Use an FS dir and a non-randomized IWC to not slow down indexing
        using (Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir()))
        {
            using (LineFileDocs docs = new LineFileDocs(Random()))
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig()))
            {
                int numDocs = AtLeast(10000);
                for (int i = 0; i < numDocs; ++i)
                {
                    // Only keep stored fields
                    Org.Apache.Lucene.Document.Document doc = docs.NextDoc();
                    Org.Apache.Lucene.Document.Document storedDoc = new Org.Apache.Lucene.Document.Document();
                    foreach (IndexableField field in doc.GetFields())
                    {
                        if (field.FieldType().Stored())
                        {
                            IndexableField storedField = field;
                            if (field.StringValue() != null)
                            {
                                // Disable indexing
                                storedField = new StoredField(field.Name(), field.StringValue());
                            }

                            storedDoc.Add(storedField);
                        }
                    }

                    w.AddDocument(storedDoc);
                }

                w.ForceMerge(1);
            }

            TestUtil.CheckIndex(dir);
        }
    }
}