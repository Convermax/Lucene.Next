using static Lucene.Index.VectorSimilarityFunction;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Codecs.Lucene99;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Quantization;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Codecs.Lucene104;
public class TestLucene104HnswScalarQuantizedVectorsFormat : BaseKnnVectorsFormatTestCase
{
    private KnnVectorsFormat format;
    private ScalarEncoding encoding;
    [Before]
    public override void SetUp()
    {
        var encodingValues = Enum.GetValues<ScalarEncoding>();
        encoding = encodingValues[Random().NextInt(encodingValues.Length)];
        format = new Lucene104HnswScalarQuantizedVectorsFormat(encoding, Lucene99HnswVectorsFormat.DEFAULT_MAX_CONN, Lucene99HnswVectorsFormat.DEFAULT_BEAM_WIDTH, 1, null);
        base.SetUp();
    }

    protected override Codec GetCodec()
    {
        return TestUtil.AlwaysKnnVectorsFormat(format);
    }

    public virtual void TestToString()
    {
        FilterCodec customCodec = new AnonymousFilterCodec("foo", Codec.GetDefault());
        string expectedPattern = "Lucene104HnswScalarQuantizedVectorsFormat(name=Lucene104HnswScalarQuantizedVectorsFormat," + " maxConn=10, beamWidth=20, tinySegmentsThreshold=100," + " flatVectorFormat=Lucene104ScalarQuantizedVectorsFormat(name=Lucene104ScalarQuantizedVectorsFormat," + " encoding=UNSIGNED_BYTE," + " flatVectorScorer=Lucene104ScalarQuantizedVectorScorer(nonQuantizedDelegate={0}())," + " rawVectorFormat=Lucene99FlatVectorsFormat(vectorsScorer={1}())))";
        var defaultScorer = String.Format(Locale.ROOT, expectedPattern, "DefaultFlatVectorScorer", "DefaultFlatVectorScorer");
        var memSegScorer = String.Format(Locale.ROOT, expectedPattern, "Lucene99MemorySegmentFlatVectorsScorer", "Lucene99MemorySegmentFlatVectorsScorer");
        AssertThat(customCodec.KnnVectorsFormat().ToString(), Is(OneOf(defaultScorer, memSegScorer)));
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        public AnonymousFilterCodec(string name, Codec @delegate) : base(name, @delegate)
        {
        }

        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.UNSIGNED_BYTE, 10, 20, 1, null);
        }
    }

    public virtual void TestSingleVectorCase()
    {
        float[] vector = RandomVector(Random().NextInt(12, 500));
        foreach (VectorSimilarityFunction similarityFunction in Enum.GetValues<VectorSimilarityFunction>())
        {
            using (Lucene.Store.Directory dir = NewDirectory())
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                float[] docVector = similarityFunction == VectorSimilarityFunction.DOT_PRODUCT ? VectorUtil.L2normalize(ArrayUtil.CopyArray(vector)) : vector;
                doc.Add(new KnnFloatVectorField("f", docVector, similarityFunction));
                w.AddDocument(doc);
                w.Commit();
                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    LeafReader r = GetOnlyLeafReader(reader);
                    FloatVectorValues vectorValues = r.GetFloatVectorValues("f");
                    KnnVectorValues.DocIndexIterator docIndexIterator = vectorValues.GetEnumerator();
                    if (!((vectorValues.Size() == 1)))
                        throw new InvalidOperationException("(vectorValues.Count==1)");
                    while (docIndexIterator.NextDoc() != NO_MORE_DOCS)
                    {
                        AssertArrayEquals(docVector, vectorValues.VectorValue(docIndexIterator.Index()), 0.00001F);
                    }

                    float[] randomVector = similarityFunction == VectorSimilarityFunction.DOT_PRODUCT ? RandomNormalizedVector(vector.Length) : RandomVector(vector.Length);
                    float trueScore = similarityFunction.Compare(docVector, randomVector);
                    TopDocs td = r.SearchNearestVectors("f", randomVector, 1, AcceptDocs.FromLiveDocs(null, r.MaxDoc()), int.MaxValue);
                    AssertEquals(1, td.totalHits.value);
                    AssertTrue(td.scoreDocs[0].score >= 0);
                    // When it's the only vector in a segment, the score should be very close to the true
                    // score
                    AssertEquals(trueScore, td.scoreDocs[0].score, 0.01F);
                }
            }
        }
    }

    public virtual void TestLimits()
    {
        ExpectThrows(typeof(ArgumentException), (() => new Lucene104HnswScalarQuantizedVectorsFormat(-1, 20)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene104HnswScalarQuantizedVectorsFormat(0, 20)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene104HnswScalarQuantizedVectorsFormat(20, 0)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene104HnswScalarQuantizedVectorsFormat(20, -1)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene104HnswScalarQuantizedVectorsFormat(512 + 1, 20)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene104HnswScalarQuantizedVectorsFormat(20, 3201)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.UNSIGNED_BYTE, 20, 100, 1, new SameThreadExecutorService())));
    }

    // Ensures that all expected vector similarity functions are translatable in the format.
    public virtual void TestVectorSimilarityFuncs()
    {
        // This does not necessarily have to be all similarity functions, but
        // differences should be considered carefully.
        var expectedValues = DummyArrays.Stream(Enum.GetValues<VectorSimilarityFunction>()).ToList();
        AssertEquals(Lucene99HnswVectorsReader.SIMILARITY_FUNCTIONS, expectedValues);
    }

    public virtual void TestSimpleOffHeapSize()
    {
        float[] vector = RandomVector(Random().NextInt(12, 500));
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new KnnFloatVectorField("f", vector, DOT_PRODUCT));
            w.AddDocument(doc);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                if (r is CodecReader codecReader)
                {
                    KnnVectorsReader knnVectorsReader = codecReader.GetVectorReader();
                    knnVectorsReader = knnVectorsReader.UnwrapReaderForField("f");
                    var fieldInfo = r.GetFieldInfos().FieldInfo("f");
                    var offHeap = knnVectorsReader.GetOffHeapByteSize(fieldInfo);
                    AssertEquals(vector.Length * sizeof(float), (long)(offHeap["vec"]));
                    AssertNotNull(offHeap["vex"]);
                    long corrections = sizeof(float) + sizeof(float) + sizeof(float) + sizeof(int);
                    long expected = encoding.GetDocPackedLength(fieldInfo.GetVectorDimension()) + corrections;
                    AssertEquals(expected, (long)(offHeap["veq"]));
                    AssertEquals(3, offHeap.Count);
                }
            }
        }
    }

    protected override bool SupportsFloatVectorFallback()
    {
        return false;
    }
}
