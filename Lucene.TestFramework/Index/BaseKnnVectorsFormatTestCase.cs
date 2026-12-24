using System.Text;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Codecs.PerField;
using Lucene.Codecs.SimpleText;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Knn;
using Lucene.Store;
using Lucene.Tests.Codecs.Asserting;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Quantization;
using static Lucene.Index.VectorEncoding;
using static Lucene.Index.VectorSimilarityFunction;
using static Lucene.Search.DocIdSetIterator;
using Version = Lucene.Util.Version;

namespace Lucene.Tests.Index;

public abstract class BaseKnnVectorsFormatTestCase : BaseIndexFileFormatTestCase
{
    private VectorEncoding vectorEncoding;
    private VectorSimilarityFunction similarityFunction;
    public BaseKnnVectorsFormatTestCase()
    {
        vectorEncoding = RandomVectorEncoding();
        similarityFunction = RandomSimilarity();
    }

    protected abstract bool SupportsFloatVectorFallback();
    /// <summary>
    /// Returns the number of bits used for quantization to compute epsilon tolerance of float
    /// quantization errors in test cases. Default is 8 bits, override in subclasses if needed
    /// </summary>
    protected virtual int GetQuantizationBits()
    {
        return 8;
    }

    protected virtual Codec GetCodecForFloatVectorFallbackTest()
    {
        // Default implementation
        return GetCodec();
    }

    protected override void AddRandomFields(Lucene.Documents.Document doc)
    {
        switch (vectorEncoding)
        {
            case BYTE:
                doc.Add(new KnnByteVectorField("v2", RandomVector8(30), similarityFunction));
                break;
            case FLOAT16:
                doc.Add(new KnnFloat16VectorField("v2", RandomNormalizedFloat16Vector(30), similarityFunction));
                break;
            case FLOAT32:
                doc.Add(new KnnFloatVectorField("v2", RandomNormalizedVector(30), similarityFunction));
                break;
        }
    }

    private int GetVectorsMaxDimensions(string fieldName)
    {
        return Codec.GetDefault().KnnVectorsFormat().GetMaxDimensions(fieldName);
    }

    public virtual void TestFieldConstructor()
    {
        float[] v = new float[1];
        KnnFloatVectorField field = new KnnFloatVectorField("f", v);
        AssertEquals(1, field.FieldType().VectorDimension());
        AssertEquals(VectorSimilarityFunction.EUCLIDEAN, field.FieldType().VectorSimilarityFunction());
        AssertSame(v, field.VectorValue());
    }

    public virtual void TestFieldConstructorExceptions()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KnnFloatVectorField(null, new float[1])));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KnnFloatVectorField("f", null)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KnnFloatVectorField("f", new float[1], (VectorSimilarityFunction?)(null))));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KnnFloatVectorField("f", new float[0])));
    }

    public virtual void TestFieldSetValue()
    {
        KnnFloatVectorField field = new KnnFloatVectorField("f", new float[1]);
        float[] v1 = new float[1];
        field.SetVectorValue(v1);
        AssertSame(v1, field.VectorValue());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => field.SetVectorValue(new float[2])));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => field.SetVectorValue(null)));
    }

    // Illegal schema change tests:
    public virtual void TestIllegalDimChangeTwoDocs()
    {
        // illegal change in the same segment
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
            w.AddDocument(doc);
            Lucene.Documents.Document doc2 = new Lucene.Documents.Document();
            doc2.Add(new KnnFloatVectorField("f", new float[6], VectorSimilarityFunction.DOT_PRODUCT));
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc2)));
            string errMsg = "Inconsistency of field data structures across documents for field [f] of doc [1]." + " vector dimension: expected '4', but it has '6'.";
            AssertEquals(errMsg, expected.GetMessage());
        }

        // illegal change in a different segment
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
            w.AddDocument(doc);
            w.Commit();
            Lucene.Documents.Document doc2 = new Lucene.Documents.Document();
            doc2.Add(new KnnFloatVectorField("f", new float[6], VectorSimilarityFunction.DOT_PRODUCT));
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc2)));
            string errMsg = "cannot change field \"f\" from vector dimension=4, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT " + "to inconsistent vector dimension=6, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT";
            AssertEquals(errMsg, expected.GetMessage());
        }
    }

    public virtual void TestIllegalSimilarityFunctionChange()
    {
        // illegal change in the same segment
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
            w.AddDocument(doc);
            Lucene.Documents.Document doc2 = new Lucene.Documents.Document();
            doc2.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.EUCLIDEAN));
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc2)));
            string errMsg = "Inconsistency of field data structures across documents for field [f] of doc [1]." + " vector similarity function: expected 'DOT_PRODUCT', but it has 'EUCLIDEAN'.";
            AssertEquals(errMsg, expected.GetMessage());
        }

        // illegal change a different segment
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
            w.AddDocument(doc);
            w.Commit();
            Lucene.Documents.Document doc2 = new Lucene.Documents.Document();
            doc2.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.EUCLIDEAN));
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc2)));
            string errMsg = "cannot change field \"f\" from vector dimension=4, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT " + "to inconsistent vector dimension=4, vector encoding=FLOAT32, vector similarity function=EUCLIDEAN";
            AssertEquals(errMsg, expected.GetMessage());
        }
    }

    public virtual void TestIllegalDimChangeTwoWriters()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            using (Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc2 = new Lucene.Documents.Document();
                doc2.Add(new KnnFloatVectorField("f", new float[2], VectorSimilarityFunction.DOT_PRODUCT));
                ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w2.AddDocument(doc2)));
                AssertEquals("cannot change field \"f\" from vector dimension=4, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT " + "to inconsistent vector dimension=2, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT", expected.GetMessage());
            }
        }
    }

    public virtual void TestMergingWithDifferentKnnFields()
    {
        using (var dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            Codec codec = GetCodec();
            if (codec.KnnVectorsFormat() is PerFieldKnnVectorsFormat perFieldKnnVectorsFormat)
            {
                KnnVectorsFormat format = perFieldKnnVectorsFormat.GetKnnVectorsFormatForField("field");
                iwc.SetCodec(new AnonymousFilterCodec(codec.GetName(), codec, format));
            }

            TestMergeScheduler mergeScheduler = new TestMergeScheduler();
            iwc.SetMergeScheduler(mergeScheduler);
            iwc.SetMergePolicy(new ForceMergePolicy(iwc.GetMergePolicy()));
            using (var writer = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < 10; i++)
                {
                    var doc = new Lucene.Documents.Document();
                    doc.Add(new KnnFloatVectorField("field", new float[] { i, i + 1, i + 2, i + 3 }));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                for (int i = 0; i < 10; i++)
                {
                    var doc = new Lucene.Documents.Document();
                    doc.Add(new KnnFloatVectorField("otherVector", new float[] { i, i, i, i }));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                writer.ForceMerge(1);
                AssertNull(mergeScheduler.ex.Get());
            }
        }
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        private readonly KnnVectorsFormat format;

        public AnonymousFilterCodec(string name, Codec @delegate, KnnVectorsFormat format) : base(name, @delegate)
        {
            this.format = format;
        }

        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return format;
        }
    }

    public virtual void TestMergingWithDifferentByteKnnFields()
    {
        using (var dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            Codec codec = GetCodec();
            if (codec.KnnVectorsFormat() is PerFieldKnnVectorsFormat perFieldKnnVectorsFormat)
            {
                KnnVectorsFormat format = perFieldKnnVectorsFormat.GetKnnVectorsFormatForField("field");
                iwc.SetCodec(new AnonymousFilterCodec1(codec.GetName(), codec, format));
            }

            TestMergeScheduler mergeScheduler = new TestMergeScheduler();
            iwc.SetMergeScheduler(mergeScheduler);
            iwc.SetMergePolicy(new ForceMergePolicy(iwc.GetMergePolicy()));
            using (var writer = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < 10; i++)
                {
                    var doc = new Lucene.Documents.Document();
                    doc.Add(new KnnByteVectorField("field", new byte[] { (byte)(i), (byte)(i), (byte)(i), (byte)(i) }));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                for (int i = 0; i < 10; i++)
                {
                    var doc = new Lucene.Documents.Document();
                    doc.Add(new KnnByteVectorField("otherVector", new byte[] { (byte)(i), (byte)(i), (byte)(i), (byte)(i) }));
                    writer.AddDocument(doc);
                }

                writer.Commit();
                writer.ForceMerge(1);
                AssertNull(mergeScheduler.ex.Get());
            }
        }
    }

    private sealed class AnonymousFilterCodec1 : FilterCodec
    {
        private KnnVectorsFormat format;

        public AnonymousFilterCodec1(string name, Codec @delegate, KnnVectorsFormat format) : base(name, @delegate)
        {
            this.format = format;
        }

        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return format;
        }
    }

    private sealed class TestMergeScheduler : MergeScheduler
    {
        internal AtomicReference<Exception> ex = new AtomicReference<Exception>();
        public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
        {
            while (true)
            {
                MergePolicy.OneMerge merge = mergeSource.GetNextMerge();
                if (merge == null)
                {
                    break;
                }

                try
                {
                    mergeSource.Merge(merge);
                }
                catch (InvalidOperationException e)
                {
                    ex.Set(e);
                    break;
                }
                catch (ArgumentException e)
                {
                    ex.Set(e);
                    break;
                }
            }
        }

        public override void Dispose()
        {
        }
    }

    public virtual void TestWriterRamEstimate()
    {
        FieldInfos fieldInfos = new FieldInfos(new FieldInfo[0]);
        Lucene.Store.Directory dir = NewDirectory();
        Codec codec = Codec.GetDefault();
        Lucene.Index.SegmentInfo si = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "0", 10000, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), null);
        SegmentWriteState state = new SegmentWriteState(InfoStream.GetDefault(), dir, si, fieldInfos, null, NewIOContext(Random()));
        KnnVectorsFormat format = codec.KnnVectorsFormat();
        using (KnnVectorsWriter writer = format.FieldsWriter(state))
        {
            long ramBytesUsed = writer.RamBytesUsed();
            int dim = Random().NextInt(64) + 1;
            if (dim % 2 == 1)
            {
                ++dim;
            }

            int numDocs = AtLeast(100);
            KnnFieldVectorsWriter<float[]> fieldWriter = (KnnFieldVectorsWriter<float[]>)(writer.AddField(new FieldInfo("fieldA", 0, false, false, false, IndexOptions.NONE, DocValuesType.NONE, DocValuesSkipIndexType.NONE, -1, Map.Of<string, string>(), 0, 0, 0, dim, VectorEncoding.FLOAT32, VectorSimilarityFunction.DOT_PRODUCT, false, false)));
            for (int i = 0; i < numDocs; i++)
            {
                fieldWriter.AddValue(i, RandomVector(dim));
            }

            long ramBytesUsed2 = writer.RamBytesUsed();
            AssertTrue(ramBytesUsed2 > ramBytesUsed);
            AssertTrue(ramBytesUsed2 > (long)(dim) * numDocs * sizeof(float));
        }

        dir.Dispose();
    }

    public virtual void TestWriterByteVectorRamEstimate()
    {
        FieldInfos fieldInfos = new FieldInfos(new FieldInfo[0]);
        Lucene.Store.Directory dir = NewDirectory();
        Codec codec = Codec.GetDefault();
        Lucene.Index.SegmentInfo si = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "0", 10000, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), null);
        SegmentWriteState state = new SegmentWriteState(InfoStream.GetDefault(), dir, si, fieldInfos, null, NewIOContext(Random()));
        KnnVectorsFormat format = codec.KnnVectorsFormat();
        using (KnnVectorsWriter writer = format.FieldsWriter(state))
        {
            int dim = Random().NextInt(64) + 1;
            if (dim % 2 == 1)
            {
                ++dim;
            }

            int numDocs = AtLeast(100);
            KnnFieldVectorsWriter<byte[]> fieldWriter = (KnnFieldVectorsWriter<byte[]>)(writer.AddField(new FieldInfo("fieldA", 0, false, false, false, IndexOptions.NONE, DocValuesType.NONE, DocValuesSkipIndexType.NONE, -1, Map.Of<string, string>(), 0, 0, 0, dim, VectorEncoding.BYTE, VectorSimilarityFunction.DOT_PRODUCT, false, false)));
            for (int i = 0; i < numDocs; i++)
            {
                fieldWriter.AddValue(i, RandomVector8(dim));
            }

            // Validate the field-level RAM accounting uses correct byte sizes.
            // The reported RAM must be at least the raw byte vector data.
            long fieldRamBytesUsed = fieldWriter.RamBytesUsed();
            long rawByteVectorData = (long)(dim) * numDocs * sizeof(byte);
            AssertTrue("Expected field ramBytesUsed (" + fieldRamBytesUsed + ") >= raw byte vector data size (" + rawByteVectorData + ")", fieldRamBytesUsed >= rawByteVectorData);
        }

        dir.Dispose();
    }

    public virtual void TestIllegalSimilarityFunctionChangeTwoWriters()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            using (Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc2 = new Lucene.Documents.Document();
                doc2.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.EUCLIDEAN));
                ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w2.AddDocument(doc2)));
                AssertEquals("cannot change field \"f\" from vector dimension=4, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT " + "to inconsistent vector dimension=4, vector encoding=FLOAT32, vector similarity function=EUCLIDEAN", expected.GetMessage());
            }
        }
    }

    public virtual void TestAddIndexesDirectory0()
    {
        string fieldName = "field";
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new KnnFloatVectorField(fieldName, new float[4], VectorSimilarityFunction.DOT_PRODUCT));
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Store.Directory dir2 = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                w.AddDocument(doc);
            }

            using (Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig()))
            {
                w2.AddIndexes(dir);
                w2.ForceMerge(1);
                using (IndexReader reader = DirectoryReader.Open(w2))
                {
                    LeafReader r = GetOnlyLeafReader(reader);
                    FloatVectorValues vectorValues = r.GetFloatVectorValues(fieldName);
                    KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                    AssertEquals(0, iterator.NextDoc());
                    AssertEquals(0, vectorValues.VectorValue(0)[0], 0);
                    AssertEquals(NO_MORE_DOCS, iterator.NextDoc());
                    AssertOffHeapByteSize(r, fieldName);
                }
            }
        }
    }

    public virtual void TestAddIndexesDirectory1()
    {
        string fieldName = "field";
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Store.Directory dir2 = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                w.AddDocument(doc);
            }

            doc.Add(new KnnFloatVectorField(fieldName, new float[4], VectorSimilarityFunction.DOT_PRODUCT));
            using (Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig()))
            {
                w2.AddDocument(doc);
                w2.AddIndexes(dir);
                w2.ForceMerge(1);
                using (IndexReader reader = DirectoryReader.Open(w2))
                {
                    LeafReader r = GetOnlyLeafReader(reader);
                    FloatVectorValues vectorValues = r.GetFloatVectorValues(fieldName);
                    KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                    AssertNotEquals(NO_MORE_DOCS, iterator.NextDoc());
                    AssertEquals(0, vectorValues.VectorValue(iterator.Index())[0], 0);
                    AssertEquals(NO_MORE_DOCS, iterator.NextDoc());
                }
            }
        }
    }

    public virtual void TestAddIndexesDirectory01()
    {
        string fieldName = "field";
        float[] vector = new float[2];
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new KnnFloatVectorField(fieldName, vector, VectorSimilarityFunction.DOT_PRODUCT));
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Store.Directory dir2 = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                w.AddDocument(doc);
            }

            using (Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig()))
            {
                vector[0] = 1;
                vector[1] = 1;
                w2.AddDocument(doc);
                w2.AddIndexes(dir);
                w2.ForceMerge(1);
                using (IndexReader reader = DirectoryReader.Open(w2))
                {
                    LeafReader r = GetOnlyLeafReader(reader);
                    FloatVectorValues vectorValues = r.GetFloatVectorValues(fieldName);
                    KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                    AssertEquals(0, iterator.NextDoc());
                    // The merge order is randomized, we might get 0 first, or 1
                    float value = vectorValues.VectorValue(0)[0];
                    AssertTrue(value == 0 || value == 1);
                    AssertEquals(1, iterator.NextDoc());
                    value += vectorValues.VectorValue(1)[0];
                    AssertEquals(1, value, 0);
                }
            }
        }
    }

    public virtual void TestIllegalDimChangeViaAddIndexesDirectory()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Store.Directory dir2 = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            using (Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[6], VectorSimilarityFunction.DOT_PRODUCT));
                w2.AddDocument(doc);
                ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w2.AddIndexes(new Lucene.Store.Directory[] { dir })));
                AssertEquals("cannot change field \"f\" from vector dimension=6, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT " + "to inconsistent vector dimension=4, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT", expected.GetMessage());
            }
        }
    }

    public virtual void TestIllegalSimilarityFunctionChangeViaAddIndexesDirectory()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Store.Directory dir2 = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            using (Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.EUCLIDEAN));
                w2.AddDocument(doc);
                ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w2.AddIndexes(dir)));
                AssertEquals("cannot change field \"f\" from vector dimension=4, vector encoding=FLOAT32, vector similarity function=EUCLIDEAN " + "to inconsistent vector dimension=4, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT", expected.GetMessage());
            }
        }
    }

    public virtual void TestIllegalDimChangeViaAddIndexesCodecReader()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Store.Directory dir2 = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            using (Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[6], VectorSimilarityFunction.DOT_PRODUCT));
                w2.AddDocument(doc);
                using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir))
                {
                    ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w2.AddIndexes(new CodecReader[] { (CodecReader)(GetOnlyLeafReader(r)) })));
                    AssertEquals("cannot change field \"f\" from vector dimension=6, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT " + "to inconsistent vector dimension=4, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT", expected.GetMessage());
                }
            }
        }
    }

    public virtual void TestIllegalSimilarityFunctionChangeViaAddIndexesCodecReader()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Store.Directory dir2 = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            using (Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.EUCLIDEAN));
                w2.AddDocument(doc);
                using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir))
                {
                    ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w2.AddIndexes(new CodecReader[] { (CodecReader)(GetOnlyLeafReader(r)) })));
                    AssertEquals("cannot change field \"f\" from vector dimension=4, vector encoding=FLOAT32, vector similarity function=EUCLIDEAN " + "to inconsistent vector dimension=4, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT", expected.GetMessage());
                }
            }
        }
    }

    public virtual void TestIllegalDimChangeViaAddIndexesSlowCodecReader()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Store.Directory dir2 = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            using (Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[6], VectorSimilarityFunction.DOT_PRODUCT));
                w2.AddDocument(doc);
                using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir))
                {
                    ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TestUtil.AddIndexesSlowly(w2, r)));
                    AssertEquals("cannot change field \"f\" from vector dimension=6, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT " + "to inconsistent vector dimension=4, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT", expected.GetMessage());
                }
            }
        }
    }

    public virtual void TestIllegalSimilarityFunctionChangeViaAddIndexesSlowCodecReader()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Store.Directory dir2 = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            using (Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.EUCLIDEAN));
                w2.AddDocument(doc);
                using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir))
                {
                    ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TestUtil.AddIndexesSlowly(w2, r)));
                    AssertEquals("cannot change field \"f\" from vector dimension=4, vector encoding=FLOAT32, vector similarity function=EUCLIDEAN " + "to inconsistent vector dimension=4, vector encoding=FLOAT32, vector similarity function=DOT_PRODUCT", expected.GetMessage());
                }
            }
        }
    }

    public virtual void TestIllegalMultipleValues()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
            doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc)));
            AssertEquals("VectorValuesField \"f\" appears more than once in this document (only one value is allowed per field)", expected.GetMessage());
        }
    }

    public virtual void TestIllegalDimensionTooLarge()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new KnnFloatVectorField("f", new float[GetVectorsMaxDimensions("f") + 1], VectorSimilarityFunction.DOT_PRODUCT));
            Exception exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc)));
            AssertTrue(exc.GetMessage().Contains("vector's dimensions must be <= [" + GetVectorsMaxDimensions("f") + "]"));
            Lucene.Documents.Document doc2 = new Lucene.Documents.Document();
            doc2.Add(new KnnFloatVectorField("f", new float[2], VectorSimilarityFunction.DOT_PRODUCT));
            w.AddDocument(doc2);
            Lucene.Documents.Document doc3 = new Lucene.Documents.Document();
            doc3.Add(new KnnFloatVectorField("f", new float[GetVectorsMaxDimensions("f") + 1], VectorSimilarityFunction.DOT_PRODUCT));
            exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc3)));
            AssertTrue(exc.GetMessage().Contains("Inconsistency of field data structures across documents for field [f]") || exc.GetMessage().Contains("vector's dimensions must be <= [" + GetVectorsMaxDimensions("f") + "]"));
            w.Flush();
            Lucene.Documents.Document doc4 = new Lucene.Documents.Document();
            doc4.Add(new KnnFloatVectorField("f", new float[GetVectorsMaxDimensions("f") + 1], VectorSimilarityFunction.DOT_PRODUCT));
            exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc4)));
            AssertTrue(exc.GetMessage().Contains("vector's dimensions must be <= [" + GetVectorsMaxDimensions("f") + "]"));
        }
    }

    public virtual void TestIllegalEmptyVector()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            Exception e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => doc.Add(new KnnFloatVectorField("f", new float[0], VectorSimilarityFunction.EUCLIDEAN))));
            AssertEquals("cannot index an empty vector", e.GetMessage());
            Lucene.Documents.Document doc2 = new Lucene.Documents.Document();
            doc2.Add(new KnnFloatVectorField("f", new float[2], VectorSimilarityFunction.EUCLIDEAN));
            w.AddDocument(doc2);
        }
    }

    // Write vectors, one segment with default codec, another with SimpleText, then forceMerge
    public virtual void TestDifferentCodecs1()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetCodec(Codec.ForName("SimpleText"));
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
                w.ForceMerge(1);
            }
        }
    }

    // Write vectors, one segment with SimpleText, another with default codec, then forceMerge
    public virtual void TestDifferentCodecs2()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(Codec.ForName("SimpleText"));
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
                w.ForceMerge(1);
            }
        }
    }

    public virtual void TestInvalidKnnVectorFieldUsage()
    {
        KnnFloatVectorField field = new KnnFloatVectorField("field", new float[2], VectorSimilarityFunction.EUCLIDEAN);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => field.SetIntValue(14)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => field.SetVectorValue(new float[1])));
        AssertNull(field.NumericValue());
    }

    public virtual void TestDeleteAllVectorDocs()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("id", "0", Field.Store.NO));
            doc.Add(new KnnFloatVectorField("v", new float[] { 2, 3, 5, 6 }, VectorSimilarityFunction.DOT_PRODUCT));
            w.AddDocument(doc);
            w.AddDocument(new Lucene.Documents.Document());
            w.Commit();
            using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(w))
            {
                FloatVectorValues values = GetOnlyLeafReader(r).GetFloatVectorValues("v");
                AssertNotNull(values);
                AssertEquals(1, values.Size());
            }

            w.DeleteDocuments(new Term("id", "0"));
            w.ForceMerge(1);
            using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(w))
            {
                LeafReader leafReader = GetOnlyLeafReader(r);
                FloatVectorValues values = leafReader.GetFloatVectorValues("v");
                AssertNotNull(values);
                AssertEquals(0, values.Size());
                // assert that knn search doesn't fail on a field with all deleted docs
                TopDocs results = leafReader.SearchNearestVectors("v", RandomNormalizedVector(4), 1, AcceptDocs.FromLiveDocs(leafReader.GetLiveDocs(), leafReader.MaxDoc()), int.MaxValue);
                AssertEquals(0, results.scoreDocs.Length);
            }
        }
    }

    public virtual void TestKnnVectorFieldMissingFromOneSegment()
    {
        using (Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir()))
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("id", "0", Field.Store.NO));
            doc.Add(new KnnFloatVectorField("v0", new float[] { 2, 3, 5, 6 }, VectorSimilarityFunction.DOT_PRODUCT));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new KnnFloatVectorField("v1", new float[] { 2, 3, 5, 6 }, VectorSimilarityFunction.DOT_PRODUCT));
            w.AddDocument(doc);
            w.ForceMerge(1);
        }
    }

    public virtual void TestSparseVectors()
    {
        int numDocs = AtLeast(1000);
        int numFields = TestUtil.NextInt(Random(), 1, 10);
        int[] fieldDocCounts = new int[numFields];
        double[] fieldTotals = new double[numFields];
        int[] fieldDims = new int[numFields];
        VectorSimilarityFunction[] fieldSimilarityFunctions = new VectorSimilarityFunction[numFields];
        VectorEncoding[] fieldVectorEncodings = new VectorEncoding[numFields];
        for (int i = 0; i < numFields; i++)
        {
            fieldDims[i] = Random().NextInt(20) + 1;
            if (fieldDims[i] % 2 != 0)
            {
                fieldDims[i]++;
            }

            fieldSimilarityFunctions[i] = RandomSimilarity();
            fieldVectorEncodings[i] = RandomVectorEncoding();
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig()))
        {
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                for (int field = 0; field < numFields; field++)
                {
                    string fieldName = "int" + field;
                    if (Random().NextInt(100) == 17)
                    {
                        switch (fieldVectorEncodings[field])
                        {
                            case BYTE:
                                {
                                    byte[] b = RandomVector8(fieldDims[field]);
                                    doc.Add(new KnnByteVectorField(fieldName, b, fieldSimilarityFunctions[field]));
                                    fieldTotals[field] += b[0];
                                    break;
                                }

                            case FLOAT16:
                                {
                                    short[] v = RandomNormalizedFloat16Vector(fieldDims[field]);
                                    doc.Add(new KnnFloat16VectorField(fieldName, v, fieldSimilarityFunctions[field]));
                                    fieldTotals[field] += v[0];
                                }

                                break;
                            case FLOAT32:
                                {
                                    float[] v = RandomNormalizedVector(fieldDims[field]);
                                    doc.Add(new KnnFloatVectorField(fieldName, v, fieldSimilarityFunctions[field]));
                                    fieldTotals[field] += v[0];
                                    break;
                                }
                        }

                        fieldDocCounts[field]++;
                    }
                }

                w.AddDocument(doc);
            }

            using (IndexReader r = w.GetReader())
            {
                for (int field = 0; field < numFields; field++)
                {
                    int docCount = 0;
                    double checksum = 0;
                    string fieldName = "int" + field;
                    switch (fieldVectorEncodings[field])
                    {
                        case BYTE:
                            {
                                foreach (LeafReaderContext ctx in r.Leaves())
                                {
                                    ByteVectorValues byteVectorValues = ctx.Reader().GetByteVectorValues(fieldName);
                                    if (byteVectorValues != null)
                                    {
                                        docCount += byteVectorValues.Size();
                                        KnnVectorValues.DocIndexIterator iterator = byteVectorValues.GetEnumerator();
                                        while (true)
                                        {
                                            if (!(iterator.NextDoc() != NO_MORE_DOCS))
                                                break;
                                            checksum += byteVectorValues.VectorValue(iterator.Index())[0];
                                        }
                                    }
                                }
                            }

                            break;
                        case FLOAT16:
                            {
                                foreach (LeafReaderContext ctx in r.Leaves())
                                {
                                    Float16VectorValues vectorValues = ctx.Reader().GetFloat16VectorValues(fieldName);
                                    if (vectorValues != null)
                                    {
                                        docCount += vectorValues.Size();
                                        KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                                        while (true)
                                        {
                                            if (!(iterator.NextDoc() != NO_MORE_DOCS))
                                                break;
                                            checksum += vectorValues.VectorValue(iterator.Index())[0];
                                        }
                                    }
                                }
                                break;
                            }

                        case FLOAT32:
                            {
                                foreach (LeafReaderContext ctx in r.Leaves())
                                {
                                    FloatVectorValues vectorValues = ctx.Reader().GetFloatVectorValues(fieldName);
                                    if (vectorValues != null)
                                    {
                                        docCount += vectorValues.Size();
                                        KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                                        while (true)
                                        {
                                            if (!(iterator.NextDoc() != NO_MORE_DOCS))
                                                break;
                                            checksum += vectorValues.VectorValue(iterator.Index())[0];
                                        }
                                    }
                                }
                                break;
                            }
                    }

                    AssertEquals(fieldDocCounts[field], docCount);
                    // Account for quantization done when indexing fields w/BYTE encoding
                    double delta = fieldVectorEncodings[field] == VectorEncoding.BYTE ? numDocs * 0.01 : 1E-5;
                    AssertEquals(fieldTotals[field], checksum, delta);
                }
            }
        }
    }

    /// <summary>
    /// Verify {@link KnnVectorsReader#getVectorCount} matches opening vector values, without relying
    /// on the metadata-only path alone. Indexes both dense fields (vector on every doc) and sparse
    /// fields (vector on a small fraction of docs) in the same segment.
    /// </summary>
    public virtual void TestVectorCount()
    {
        int numDocs = AtLeast(200);
        int numDenseFields = TestUtil.NextInt(Random(), 1, 3);
        int numSparseFields = TestUtil.NextInt(Random(), 1, 3);
        VectorSimilarityFunction[] denseSimilarityFunctions = new VectorSimilarityFunction[numDenseFields];
        VectorEncoding[] denseVectorEncodings = new VectorEncoding[numDenseFields];
        int[] denseDims = new int[numDenseFields];
        for (int i = 0; i < numDenseFields; i++)
        {
            denseDims[i] = Random().NextInt(20) + 1;
            if (denseDims[i] % 2 != 0)
            {
                denseDims[i]++;
            }

            denseSimilarityFunctions[i] = RandomSimilarity();
            denseVectorEncodings[i] = RandomVectorEncoding();
        }

        VectorSimilarityFunction[] sparseSimilarityFunctions = new VectorSimilarityFunction[numSparseFields];
        VectorEncoding[] sparseVectorEncodings = new VectorEncoding[numSparseFields];
        int[] sparseDims = new int[numSparseFields];
        for (int i = 0; i < numSparseFields; i++)
        {
            sparseDims[i] = Random().NextInt(20) + 1;
            if (sparseDims[i] % 2 != 0)
            {
                sparseDims[i]++;
            }

            sparseSimilarityFunctions[i] = RandomSimilarity();
            sparseVectorEncodings[i] = RandomVectorEncoding();
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig()))
        {
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new NumericDocValuesField("sortkey", i));
                for (int field = 0; field < numDenseFields; field++)
                {
                    AddRandomVectorField(doc, "dense" + field, denseVectorEncodings[field], denseDims[field], denseSimilarityFunctions[field]);
                }

                for (int field = 0; field < numSparseFields; field++)
                {
                    // ~1% of docs carry a vector, exercising the IndexedDISI sparse path
                    if (Random().NextInt(100) == 17)
                    {
                        AddRandomVectorField(doc, "sparse" + field, sparseVectorEncodings[field], sparseDims[field], sparseSimilarityFunctions[field]);
                    }
                }

                w.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                w.ForceMerge(1);
            }

            using (IndexReader reader = w.GetReader())
            {
                Sort sort = new Sort(new SortField("sortkey", SortField.Type.INT));
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    CodecReader codecReader = (CodecReader)ctx.Reader();
                    AssertVectorCountMatchesVectorValuesSize(codecReader);
                    AssertVectorCountMatchesVectorValuesSize(SlowCodecReaderWrapper.Wrap(codecReader));
                    AssertVectorCountMatchesVectorValuesSize(SortingCodecReader.Wrap(codecReader, sort));
                }
            }
        }
    }

    /// <summary>
    /// Non-vector fields must not be passed to {@link KnnVectorsReader#getVectorCount}.
    /// </summary>
    public virtual void TestGetVectorCountInvalidField()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("text", "value", Field.Store.NO));
            int dimension = AtLeast(2);
            if (dimension % 2 != 0)
            {
                dimension++;
            }

            AddRandomVectorField(doc, "vector", RandomVectorEncoding(), dimension, RandomSimilarity());
            w.AddDocument(doc);
            using (IndexReader reader = w.GetReader())
            {
                LeafReader leafReader = reader.Leaves()[0].Reader();
                FieldInfo textField = leafReader.GetFieldInfos().FieldInfo("text");
                KnnVectorsReader vectorsReader = ((CodecReader)leafReader).GetVectorReader();
                ExpectThrows<ArgumentException>(typeof(ArgumentException), () => vectorsReader.GetVectorCount(textField));
            }
        }
    }

    private void AddRandomVectorField(Lucene.Documents.Document doc, string fieldName, VectorEncoding encoding, int dimension, VectorSimilarityFunction similarityFunction)
    {
        switch (encoding)
        {
            case BYTE:
                doc.Add(new KnnByteVectorField(fieldName, RandomVector8(dimension), similarityFunction));
                break;
            case FLOAT16:
                doc.Add(new KnnFloat16VectorField(fieldName, RandomNormalizedFloat16Vector(dimension), similarityFunction));
                break;
            case FLOAT32:
                doc.Add(new KnnFloatVectorField(fieldName, RandomNormalizedVector(dimension), similarityFunction));
                break;
        }
    }

    /// <summary>
    /// Every call to {@link KnnVectorValues#iterator()} must return an independent iterator that
    /// starts on -1 and visits every document with a vector, on dense and sparse fields.
    /// </summary>
    public virtual void TestIteratorsAreIndependent()
    {
        DoTestIteratorsAreIndependent(false);
        DoTestIteratorsAreIndependent(true);
    }

    private void DoTestIteratorsAreIndependent(bool sparse)
    {
        VectorEncoding encoding = RandomVectorEncoding();
        int dimension = 2 * TestUtil.NextInt(Random(), 1, 10);
        VectorSimilarityFunction similarity = RandomSimilarity();
        int numDocs = AtLeast(20);
        IList<int> docsWithVector = new List<int>();
        // the test relies on docids following indexing order
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
        {
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                if (sparse == false || i % 2 == 0)
                {
                    AddRandomVectorField(doc, "v", encoding, dimension, similarity);
                    docsWithVector.Add(i);
                }

                w.AddDocument(doc);
            }

            w.ForceMerge(1);
            using (IndexReader r = DirectoryReader.Open(w))
            {
                LeafReader leaf = GetOnlyLeafReader(r);
                KnnVectorValues values = encoding switch
                {
                    BYTE => leaf.GetByteVectorValues("v"),
                    FLOAT16 => leaf.GetFloat16VectorValues("v"),
                    FLOAT32 => leaf.GetFloatVectorValues("v")
                };
                KnnVectorValues.DocIndexIterator first = values.GetEnumerator();
                AssertEquals(docsWithVector[0], first.NextDoc());
                AssertEquals(docsWithVector[1], first.NextDoc());

                KnnVectorValues.DocIndexIterator second = values.GetEnumerator();
                AssertEquals(-1, second.DocID());
                foreach (int expected in docsWithVector)
                {
                    AssertEquals(expected, second.NextDoc());
                }

                AssertEquals(NO_MORE_DOCS, second.NextDoc());
                // advancing the second iterator did not move the first one
                AssertEquals(docsWithVector[1], first.DocID());
            }
        }
    }

    public virtual void TestFloatVectorScorerIteration()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        if (Random().NextBoolean())
        {
            iwc.SetIndexSort(new Sort(new SortField("sortkey", SortField.Type.INT)));
        }

        string fieldName = "field";
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
        {
            int numDoc = AtLeast(100);
            int dimension = AtLeast(10);
            if (dimension % 2 != 0)
            {
                dimension++;
            }

            float[][] values = new float[numDoc][];
            for (int i = 0; i < numDoc; i++)
            {
                if (Random().NextInt(7) != 3)
                {
                    // usually index a vector value for a doc
                    values[i] = RandomNormalizedVector(dimension);
                }

                Add(iw, fieldName, i, values[i], similarityFunction);
                if (Random().NextInt(10) == 2)
                {
                    iw.DeleteDocuments(new Term("id", Convert.ToString(Random().NextInt(i + 1))));
                }

                if (Random().NextInt(23) == 1)
                {
                    iw.Commit();
                }
            }

            float[] vectorToScore = RandomNormalizedVector(dimension);
            using (IndexReader reader = DirectoryReader.Open(iw))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    FloatVectorValues vectorValues = ctx.Reader().GetFloatVectorValues(fieldName);
                    if (vectorValues == null)
                    {
                        continue;
                    }

                    if (vectorValues.Size() == 0)
                    {
                        AssertNull(vectorValues.Scorer(vectorToScore));
                        continue;
                    }

                    VectorScorer scorer = vectorValues.Scorer(vectorToScore);
                    AssertNotNull(scorer);
                    DocIdSetIterator iterator = scorer.GetEnumerator();
                    AssertSame(iterator, scorer.GetEnumerator());
                    AssertNotSame<object>(iterator, scorer);
                    // verify scorer iteration scores are valid & iteration with vectorValues is consistent
                    KnnVectorValues.DocIndexIterator valuesIterator = vectorValues.GetEnumerator();
                    while (iterator.NextDoc() != NO_MORE_DOCS)
                    {
                        if (!(valuesIterator.NextDoc() != NO_MORE_DOCS))
                            break;
                        float score = scorer.Score();
                        AssertTrue(score >= 0F);
                        AssertEquals(iterator.DocID(), valuesIterator.DocID());
                    }

                    // verify that a new scorer can be obtained after iteration
                    VectorScorer newScorer = vectorValues.Scorer(vectorToScore);
                    AssertNotNull(newScorer);
                    AssertNotSame(scorer, newScorer);
                    AssertNotSame(iterator, newScorer.GetEnumerator());
                }
            }
        }
    }

    public virtual void TestByteVectorScorerIteration()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        if (Random().NextBoolean())
        {
            iwc.SetIndexSort(new Sort(new SortField("sortkey", SortField.Type.INT)));
        }

        string fieldName = "field";
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
        {
            int numDoc = AtLeast(100);
            int dimension = AtLeast(10);
            if (dimension % 2 != 0)
            {
                dimension++;
            }

            byte[][] values = new byte[numDoc][];
            for (int i = 0; i < numDoc; i++)
            {
                if (Random().NextInt(7) != 3)
                {
                    // usually index a vector value for a doc
                    values[i] = RandomVector8(dimension);
                }

                Add(iw, fieldName, i, values[i], similarityFunction);
                if (Random().NextInt(10) == 2)
                {
                    iw.DeleteDocuments(new Term("id", Convert.ToString(Random().NextInt(i + 1))));
                }

                if (Random().NextInt(23) == 1)
                {
                    iw.Commit();
                }
            }

            byte[] vectorToScore = RandomVector8(dimension);
            using (IndexReader reader = DirectoryReader.Open(iw))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    ByteVectorValues vectorValues = ctx.Reader().GetByteVectorValues(fieldName);
                    if (vectorValues == null)
                    {
                        continue;
                    }

                    if (vectorValues.Size() == 0)
                    {
                        AssertNull(vectorValues.Scorer(vectorToScore));
                        continue;
                    }

                    VectorScorer scorer = vectorValues.Scorer(vectorToScore);
                    AssertNotNull(scorer);
                    DocIdSetIterator iterator = scorer.GetEnumerator();
                    AssertSame(iterator, scorer.GetEnumerator());
                    AssertNotSame<object>(iterator, scorer);
                    // verify scorer iteration scores are valid & iteration with vectorValues is consistent
                    KnnVectorValues.DocIndexIterator valuesIterator = vectorValues.GetEnumerator();
                    while (iterator.NextDoc() != NO_MORE_DOCS)
                    {
                        if (!(valuesIterator.NextDoc() != NO_MORE_DOCS))
                            break;
                        float score = scorer.Score();
                        AssertTrue(score >= 0F);
                        AssertEquals(iterator.DocID(), valuesIterator.DocID());
                    }

                    // verify that a new scorer can be obtained after iteration
                    VectorScorer newScorer = vectorValues.Scorer(vectorToScore);
                    AssertNotNull(newScorer);
                    AssertNotSame(scorer, newScorer);
                    AssertNotSame(iterator, newScorer.GetEnumerator());
                }
            }
        }
    }

    public virtual void TestEmptyFloatVectorData()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            var doc1 = new Lucene.Documents.Document();
            doc1.Add(new StringField("id", "0", Field.Store.NO));
            doc1.Add(new KnnFloatVectorField("v", new float[] { 2, 3, 5, 6 }, DOT_PRODUCT));
            w.AddDocument(doc1);
            var doc2 = new Lucene.Documents.Document();
            doc2.Add(new StringField("id", "1", Field.Store.NO));
            w.AddDocument(doc2);
            w.DeleteDocuments(new Term("id", Convert.ToString(0)));
            w.Commit();
            w.ForceMerge(1);
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                FloatVectorValues values = r.GetFloatVectorValues("v");
                AssertNotNull(values);
                AssertEquals(0, values.Size());
                AssertNull(values.Scorer(new float[] { 2, 3, 5, 6 }));
                AssertOffHeapByteSize(r, "v");
            }
        }
    }

    public virtual void TestEmptyByteVectorData()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            var doc1 = new Lucene.Documents.Document();
            doc1.Add(new StringField("id", "0", Field.Store.NO));
            doc1.Add(new KnnByteVectorField("v", new byte[] { 2, 3, 5, 6 }, DOT_PRODUCT));
            w.AddDocument(doc1);
            var doc2 = new Lucene.Documents.Document();
            doc2.Add(new StringField("id", "1", Field.Store.NO));
            w.AddDocument(doc2);
            w.DeleteDocuments(new Term("id", Convert.ToString(0)));
            w.Commit();
            w.ForceMerge(1);
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                ByteVectorValues values = r.GetByteVectorValues("v");
                AssertNotNull(values);
                AssertEquals(0, values.Size());
                AssertNull(values.Scorer(new byte[] { 2, 3, 5, 6 }));
                AssertOffHeapByteSize(r, "v");
            }
        }
    }

    protected virtual VectorSimilarityFunction RandomSimilarity()
    {
        return Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];
    }

    /// <summary>
    /// This method is overridable since old codec versions only support {@link
    /// VectorEncoding#FLOAT32}.
    /// </summary>
    protected virtual VectorEncoding RandomVectorEncoding()
    {
        return Enum.GetValues<VectorEncoding>()[Random().NextInt(Enum.GetValues<VectorEncoding>().Length)];
    }

    public virtual void TestIndexedValueNotAliased()
    {
        // We copy indexed values (as for BinaryDocValues) so the input float[] can be reused across
        // calls to IndexWriter.addDocument.
        string fieldName = "field";
        float[] v = new[]
        {
            0f,
            0f
        };
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(NoMergePolicy.INSTANCE).SetMaxBufferedDocs(3).SetRAMBufferSizeMB(-1)))
        {
            Lucene.Documents.Document doc1 = new Lucene.Documents.Document();
            doc1.Add(new KnnFloatVectorField(fieldName, v, VectorSimilarityFunction.EUCLIDEAN));
            v[0] = 1;
            Lucene.Documents.Document doc2 = new Lucene.Documents.Document();
            doc2.Add(new KnnFloatVectorField(fieldName, v, VectorSimilarityFunction.EUCLIDEAN));
            iw.AddDocument(doc1);
            iw.AddDocument(doc2);
            v[0] = 2;
            Lucene.Documents.Document doc3 = new Lucene.Documents.Document();
            doc3.Add(new KnnFloatVectorField(fieldName, v, VectorSimilarityFunction.EUCLIDEAN));
            iw.AddDocument(doc3);
            iw.ForceMerge(1);
            using (IndexReader reader = DirectoryReader.Open(iw))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                FloatVectorValues vectorValues = r.GetFloatVectorValues(fieldName);
                AssertEquals(3, vectorValues.Size());
                KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                iterator.NextDoc();
                AssertEquals(0, iterator.Index());
                AssertEquals(1, vectorValues.VectorValue(0)[0], 0);
                iterator.NextDoc();
                AssertEquals(1, iterator.Index());
                AssertEquals(1, vectorValues.VectorValue(1)[0], 0);
                iterator.NextDoc();
                AssertEquals(2, iterator.Index());
                AssertEquals(2, vectorValues.VectorValue(2)[0], 0);
            }
        }
    }

    public virtual void TestSortedIndex()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexSort(new Sort(new SortField("sortkey", SortField.Type.INT)));
        string fieldName = "field";
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
        {
            Add(iw, fieldName, 1, 1, new float[] { -1, 0 });
            Add(iw, fieldName, 4, 4, new float[] { 0, 1 });
            Add(iw, fieldName, 3, 3, (float[])(null));
            Add(iw, fieldName, 2, 2, new float[] { 1, 0 });
            iw.ForceMerge(1);
            using (IndexReader reader = DirectoryReader.Open(iw))
            {
                LeafReader leaf = GetOnlyLeafReader(reader);
                StoredFields storedFields = leaf.StoredFields();
                FloatVectorValues vectorValues = leaf.GetFloatVectorValues(fieldName);
                AssertEquals(2, vectorValues.Dimension());
                AssertEquals(3, vectorValues.Size());
                KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                AssertEquals("1", storedFields.Document(iterator.NextDoc())["id"]);
                AssertEquals(-1F, vectorValues.VectorValue(0)[0], 0);
                AssertEquals("2", storedFields.Document(iterator.NextDoc())["id"]);
                AssertEquals(1, vectorValues.VectorValue(1)[0], 0);
                AssertEquals("4", storedFields.Document(iterator.NextDoc())["id"]);
                AssertEquals(0, vectorValues.VectorValue(2)[0], 0);
                AssertEquals(NO_MORE_DOCS, iterator.NextDoc());
            }
        }
    }

    public virtual void TestSortedIndexBytes()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexSort(new Sort(new SortField("sortkey", SortField.Type.INT)));
        string fieldName = "field";
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
        {
            Add(iw, fieldName, 1, 1, new byte[] { unchecked((byte)-1), 0 });
            Add(iw, fieldName, 4, 4, new byte[] { 0, 1 });
            Add(iw, fieldName, 3, 3, (byte[])(null));
            Add(iw, fieldName, 2, 2, new byte[] { 1, 0 });
            iw.ForceMerge(1);
            using (IndexReader reader = DirectoryReader.Open(iw))
            {
                LeafReader leaf = GetOnlyLeafReader(reader);
                StoredFields storedFields = leaf.StoredFields();
                ByteVectorValues vectorValues = leaf.GetByteVectorValues(fieldName);
                AssertEquals(2, vectorValues.Dimension());
                AssertEquals(3, vectorValues.Size());
                KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                AssertEquals("1", storedFields.Document(iterator.NextDoc())["id"]);
                AssertEquals(unchecked((byte)-1), vectorValues.VectorValue(0)[0], 0);
                AssertEquals("2", storedFields.Document(iterator.NextDoc())["id"]);
                AssertEquals(1, vectorValues.VectorValue(1)[0], 0);
                AssertEquals("4", storedFields.Document(iterator.NextDoc())["id"]);
                AssertEquals(0, vectorValues.VectorValue(2)[0], 0);
                AssertEquals(NO_MORE_DOCS, iterator.NextDoc());
            }
        }
    }

    public virtual void TestIndexMultipleKnnVectorFields()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            float[] v = new float[]
            {
                1,
                2
            };
            doc.Add(new KnnFloatVectorField("field1", v, VectorSimilarityFunction.EUCLIDEAN));
            doc.Add(new KnnFloatVectorField("field2", new float[] { 1, 2, 3, 4 }, VectorSimilarityFunction.EUCLIDEAN));
            iw.AddDocument(doc);
            v[0] = 2;
            iw.AddDocument(doc);
            doc = new Lucene.Documents.Document();
            doc.Add(new KnnFloatVectorField("field3", new float[] { 1, 2, 3, 4 }, VectorSimilarityFunction.DOT_PRODUCT));
            iw.AddDocument(doc);
            iw.ForceMerge(1);
            using (IndexReader reader = DirectoryReader.Open(iw))
            {
                LeafReader leaf = reader.Leaves()[0].Reader();
                FloatVectorValues vectorValues = leaf.GetFloatVectorValues("field1");
                AssertEquals(2, vectorValues.Dimension());
                AssertEquals(2, vectorValues.Size());
                KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                iterator.NextDoc();
                AssertEquals(1F, vectorValues.VectorValue(0)[0], 0);
                iterator.NextDoc();
                AssertEquals(2F, vectorValues.VectorValue(1)[0], 0);
                AssertEquals(NO_MORE_DOCS, iterator.NextDoc());
                FloatVectorValues vectorValues2 = leaf.GetFloatVectorValues("field2");
                KnnVectorValues.DocIndexIterator it2 = vectorValues2.GetEnumerator();
                AssertEquals(4, vectorValues2.Dimension());
                AssertEquals(2, vectorValues2.Size());
                it2.NextDoc();
                AssertEquals(2F, vectorValues2.VectorValue(0)[1], 0);
                it2.NextDoc();
                AssertEquals(2F, vectorValues2.VectorValue(1)[1], 0);
                AssertEquals(NO_MORE_DOCS, it2.NextDoc());
                FloatVectorValues vectorValues3 = leaf.GetFloatVectorValues("field3");
                AssertEquals(4, vectorValues3.Dimension());
                AssertEquals(1, vectorValues3.Size());
                KnnVectorValues.DocIndexIterator it3 = vectorValues3.GetEnumerator();
                it3.NextDoc();
                AssertEquals(1F, vectorValues3.VectorValue(0)[0], 0.1);
                AssertEquals(NO_MORE_DOCS, it3.NextDoc());
            }
        }
    }

    /// <summary>
    /// Index random float32 or float16 vectors, sometimes skipping documents, sometimes deleting a
    /// document, sometimes merging, sometimes sorting the index, and verify that the expected values
    /// can be read back consistently.
    /// </summary>
    public virtual void TestRandom()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        if (Random().NextBoolean())
        {
            iwc.SetIndexSort(new Sort(new SortField("sortkey", SortField.Type.INT)));
        }
        // float32, or float16 when the format supports it
        bool float16 = RandomVectorEncoding() == VectorEncoding.FLOAT16;

        string fieldName = "field";
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
        {
            int numDoc = AtLeast(100);
            int dimension = AtLeast(10);
            if (dimension % 2 != 0)
            {
                dimension++;
            }

            float[] scratch = new float[dimension];
            short[] scratch16 = new short[dimension];
            int numValues = 0;
            // a float[] or a short[] per doc, depending on float16
            object[] values = new object[numDoc];
            for (int i = 0; i < numDoc; i++)
            {
                if (Random().NextInt(7) != 3)
                {
                    // usually index a vector value for a doc
                    values[i] = float16 ? RandomNormalizedFloat16Vector(dimension) : RandomNormalizedVector(dimension);
                    ++numValues;
                }
                // sometimes use a shared scratch array

                bool useScratch = Random().NextBoolean() && values[i] != null;
                if (float16)
                {
                    short[] value = (short[])values[i];
                    if (useScratch)
                    {
                        Array.Copy(value, 0, scratch16, 0, scratch16.Length);
                        value = scratch16;
                    }

                    Add(iw, fieldName, i, value, similarityFunction);
                }
                else
                {
                    float[] value = (float[])values[i];
                    if (useScratch)
                    {
                        Array.Copy(value, 0, scratch, 0, scratch.Length);
                        value = scratch;
                    }

                    Add(iw, fieldName, i, value, similarityFunction);
                }

                if (Random().NextInt(10) == 2)
                {
                    // sometimes delete a random document
                    int idToDelete = Random().NextInt(i + 1);
                    iw.DeleteDocuments(new Term("id", Convert.ToString(idToDelete)));
                    // and remember that it was deleted
                    if (values[idToDelete] != null)
                    {
                        values[idToDelete] = null;
                        --numValues;
                    }
                }

                if (Random().NextInt(10) == 3)
                {
                    iw.Commit();
                }
            }

            int numDeletes = 0;
            using (IndexReader reader = DirectoryReader.Open(iw))
            {
                int valueCount = 0, totalSize = 0;
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    KnnVectorValues vectorValues = float16 ? ctx.Reader().GetFloat16VectorValues(fieldName) : ctx.Reader().GetFloatVectorValues(fieldName);
                    if (vectorValues == null)
                    {
                        continue;
                    }

                    totalSize += vectorValues.Size();
                    StoredFields storedFields = ctx.Reader().StoredFields();
                    int docId;
                    KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                    while (true)
                    {
                        if (!((docId = iterator.NextDoc()) != NO_MORE_DOCS))
                            break;
                        string idString = storedFields.Document(docId).GetField("id").StringValue();
                        int id = int.Parse(idString);
                        string message = idString + " " + docId;
                        bool live = ctx.Reader().GetLiveDocs() == null || ctx.Reader().GetLiveDocs().Get(docId);
                        if (float16)
                        {
                            short[] v = ((Float16VectorValues)vectorValues).VectorValue(iterator.Index());
                            AssertEquals(dimension, v.Length);
                            if (live)
                            {
                                AssertArrayEquals(message, (short[])values[id], v);
                            }
                        }
                        else
                        {
                            float[] v = ((FloatVectorValues)vectorValues).VectorValue(iterator.Index());
                            AssertEquals(dimension, v.Length);
                            if (live)
                            {
                                AssertArrayEquals(message, (float[])values[id], v, 0);
                            }
                        }

                        if (live)
                        {
                            ++valueCount;
                        }
                        else
                        {
                            ++numDeletes;
                            AssertNull(values[id]);
                        }
                    }
                }

                AssertEquals(numValues, valueCount);
                AssertEquals(numValues, totalSize - numDeletes);
            }
        }
    }

    /// <summary>
    /// Index random vectors as bytes, sometimes skipping documents, sometimes deleting a document,
    /// sometimes merging, sometimes sorting the index, and verify that the expected values can be read
    /// back consistently.
    /// </summary>
    public virtual void TestRandomBytes()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        if (Random().NextBoolean())
        {
            iwc.SetIndexSort(new Sort(new SortField("sortkey", SortField.Type.INT)));
        }

        string fieldName = "field";
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
        {
            int numDoc = AtLeast(100);
            int dimension = AtLeast(10);
            if (dimension % 2 != 0)
            {
                dimension++;
            }

            byte[] scratch = new byte[dimension];
            int numValues = 0;
            BytesRef[] values = new BytesRef[numDoc];
            for (int i = 0; i < numDoc; i++)
            {
                if (Random().NextInt(7) != 3)
                {
                    // usually index a vector value for a doc
                    values[i] = new BytesRef(RandomVector8(dimension));
                    ++numValues;
                }

                if (Random().NextBoolean() && values[i] != null)
                {
                    // sometimes use a shared scratch array
                    Array.Copy(values[i].bytes, 0, scratch, 0, dimension);
                    Add(iw, fieldName, i, scratch, similarityFunction);
                }
                else
                {
                    BytesRef value = values[i];
                    Add(iw, fieldName, i, value == null ? null : value.bytes, similarityFunction);
                }

                if (Random().NextInt(10) == 2)
                {
                    // sometimes delete a random document
                    int idToDelete = Random().NextInt(i + 1);
                    iw.DeleteDocuments(new Term("id", Convert.ToString(idToDelete)));
                    // and remember that it was deleted
                    if (values[idToDelete] != null)
                    {
                        values[idToDelete] = null;
                        --numValues;
                    }
                }

                if (Random().NextInt(10) == 3)
                {
                    iw.Commit();
                }
            }

            int numDeletes = 0;
            using (IndexReader reader = DirectoryReader.Open(iw))
            {
                int valueCount = 0, totalSize = 0;
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    ByteVectorValues vectorValues = ctx.Reader().GetByteVectorValues(fieldName);
                    if (vectorValues == null)
                    {
                        continue;
                    }

                    totalSize += vectorValues.Size();
                    StoredFields storedFields = ctx.Reader().StoredFields();
                    int docId;
                    KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                    while (true)
                    {
                        if (!((docId = iterator.NextDoc()) != NO_MORE_DOCS))
                            break;
                        byte[] v = vectorValues.VectorValue(iterator.Index());
                        AssertEquals(dimension, v.Length);
                        string idString = storedFields.Document(docId).GetField("id").StringValue();
                        int id = int.Parse(idString);
                        if (ctx.Reader().GetLiveDocs() == null || ctx.Reader().GetLiveDocs()[docId])
                        {
                            AssertEquals(idString, 0, values[id].CompareTo(new BytesRef(v)));
                            ++valueCount;
                        }
                        else
                        {
                            ++numDeletes;
                            AssertNull(values[id]);
                        }
                    }
                }

                AssertEquals(numValues, valueCount);
                AssertEquals(numValues, totalSize - numDeletes);
            }
        }
    }

    /// <summary>
    /// Tests whether {@link KnnVectorsReader#search} implementations obey the limit on the number of
    /// visited vectors. This test is a best-effort attempt to capture the right behavior, and isn't
    /// meant to define a strict requirement on behavior.
    /// </summary>
    public virtual void TestSearchWithVisitedLimit()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        string fieldName = "field";
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
        {
            int numDoc = 300;
            int dimension = 10;
            for (int i = 0; i < numDoc; i++)
            {
                float[] value;
                if (Random().NextInt(7) != 3)
                {
                    // usually index a vector value for a doc
                    value = RandomNormalizedVector(dimension);
                }
                else
                {
                    value = null;
                }

                Add(iw, fieldName, i, value, VectorSimilarityFunction.EUCLIDEAN);
            }

            iw.ForceMerge(1);
            // randomly delete some documents
            for (int i = 0; i < 30; i++)
            {
                int idToDelete = Random().NextInt(numDoc);
                iw.DeleteDocuments(new Term("id", Convert.ToString(idToDelete)));
            }

            using (IndexReader reader = DirectoryReader.Open(iw))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    Bits liveDocs = ctx.Reader().GetLiveDocs();
                    FloatVectorValues vectorValues = ctx.Reader().GetFloatVectorValues(fieldName);
                    if (vectorValues == null)
                    {
                        continue;
                    }

                    // check the limit is hit when it's very small
                    int k = 5 + Random().NextInt(45);
                    int visitedLimit = k + Random().NextInt(5);
                    TopDocs results = ctx.Reader().SearchNearestVectors(fieldName, RandomNormalizedVector(dimension), k, AcceptDocs.FromLiveDocs(liveDocs, ctx.Reader().MaxDoc()), visitedLimit);
                    AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, results.totalHits.relation);
                    int size = Lucene99HnswVectorsReader.EXHAUSTIVE_BULK_SCORE_ORDS;
                    // visit limit is a "best effort" limit given our bulk scoring logic; assert that we are
                    // within
                    // reasonable bounds
                    AssertTrue(results.totalHits.value == visitedLimit || results.totalHits.value <= ((visitedLimit + size - 1) / size) * ((long)(size)));
                    // check the limit is not hit when it clearly exceeds the number of vectors
                    k = vectorValues.Size();
                    visitedLimit = k + 30;
                    results = ctx.Reader().SearchNearestVectors(fieldName, RandomNormalizedVector(dimension), k, AcceptDocs.FromLiveDocs(liveDocs, ctx.Reader().MaxDoc()), visitedLimit);
                    AssertEquals(TotalHits.Relation.EQUAL_TO, results.totalHits.relation);
                    AssertTrue(results.totalHits.value <= visitedLimit);
                    AssertOffHeapByteSize(ctx.Reader(), fieldName);
                }
            }
        }
    }

    /// <summary>
    /// Index random vectors, sometimes skipping documents, sometimes updating a document, sometimes
    /// merging, sometimes sorting the index, using an HNSW similarity function to also produce a
    /// graph, and verify that the expected values can be read back consistently.
    /// </summary>
    public virtual void TestRandomWithUpdatesAndGraph()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        string fieldName = "field";
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
        {
            int numDoc = AtLeast(100);
            int dimension = AtLeast(10);
            if (dimension % 2 != 0)
            {
                dimension++;
            }

            float[][] id2value = new float[numDoc][];
            for (int i = 0; i < numDoc; i++)
            {
                int id = Random().NextInt(numDoc);
                float[] value;
                if (Random().NextInt(7) != 3)
                {
                    // usually index a vector value for a doc
                    value = RandomNormalizedVector(dimension);
                }
                else
                {
                    value = null;
                }

                id2value[id] = value;
                Add(iw, fieldName, id, value, VectorSimilarityFunction.EUCLIDEAN);
            }

            using (IndexReader reader = DirectoryReader.Open(iw))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    Bits liveDocs = ctx.Reader().GetLiveDocs();
                    FloatVectorValues vectorValues = ctx.Reader().GetFloatVectorValues(fieldName);
                    if (vectorValues == null)
                    {
                        continue;
                    }

                    StoredFields storedFields = ctx.Reader().StoredFields();
                    int docId;
                    int numLiveDocsWithVectors = 0;
                    KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                    while (true)
                    {
                        if (!((docId = iterator.NextDoc()) != NO_MORE_DOCS))
                            break;
                        float[] v = vectorValues.VectorValue(iterator.Index());
                        AssertEquals(dimension, v.Length);
                        string idString = storedFields.Document(docId).GetField("id").StringValue();
                        int id = int.Parse(idString);
                        if (liveDocs == null || liveDocs[docId])
                        {
                            AssertArrayEquals("values differ for id=" + idString + ", docid=" + docId + " leaf=" + ctx.ord, id2value[id], v, 0);
                            numLiveDocsWithVectors++;
                        }
                        else
                        {
                            if (id2value[id] != null)
                            {
                                AssertFalse(Arrays.Equals(id2value[id], v));
                            }
                        }
                    }

                    if (numLiveDocsWithVectors == 0)
                    {
                        continue;
                    }

                    // assert that searchNearestVectors returns the expected number of documents,
                    // in descending score order
                    int size = ctx.Reader().GetFloatVectorValues(fieldName).Size();
                    int k = Random().NextInt(size / 50 + 1) + 1;
                    if (k > numLiveDocsWithVectors)
                    {
                        k = numLiveDocsWithVectors;
                    }

                    TopDocs results = ctx.Reader().SearchNearestVectors(fieldName, RandomNormalizedVector(dimension), k, AcceptDocs.FromLiveDocs(liveDocs, ctx.Reader().MaxDoc()), int.MaxValue);
                    AssertEquals(Math.Min(k, size), results.scoreDocs.Length);
                    for (int i = 0; i < k - 1; i++)
                    {
                        AssertTrue(results.scoreDocs[i].score >= results.scoreDocs[i + 1].score);
                    }

                    AssertOffHeapByteSize(ctx.Reader(), fieldName);
                }
            }
        }
    }

    private void Add(Lucene.Index.IndexWriter iw, string field, int id, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        Add(iw, field, id, Random().NextInt(100), vector, similarityFunction);
    }

    private void Add(Lucene.Index.IndexWriter iw, string field, int id, byte[] vector, VectorSimilarityFunction similarity)
    {
        Add(iw, field, id, Random().NextInt(100), vector, similarity);
    }

    private void Add(Lucene.Index.IndexWriter iw, string field, int id, short[] vector, VectorSimilarityFunction similarity)
    {
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        if (vector != null)
        {
            doc.Add(new KnnFloat16VectorField(field, vector, similarity));
        }

        doc.Add(new NumericDocValuesField("sortkey", Random().NextInt(100)));
        string idString = Convert.ToString(id);
        doc.Add(new StringField("id", idString, Field.Store.YES));
        iw.UpdateDocument(new Term("id", idString), doc);
    }

    private void Add(Lucene.Index.IndexWriter iw, string field, int id, int sortKey, byte[] vector)
    {
        Add(iw, field, id, sortKey, vector, VectorSimilarityFunction.EUCLIDEAN);
    }

    private void Add(Lucene.Index.IndexWriter iw, string field, int id, int sortKey, byte[] vector, VectorSimilarityFunction similarityFunction)
    {
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        if (vector != null)
        {
            doc.Add(new KnnByteVectorField(field, vector, similarityFunction));
        }

        doc.Add(new NumericDocValuesField("sortkey", sortKey));
        string idString = Convert.ToString(id);
        doc.Add(new StringField("id", idString, Field.Store.YES));
        Term idTerm = new Term("id", idString);
        iw.UpdateDocument(idTerm, doc);
    }

    private void Add(Lucene.Index.IndexWriter iw, string field, int id, int sortkey, float[] vector)
    {
        Add(iw, field, id, sortkey, vector, VectorSimilarityFunction.EUCLIDEAN);
    }

    private void Add(Lucene.Index.IndexWriter iw, string field, int id, int sortkey, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        if (vector != null)
        {
            doc.Add(new KnnFloatVectorField(field, vector, similarityFunction));
        }

        doc.Add(new NumericDocValuesField("sortkey", sortkey));
        string idString = Convert.ToString(id);
        doc.Add(new StringField("id", idString, Field.Store.YES));
        Term idTerm = new Term("id", idString);
        iw.UpdateDocument(idTerm, doc);
    }

    public static float[] RandomVector(int dim)
    {
        if (Asserts.Enabled && !(dim > 0))
            throw new InvalidOperationException("dim>0");
        float[] v = new float[dim];
        double squareSum = 0.0;
        // keep generating until we don't get a zero-length vector
        while (squareSum == 0.0)
        {
            squareSum = 0.0;
            for (int i = 0; i < dim; i++)
            {
                v[i] = Random().NextFloat();
                squareSum += v[i] * v[i];
            }
        }

        return v;
    }

    public static short[] RandomNormalizedFloat16Vector(int dim)
    {
        float[] v = RandomVector(dim);
        VectorUtil.L2normalize(v);
        for (int i = 0; i < v.Length; i++)
        {
            v[i] = FloatUtils.Float16ToFloat(FloatUtils.FloatToFloat16(v[i]));
        }

        short[] s = new short[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            s[i] = FloatUtils.FloatToFloat16(v[i]);
        }

        return s;
    }

    public static float[] RandomNormalizedVector(int dim)
    {
        float[] v = RandomVector(dim);
        VectorUtil.L2normalize(v);
        return v;
    }

    public static byte[] RandomVector8(int dim)
    {
        if (Asserts.Enabled && !(dim > 0))
            throw new InvalidOperationException("dim>0");
        float[] v = RandomNormalizedVector(dim);
        byte[] b = new byte[dim];
        for (int i = 0; i < dim; i++)
        {
            b[i] = (byte)(int)((v[i] * 127));
        }

        return b;
    }

    public virtual void TestCheckIndexIncludesVectors()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("v1", RandomNormalizedVector(4), VectorSimilarityFunction.EUCLIDEAN));
                w.AddDocument(doc);
                doc.Add(new KnnFloatVectorField("v2", RandomNormalizedVector(4), VectorSimilarityFunction.EUCLIDEAN));
                w.AddDocument(doc);
            }

            System.IO.MemoryStream output = new System.IO.MemoryStream();
            CheckIndex.Status status = TestUtil.CheckIndex(dir, CheckIndex.Level.MIN_LEVEL_FOR_INTEGRITY_CHECKS, true, true, output);
            AssertEquals(1, status.segmentInfos.Count);
            CheckIndex.Status.SegmentInfoStatus segStatus = status.segmentInfos[0];
            // total 3 vector values were indexed:
            AssertEquals(3, segStatus.vectorValuesStatus.totalVectorValues);
            // ... across 2 fields:
            AssertEquals(2, segStatus.vectorValuesStatus.totalKnnVectorFields);
            // Make sure CheckIndex in fact declares that it is testing vectors!
            AssertTrue(output.ToString(Encoding.UTF8).Contains("test: vectors..."));
        }
    }

    public virtual void TestSimilarityFunctionIdentifiers()
    {
        // make sure we don't accidentally mess up similarity function identifiers by re-ordering their
        // enumerators
        AssertEquals(0, VectorSimilarityFunction.EUCLIDEAN.Ordinal());
        AssertEquals(1, VectorSimilarityFunction.DOT_PRODUCT.Ordinal());
        AssertEquals(2, VectorSimilarityFunction.COSINE.Ordinal());
        AssertEquals(3, VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT.Ordinal());
        AssertEquals(4, Enum.GetValues<VectorSimilarityFunction>().Length);
    }

    public virtual void TestVectorEncodingOrdinals()
    {
        // make sure we don't accidentally mess up vector encoding identifiers by re-ordering their
        // enumerators
        AssertEquals(0, VectorEncoding.BYTE.Ordinal());
        AssertEquals(1, VectorEncoding.FLOAT32.Ordinal());
        AssertEquals(2, VectorEncoding.FLOAT16.Ordinal());
        AssertEquals(3, Enum.GetValues<VectorEncoding>().Length);
    }

    public virtual void TestAdvance()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                int numdocs = AtLeast(1500);
                string fieldName = "field";
                for (int i = 0; i < numdocs; i++)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    // randomly add a vector field
                    if (Random().NextInt(4) == 3)
                    {
                        doc.Add(new KnnFloatVectorField(fieldName, new float[4], VectorSimilarityFunction.EUCLIDEAN));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    LeafReader r = GetOnlyLeafReader(reader);
                    FloatVectorValues vectorValues = r.GetFloatVectorValues(fieldName);
                    int[] vectorDocs = new int[vectorValues.Size() + 1];
                    int cur = -1;
                    KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                    while (++cur < vectorValues.Size() + 1)
                    {
                        vectorDocs[cur] = iterator.NextDoc();
                        if (cur != 0)
                        {
                            AssertTrue(vectorDocs[cur] > vectorDocs[cur - 1]);
                        }
                    }

                    vectorValues = r.GetFloatVectorValues(fieldName);
                    DocIdSetIterator iter = vectorValues.GetEnumerator();
                    cur = -1;
                    for (int i = 0; i < numdocs; i++)
                    {
                        // randomly advance to i
                        if (Random().NextInt(4) == 3)
                        {
                            while (vectorDocs[++cur] < i)
                            {
                            }

                            AssertEquals(vectorDocs[cur], iter.Advance(i));
                            AssertEquals(vectorDocs[cur], iter.DocID());
                            if (iter.DocID() == NO_MORE_DOCS)
                            {
                                break;
                            }

                            // make i equal to docid so that it is greater than docId in the next loop iteration
                            i = iter.DocID();
                        }
                    }

                    AssertOffHeapByteSize(r, fieldName);
                }
            }
        }
    }

    public virtual void TestVectorValuesReportCorrectDocs()
    {
        int numDocs = AtLeast(1000);
        int dim = Random().NextInt(20) + 1;
        if (dim % 2 != 0)
        {
            dim++;
        }

        double fieldValuesCheckSum = 0;
        int fieldDocCount = 0;
        long fieldSumDocIDs = 0;
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig()))
        {
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                int docID = Random().NextInt(numDocs);
                doc.Add(new StoredField("id", docID));
                if (Random().NextInt(4) == 3)
                {
                    switch (vectorEncoding)
                    {
                        case BYTE:
                            {
                                byte[] b = RandomVector8(dim);
                                fieldValuesCheckSum += b[0];
                                doc.Add(new KnnByteVectorField("knn_vector", b, similarityFunction));
                                break;
                            }

                        case FLOAT16:
                            {
                                short[] v = RandomNormalizedFloat16Vector(dim);
                                fieldValuesCheckSum += v[0];
                                doc.Add(new KnnFloat16VectorField("knn_vector", v, similarityFunction));
                            }

                            break;
                        case FLOAT32:
                            {
                                float[] v = RandomNormalizedVector(dim);
                                fieldValuesCheckSum += v[0];
                                doc.Add(new KnnFloatVectorField("knn_vector", v, similarityFunction));
                                break;
                            }
                    }

                    fieldDocCount++;
                    fieldSumDocIDs += docID;
                }

                w.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                w.ForceMerge(1);
            }

            using (IndexReader r = w.GetReader())
            {
                double checksum = 0;
                int docCount = 0;
                long sumDocIds = 0;
                long sumOrdToDocIds = 0;
                switch (vectorEncoding)
                {
                    case BYTE:
                        {
                            foreach (LeafReaderContext ctx in r.Leaves())
                            {
                                ByteVectorValues byteVectorValues = ctx.Reader().GetByteVectorValues("knn_vector");
                                if (byteVectorValues != null)
                                {
                                    docCount += byteVectorValues.Size();
                                    StoredFields storedFields = ctx.Reader().StoredFields();
                                    KnnVectorValues.DocIndexIterator iter = byteVectorValues.GetEnumerator();
                                    for (iter.NextDoc(); iter.DocID() != NO_MORE_DOCS; iter.NextDoc())
                                    {
                                        int ord = iter.Index();
                                        checksum += byteVectorValues.VectorValue(ord)[0];
                                        Lucene.Documents.Document doc = storedFields.Document(iter.DocID(), Set.Of("id"));
                                        sumDocIds += int.Parse(doc["id"]);
                                    }

                                    for (int ord = 0; ord < byteVectorValues.Size(); ord++)
                                    {
                                        Lucene.Documents.Document doc = storedFields.Document(byteVectorValues.OrdToDoc(ord), Set.Of("id"));
                                        sumOrdToDocIds += int.Parse(doc.Get("id"));
                                    }

                                    AssertOffHeapByteSize(ctx.Reader(), "knn_vector");
                                }
                            }
                        }

                        break;
                    case FLOAT16:
                        {
                            foreach (LeafReaderContext ctx in r.Leaves())
                            {
                                Float16VectorValues vectorValues = ctx.Reader().GetFloat16VectorValues("knn_vector");
                                if (vectorValues != null)
                                {
                                    docCount += vectorValues.Size();
                                    StoredFields storedFields = ctx.Reader().StoredFields();
                                    KnnVectorValues.DocIndexIterator iter = vectorValues.GetEnumerator();
                                    for (iter.NextDoc(); iter.DocID() != NO_MORE_DOCS; iter.NextDoc())
                                    {
                                        int ord = iter.Index();
                                        checksum += vectorValues.VectorValue(ord)[0];
                                        Lucene.Documents.Document doc = storedFields.Document(iter.DocID(), Set.Of("id"));
                                        sumDocIds += int.Parse(doc.Get("id"));
                                    }

                                    for (int ord = 0; ord < vectorValues.Size(); ord++)
                                    {
                                        Lucene.Documents.Document doc = storedFields.Document(vectorValues.OrdToDoc(ord), Set.Of("id"));
                                        sumOrdToDocIds += int.Parse(doc["id"]);
                                    }

                                    AssertOffHeapByteSize(ctx.Reader(), "knn_vector");
                                }
                            }
                            break;
                        }

                    case FLOAT32:
                        {
                            foreach (LeafReaderContext ctx in r.Leaves())
                            {
                                FloatVectorValues vectorValues = ctx.Reader().GetFloatVectorValues("knn_vector");
                                if (vectorValues != null)
                                {
                                    docCount += vectorValues.Size();
                                    StoredFields storedFields = ctx.Reader().StoredFields();
                                    KnnVectorValues.DocIndexIterator iter = vectorValues.GetEnumerator();
                                    for (iter.NextDoc(); iter.DocID() != NO_MORE_DOCS; iter.NextDoc())
                                    {
                                        int ord = iter.Index();
                                        checksum += vectorValues.VectorValue(ord)[0];
                                        Lucene.Documents.Document doc = storedFields.Document(iter.DocID(), Set.Of("id"));
                                        sumDocIds += int.Parse(doc["id"]);
                                    }

                                    for (int ord = 0; ord < vectorValues.Size(); ord++)
                                    {
                                        Lucene.Documents.Document doc = storedFields.Document(vectorValues.OrdToDoc(ord), Set.Of("id"));
                                        sumOrdToDocIds += int.Parse(doc["id"]);
                                    }

                                    AssertOffHeapByteSize(ctx.Reader(), "knn_vector");
                                }
                            }
                            break;
                        }
                }

                AssertEquals("encoding=" + vectorEncoding, fieldValuesCheckSum, checksum, vectorEncoding == VectorEncoding.BYTE ? numDocs * 0.2 : 1E-5);
                AssertEquals(fieldDocCount, docCount);
                AssertEquals(fieldSumDocIDs, sumDocIds);
                AssertEquals(fieldSumDocIDs, sumOrdToDocIds);
            }
        }
    }

    private IList<float[]> GetRandomFloatVector(int numVectors, int dim, bool normalize)
    {
        IList<float[]> vectors = new List<float[]>(numVectors);
        for (int i = 0; i < numVectors; i++)
        {
            float[] vec = RandomVector(dim);
            if (normalize)
            {
                VectorUtil.L2normalize(vec);
            }

            vectors.Add(vec);
        }

        return vectors;
    }

    /// <summary>
    /// Tests reading quantized vectors when raw vector data is empty. Verifies that scalar quantized
    /// formats can properly dequantize vectors and maintain accuracy within expected error bounds even
    /// when the original raw vector file is empty or corrupted.
    /// </summary>
    public virtual void TestReadQuantizedVectorWithEmptyRawVectors()
    {
        AssumeTrue("Test only applies to scalar quantized formats", SupportsFloatVectorFallback());
        string vectorFieldName = "vec1";
        int numVectors = 1 + Random().NextInt(50);
        int dim = Random().NextInt(64) + 1;
        if (dim % 2 == 1)
        {
            dim++;
        }

        float eps = (1F / (float)((1 << GetQuantizationBits())));
        VectorSimilarityFunction similarityFunction = RandomSimilarity();
        IList<float[]> vectors = GetRandomFloatVector(numVectors, dim, similarityFunction == VectorSimilarityFunction.COSINE);
        using (BaseDirectoryWrapper dir = NewDirectory())
        {
            dir.SetCheckIndexOnClose(false);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMaxBufferedDocs(numVectors + 1).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NoMergePolicy.INSTANCE).SetUseCompoundFile(false).SetCodec(GetCodecForFloatVectorFallbackTest())))
            {
                for (int i = 0; i < numVectors; i++)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    doc.Add(new KnnFloatVectorField(vectorFieldName, vectors[i], similarityFunction));
                    w.AddDocument(doc);
                }
            }

            SimulateEmptyRawVectors(dir);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                if (r is CodecReader codecReader)
                {
                    KnnVectorsReader knnVectorsReader = codecReader.GetVectorReader();
                    knnVectorsReader = knnVectorsReader.UnwrapReaderForField(vectorFieldName);
                    FloatVectorValues floatVectorValues = knnVectorsReader.GetFloatVectorValues(vectorFieldName);
                    if (floatVectorValues.Size() > 0)
                    {
                        KnnVectorValues.DocIndexIterator iter = floatVectorValues.GetEnumerator();
                        for (int docId = iter.NextDoc(); docId != NO_MORE_DOCS; docId = iter.NextDoc())
                        {
                            float[] dequantizedVector = floatVectorValues.VectorValue(iter.Index());
                            float mae = 0;
                            for (int i = 0; i < dim; i++)
                            {
                                mae += Math.Abs(dequantizedVector[i] - vectors[docId][i]);
                            }

                            mae /= dim;
                            AssertTrue("bits: " + GetQuantizationBits() + " mae: " + mae + " > eps: " + eps, mae <= eps);
                        }
                    }
                    else
                    {
                        Fail("floatVectorValues size should be non zero");
                    }
                }
                else
                {
                    Fail("reader is not CodecReader");
                }
            }
        }
    }

    /// <summary>
    /// Tests that dropping the raw full-precision vectors does not change scoring. {@link
    /// FloatVectorValues#scorer(float[])} is documented to score against the quantized vectors when
    /// the underlying format quantizes, so a quantized index must produce identical scores before and
    /// after its raw vector file is emptied.
    /// </summary>
    public virtual void TestScoresUnchangedWithEmptyRawVectors()
    {
        AssumeTrue("Test only applies to scalar quantized formats", SupportsFloatVectorFallback());

        string vectorFieldName = "vec1";
        int numVectors = 1 + Random().NextInt(50);
        int dim = Random().NextInt(64) + 1;
        if (dim % 2 == 1)
        {
            dim++;
        }

        VectorSimilarityFunction similarityFunction = RandomSimilarity();
        IList<float[]> vectors = GetRandomFloatVector(numVectors, dim, false);
        float[] query = GetRandomFloatVector(1, dim, false)[0];

        using (BaseDirectoryWrapper dir = NewDirectory())
        {
            // The raw vector file is emptied below, which CheckIndex rightly rejects.
            dir.SetCheckIndexOnClose(false);

            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMaxBufferedDocs(numVectors + 1).SetRAMBufferSizeMB(Lucene.Index.IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NoMergePolicy.INSTANCE).SetUseCompoundFile(false).SetCodec(GetCodecForFloatVectorFallbackTest())))
            {
                for (int i = 0; i < numVectors; i++)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    doc.Add(new KnnFloatVectorField(vectorFieldName, vectors[i], similarityFunction));
                    w.AddDocument(doc);
                }
            }

            // Scores while the raw full-precision vectors are still present.
            Dictionary<int, float> expectedScores = ScoreAllDocs(dir, vectorFieldName, query);
            AssertEquals("expected every document to be scored", numVectors, expectedScores.Count);

            SimulateEmptyRawVectors(dir);

            // Both reads are expected to score against the same quantized vectors, so the scores must
            // match exactly rather than merely within a quantization-error tolerance.
            Dictionary<int, float> actualScores = ScoreAllDocs(dir, vectorFieldName, query);
            AssertEquals(expectedScores.KeySet(), actualScores.KeySet());
            foreach (KeyValuePair<int, float> entry in expectedScores.EntrySet())
            {
                AssertEquals("score changed for doc " + entry.Key + " after dropping raw vectors", entry.Value, actualScores[entry.Key], 0F);
            }
        }
    }

    /// <summary>
    /// Scores every document holding a vector for {@code field} against {@code query}, keyed by doc
    /// id. Keying by doc id rather than ordinal keeps the comparison meaningful even when a different
    /// {@link FloatVectorValues} implementation backs the iterator.
    /// </summary>
    private Dictionary<int, float> ScoreAllDocs(Lucene.Store.Directory dir, string field, float[] query)
    {
        Dictionary<int, float> scores = new Dictionary<int, float>();
        using (IndexReader reader = DirectoryReader.Open(dir))
        {
            LeafReader leafReader = GetOnlyLeafReader(reader);
            if (leafReader is CodecReader codecReader)
            {
                KnnVectorsReader knnVectorsReader = codecReader.GetVectorReader().UnwrapReaderForField(field);
                FloatVectorValues floatVectorValues = knnVectorsReader.GetFloatVectorValues(field);
                AssertNotNull(floatVectorValues);
                VectorScorer scorer = floatVectorValues.Scorer(query);
                AssertNotNull(scorer);
                DocIdSetIterator iterator = scorer.GetEnumerator();
                for (int doc = iterator.NextDoc(); doc != NO_MORE_DOCS; doc = iterator.NextDoc())
                {
                    scores.Put(doc, scorer.Score());
                }
            }
            else
            {
                Fail("reader is not CodecReader");
            }
        }

        return scores;
    }

    /// <summary>
    /// Simulates empty raw vectors by modifying index files. Override in codecs that support
    /// FloatVector fallback.
    /// </summary>
    protected virtual void SimulateEmptyRawVectors(Lucene.Store.Directory dir)
    {
        throw new Exception("simulateEmptyRawVectors must be implemented by codecs that support FloatVector fallback");
    }

    public virtual void TestMismatchedFields()
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        Lucene.Index.IndexWriter w1 = new Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig());
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new KnnFloatVectorField("float", new float[] { 1F, 2F }));
        doc.Add(new KnnByteVectorField("byte", new byte[] { 42 }));
        w1.AddDocument(doc);
        Lucene.Store.Directory dir2 = NewDirectory();
        Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig().SetMergeScheduler(new SerialMergeScheduler()));
        w2.AddDocument(doc);
        w2.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w1);
        w1.Dispose();
        w2.AddIndexes(new MismatchedCodecReader((CodecReader)(GetOnlyLeafReader(reader)), Random()));
        reader.Dispose();
        w2.ForceMerge(1);
        reader = DirectoryReader.Open(w2);
        w2.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        ByteVectorValues byteVectors = leafReader.GetByteVectorValues("byte");
        AssertNotNull(byteVectors);
        KnnVectorValues.DocIndexIterator iter = byteVectors.GetEnumerator();
        AssertEquals(0, iter.NextDoc());
        AssertArrayEquals(new byte[] { 42 }, byteVectors.VectorValue(0));
        AssertEquals(1, iter.NextDoc());
        AssertArrayEquals(new byte[] { 42 }, byteVectors.VectorValue(1));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iter.NextDoc());
        FloatVectorValues floatVectors = leafReader.GetFloatVectorValues("float");
        AssertNotNull(floatVectors);
        iter = floatVectors.GetEnumerator();
        AssertEquals(0, iter.NextDoc());
        float[] vector = floatVectors.VectorValue(0);
        AssertEquals(2, vector.Length);
        AssertEquals(1F, vector[0], 0F);
        AssertEquals(2F, vector[1], 0F);
        AssertEquals(1, iter.NextDoc());
        vector = floatVectors.VectorValue(1);
        AssertEquals(2, vector.Length);
        AssertEquals(1F, vector[0], 0F);
        AssertEquals(2F, vector[1], 0F);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iter.NextDoc());
        IOUtils.Dispose(reader, w2, dir1, dir2);
    }

    /// <summary>
    /// Test that the query is a viable approximation to exact search. This test is designed to uncover
    /// gross failures only, not to represent the true expected recall.
    ///
    /// <p>TODO: this test is incredibly slow
    /// </summary>
    [Nightly]
    public virtual void TestRecall()
    {
        VectorSimilarityFunction[] functions = new[]
        {
            VectorSimilarityFunction.EUCLIDEAN,
            VectorSimilarityFunction.COSINE,
            VectorSimilarityFunction.DOT_PRODUCT,
            VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT
        };
        foreach (VectorSimilarityFunction similarity in functions)
        {
            AssertRecall(similarity, 0.5, 1.0);
        }
    }

    protected virtual void AssertRecall(VectorSimilarityFunction similarity, double min, double max)
    {
        int dim = 16;
        int recalled = 0;
        using (Lucene.Store.Directory indexStore = GetKnownIndexStore("field", dim, similarity))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            float[] queryEmbedding = new float[dim];
            // indexed 379 lines from LICENSE.txt
            // indexed 157 lines from NOTICE.txt
            int topK = 10;
            int efSearch = 25;
            int numQueries = 526;
            string[] testQueries = new[]
            {
                "Apache Lucene",
                "Apache License",
                "TERMS AND CONDITIONS",
                "Copyright 2001",
                "Permission is hereby",
                "Copyright © 2003",
                "The dictionary comes from Morfologik project",
                "The levenshtein automata tables"
            };
            foreach (string queryString in testQueries)
            {
                ComputeLineEmbedding(queryString, queryEmbedding);
                // gather exact results first
                Query exactQuery = BuildExactKnnQuery("field", queryEmbedding, 10000);
                // Same for exact search
                AssertEquals(numQueries, searcher.Count(exactQuery));
                KnnFloatVectorQuery query = new KnnFloatVectorQuery("field", queryEmbedding, efSearch);
                // Expect some results without timeout
                AssertEquals(efSearch, searcher.Count(query));
                TopDocs results = searcher.Search(query, topK);
                HashSet<int> resultDocs = new HashSet<int>();
                int i = 0;
                foreach (ScoreDoc scoreDoc in results.scoreDocs)
                {
                    if (VERBOSE)
                    {
                        JavaSystem.@out.Println("result " + i++ + ": " + reader.StoredFields().Document(scoreDoc.doc) + " " + scoreDoc);
                    }

                    resultDocs.Add(scoreDoc.doc);
                }

                TopDocs expected = searcher.Search(exactQuery, topK);
                i = 0;
                foreach (ScoreDoc scoreDoc in expected.scoreDocs)
                {
                    if (VERBOSE)
                    {
                        JavaSystem.@out.Println("expected " + i++ + ": " + reader.StoredFields().Document(scoreDoc.doc) + " " + scoreDoc);
                    }

                    if (resultDocs.Contains(scoreDoc.doc))
                    {
                        ++recalled;
                    }
                }
            }

            int totalResults = testQueries.Length * topK;
            AssertTrue("codec: " + GetCodec() + "Average recall for " + similarity + " should be at least " + (totalResults * min) + " / " + totalResults + ", got " + recalled, recalled >= (int)((totalResults * min)));
            AssertTrue("Average recall for " + similarity + " should be no more than " + (totalResults * max) + " / " + totalResults + ", got " + recalled, recalled <= (int)((totalResults * max)));
        }
    }

    /// <summary>
    /// Creates a new directory and adds documents with the given vectors as kNN vector fields
    /// </summary>
    internal virtual Lucene.Store.Directory GetKnownIndexStore(string field, int dimension, VectorSimilarityFunction vectorSimilarityFunction)
    {
        Lucene.Store.Directory indexStore = NewDirectory(Random());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(indexStore, NewIndexWriterConfig());
        float[] scratch = new float[dimension];
        HashSet<string> seen = new HashSet<string>(578);
        foreach (string file in new[] { "LICENSE.txt", "NOTICE.txt" })
        {
            using (System.IO.Stream @in = typeof(BaseKnnVectorsFormatTestCase).GetResourceAsStream(file))
            using (System.IO.StreamReader reader = new System.IO.StreamReader(@in, Encoding.UTF8))
            {
                string line;
                int lineNo = -1;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Strip();
                    if (line.IsEmpty())
                    {
                        continue;
                    }

                    if (seen.Add(line) == false)
                    {
                        continue;
                    }

                    ++lineNo;
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    doc.Add(new KnnFloatVectorField(field, ComputeLineEmbedding(line, scratch), vectorSimilarityFunction));
                    doc.Add(new StoredField("text", line));
                    doc.Add(new StringField("id", file + "." + lineNo, Field.Store.YES));
                    writer.AddDocument(doc);
                    if (Random().NextBoolean())
                    {
                        // Add some documents without a vector
                        AddDocuments(writer, "id" + lineNo + ".", RandomNumbers.RandomIntBetween(Random(), 1, 5));
                    }
                } // System.out.println("indexed " + (lineNo + 1) + " lines from " + file);
            }
        }

        // Add some documents without a vector nor an id
        AddDocuments(writer, null, 5);
        writer.Dispose();
        return indexStore;
    }

    private float[] ComputeLineEmbedding(string line, float[] vector)
    {
        Arrays.Fill(vector, 0);
        int i = 0;
        for (; i < line.Length; i++)
        {
            char c = line.CharAt(i);
            vector[i % vector.Length] += c / ((float)((i + 1)) / vector.Length);
        }

        // keep encoding the line to repeatably fill the vector if the line is very short
        for (; i < vector.Length; i++)
        {
            char c = line.CharAt(i % line.Length);
            vector[i % vector.Length] += c / ((float)((i + 1)) / vector.Length);
        }

        VectorUtil.L2normalize(vector, false);
        return vector;
    }

    private void AddDocuments(Lucene.Index.IndexWriter writer, string idBase, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("other", "value", Field.Store.NO));
            if (idBase != null)
            {
                doc.Add(new StringField("id", idBase + i, Field.Store.YES));
            }

            writer.AddDocument(doc);
        }
    }

    protected virtual void AssertOffHeapByteSize(LeafReader r, string fieldName)
    {
        var fieldInfo = r.GetFieldInfos().FieldInfo(fieldName);
        if (r is CodecReader codecReader)
        {
            KnnVectorsReader knnVectorsReader = codecReader.GetVectorReader();
            knnVectorsReader = knnVectorsReader.UnwrapReaderForField(fieldName);
            var offHeap = knnVectorsReader.GetOffHeapByteSize(fieldInfo);
            long totalByteSize = offHeap.Values().Sum();
            if (knnVectorsReader is SimpleTextKnnVectorsReader)
            {
                // all vectors are in memory
                AssertEquals(0L, offHeap.Count);
                AssertEquals(0L, totalByteSize);
            }
            else
            {
                if (GetNumVectors(knnVectorsReader, fieldInfo) == 0)
                {
                    AssertEquals(0L, totalByteSize);
                }
                else
                {
                    AssertTrue(totalByteSize > 0);
                    AssertTrue(offHeap["vec"] > 0L);
                    if (HasHNSW(knnVectorsReader, fieldInfo))
                    {
                        AssertTrue(offHeap["vex"] > 0L);
                        long? quant = offHeap.TryGetValue("veq", out long veq) ? veq : offHeap.TryGetValue("veb", out long veb) ? veb : null;
                        AssertTrue(quant == null || quant > 0L);
                    }
                    else
                    {
                        AssertTrue(!offHeap.TryGetValue("vex", out long vex) || vex == 0);
                    }

                    if (HasQuantized(knnVectorsReader, fieldInfo))
                    {
                        long? quant = offHeap.TryGetValue("veq", out long veq) ? veq : offHeap.TryGetValue("veb", out long veb) ? veb : null;
                        AssertTrue(quant > 0L);
                    }
                }
            }
        }
        else
        {
            throw new InvalidOperationException("unexpected:" + r.GetType());
        }
    }

    protected static int GetNumVectors(KnnVectorsReader reader, FieldInfo fieldInfo)
    {
        return reader.GetVectorCount(fieldInfo);
    }

    protected virtual void AssertVectorCountMatchesVectorValuesSize(LeafReader leafReader)
    {
        if (leafReader is CodecReader codecReader)
        {
            AssertVectorCountMatchesVectorValuesSize(codecReader);
        }
    }

    protected virtual void AssertVectorCountMatchesVectorValuesSize(CodecReader codecReader)
    {
        KnnVectorsReader vectorsReader = codecReader.GetVectorReader();
        foreach (FieldInfo fieldInfo in codecReader.GetFieldInfos())
        {
            if (fieldInfo.GetVectorDimension() <= 0)
            {
                continue;
            }

            int expected = CountVectorsFromValues(codecReader, fieldInfo);
            AssertEquals("wrapper vector count for field=" + fieldInfo.name, expected, vectorsReader.GetVectorCount(fieldInfo));
            AssertEquals("format vector count for field=" + fieldInfo.name, expected, vectorsReader.UnwrapReaderForField(fieldInfo.name).GetVectorCount(fieldInfo));
        }
    }

    private static int CountVectorsFromValues(LeafReader leafReader, FieldInfo fieldInfo)
    {
        switch (fieldInfo.GetVectorEncoding())
        {
            case BYTE:
                {
                    ByteVectorValues values = leafReader.GetByteVectorValues(fieldInfo.name);
                    return values != null ? values.Size() : 0;
                }

                break;
            case FLOAT16:
                {
                    Float16VectorValues values = leafReader.GetFloat16VectorValues(fieldInfo.name);
                    return values != null ? values.Size() : 0;
                }

                break;
            case FLOAT32:
                {
                    FloatVectorValues values = leafReader.GetFloatVectorValues(fieldInfo.name);
                    return values != null ? values.Size() : 0;
                }

                break;
            default:
                throw new InvalidOperationException();
        }
    }

    internal static bool HasQuantized(KnnVectorsReader knnVectorsReader, FieldInfo fieldInfo)
    {
        if (fieldInfo.GetVectorEncoding() == VectorEncoding.BYTE)
        {
            // byte vectors are never auto-quantized
            return false;
        }

        if (knnVectorsReader is AssertingKnnVectorsFormat.AssertingKnnVectorsReader assertingReader)
        {
            knnVectorsReader = assertingReader.@delegate;
        }

        if (knnVectorsReader is QuantizedVectorsReader quantReader)
        {
            return quantReader.GetQuantizedVectorValues(fieldInfo.name) != null;
        }

        string name = knnVectorsReader.GetType().GetSimpleName().ToLowerCase(Locale.ROOT);
        return name.Contains("quantized");
    }

    protected static bool HasHNSW(KnnVectorsReader knnVectorsReader, FieldInfo fieldInfo)
    {
        if (knnVectorsReader is AssertingKnnVectorsFormat.AssertingKnnVectorsReader assertingReader)
        {
            knnVectorsReader = assertingReader.@delegate;
        }

        if (knnVectorsReader is HnswGraphProvider graphProvider)
        {
            return graphProvider.GetGraph(fieldInfo.name) != null && graphProvider.GetGraph(fieldInfo.name).Size() > 0;
        }

        string name = knnVectorsReader.GetType().GetSimpleName().ToLowerCase(Locale.ROOT);
        return name.Contains("hnsw");
    }

    public virtual void TestMergeOffHeapByteSizeMaps()
    {
        Dictionary<string, long> map1 = Map.Of("a", 0L, "b", 1L, "c", 100L);
        Dictionary<string, long> map2 = Map.Of("b", 2L, "c", 5L, "d", 101L, "e", 6L);
        var r = KnnVectorsReader.MergeOffHeapByteSizeMaps(map1, map2);
        AssertEquals(r.Count, 5);
        AssertEquals(0L, (long)(r["a"]));
        AssertEquals(3L, (long)(r["b"]));
        AssertEquals(105L, (long)(r["c"]));
        AssertEquals(101L, (long)(r["d"]));
        AssertEquals(6L, (long)(r["e"]));
    }

    private static Query BuildExactKnnQuery(string fieldName, float[] queryVector, int totalDocs)
    {
        return new AnonymousKnnFloatVectorQuery(fieldName, queryVector, totalDocs);
    }

    private sealed class AnonymousKnnFloatVectorQuery : KnnFloatVectorQuery
    {
        public override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, KnnCollectorManager knnCollectorManager)
        {
            return ExactSearch(context, DocIdSetIterator.All(totalDocs), null);
        }

        private readonly string fieldName;
        private readonly float[] queryVector;
        private readonly int totalDocs;
        public AnonymousKnnFloatVectorQuery(string fieldName, float[] queryVector, int totalDocs) : base(fieldName, queryVector, totalDocs)
        {
            this.fieldName = fieldName;
            this.queryVector = queryVector;
            this.totalDocs = totalDocs;
        }
    }
}
