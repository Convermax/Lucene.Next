using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene100;
using Org.Apache.Lucene.Codecs.Perfield;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Quantization;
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

namespace Org.Apache.Lucene.Codecs.Lucene99;
public class TestLucene99HnswQuantizedVectorsFormat : BaseKnnVectorsFormatTestCase
{
    internal KnnVectorsFormat format;
    internal float confidenceInterval;
    internal int bits;
    public override void SetUp()
    {
        bits = Random().NextBoolean() ? 4 : 7;
        confidenceInterval = Random().NextBoolean() ? Random().NextFloat(0.90F, 1.0F) : null;
        if (Random().NextBoolean())
        {
            confidenceInterval = 0F;
        }

        format = GetKnnFormat(bits);
        base.SetUp();
    }

    protected override Codec GetCodec()
    {
        return new AnonymousLucene100Codec(this);
    }

    private sealed class AnonymousLucene100Codec : Lucene100Codec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return this.pclass.format;
        }

        private readonly TestLucene99HnswQuantizedVectorsFormat pclass;
        public AnonymousLucene100Codec(TestLucene99HnswQuantizedVectorsFormat pclass)
        {
            this.pclass = pclass;
        }
    }

    private KnnVectorsFormat GetKnnFormat(int bits)
    {
        return new Lucene99HnswScalarQuantizedVectorsFormat(Lucene99HnswVectorsFormat.DEFAULT_MAX_CONN, Lucene99HnswVectorsFormat.DEFAULT_BEAM_WIDTH, 1, bits, bits == 4 ? Random().NextBoolean() : false, confidenceInterval, null);
    }

    // verifies it's fine to change your mind on the number of bits quantization you want for the same
    // field in the same index by changing up the Codec.  This is allowed because at merge time we
    // requantize the vectors.
    public virtual void TestMixedQuantizedBits()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            // add first vector using 4 bit quantization, then close index:
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(new AnonymousLucene100Codec1())))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new KnnFloatVectorField("f", new float[] { 0.6F, 0.8F }, VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            // create another writer using 7 bit quantization and add 2nd vector
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(new AnonymousLucene100Codec2())))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new KnnFloatVectorField("f", new float[] { 0.8F, 0.6F }, VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
                w.ForceMerge(1);
            }

            // confirm searching works: we find both vectors
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                KnnFloatVectorQuery q = new KnnFloatVectorQuery("f", new float[] { 0.7F, 0.7F }, 10);
                TopDocs topDocs = searcher.Search(q, 100);
                AssertEquals(2, topDocs.totalHits.Value());
            }
        }
    }

    private sealed class AnonymousLucene100Codec1 : Lucene100Codec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return this.pclass.GetKnnFormat(4);
        }
    }

    private sealed class AnonymousLucene100Codec2 : Lucene100Codec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return this.pclass.GetKnnFormat(7);
        }
    }

    // verifies you can change your mind and enable quantization on a previously indexed vector field
    // without quantization
    public virtual void TestMixedQuantizedUnQuantized()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            // add first vector using no quantization
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(new AnonymousLucene100Codec3())))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new KnnFloatVectorField("f", new float[] { 0.6F, 0.8F }, VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            // create another writer using (7 bit) quantization and add 2nd vector
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(new AnonymousLucene100Codec4())))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new KnnFloatVectorField("f", new float[] { 0.8F, 0.6F }, VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
                w.ForceMerge(1);
            }

            // confirm searching works: we find both vectors
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                KnnFloatVectorQuery q = new KnnFloatVectorQuery("f", new float[] { 0.7F, 0.7F }, 10);
                TopDocs topDocs = searcher.Search(q, 100);
                AssertEquals(2, topDocs.totalHits.Value());
            }
        }
    }

    private sealed class AnonymousLucene100Codec3 : Lucene100Codec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return new Lucene99HnswVectorsFormat();
        }
    }

    private sealed class AnonymousLucene100Codec4 : Lucene100Codec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return this.pclass.GetKnnFormat(7);
        }
    }

    public virtual void TestQuantizationScoringEdgeCase()
    {
        float[][] vectors = new float[][]
        {
            new[]
            {
                0.6F,
                0.8F
            },
            new[]
            {
                0.8F,
                0.6F
            },
            new[]
            {
                -0.6F,
                -0.8F
            }
        };
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(new AnonymousLucene100Codec5())))
        {
            foreach (float[] vector in vectors)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new KnnFloatVectorField("f", vector, VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
                w.Commit();
            }

            w.ForceMerge(1);
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                TopKnnCollector topKnnCollector = new TopKnnCollector(5, int.MaxValue);
                r.SearchNearestVectors("f", new float[] { 0.6F, 0.8F }, topKnnCollector, null);
                TopDocs topDocs = topKnnCollector.TopDocs();
                AssertEquals(3, topDocs.totalHits.Value());
                foreach (ScoreDoc scoreDoc in topDocs.scoreDocs)
                {
                    AssertTrue(scoreDoc.score >= 0F);
                }
            }
        }
    }

    private sealed class AnonymousLucene100Codec5 : Lucene100Codec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return new Lucene99HnswScalarQuantizedVectorsFormat(16, 100, 1, (byte)(7), false, 0.9F, null);
        }
    }

    public virtual void TestQuantizedVectorsWriteAndRead()
    {
        int numVectors = 1 + Random().NextInt(50);
        VectorSimilarityFunction similarityFunction = RandomSimilarity();
        int dim = Random().NextInt(64) + 1;
        if (dim % 2 == 1)
        {
            dim++;
        }

        IList<float[]> vectors = new List(numVectors);
        for (int i = 0; i < numVectors; i++)
        {
            vectors.Add(RandomVector(dim));
        }

        FloatVectorValues toQuantize = new Lucene99ScalarQuantizedVectorsWriter.FloatVectorWrapper(vectors);
        ScalarQuantizer scalarQuantizer = Lucene99ScalarQuantizedVectorsWriter.BuildScalarQuantizer(toQuantize, numVectors, similarityFunction, confidenceInterval, (byte)(bits));
        float[] expectedCorrections = new float[numVectors];
        byte[][] expectedVectors = new byte[numVectors][];
        for (int i = 0; i < numVectors; i++)
        {
            float[] vector = vectors[i];
            if (similarityFunction == VectorSimilarityFunction.COSINE)
            {
                float[] copy = new float[vector.Length];
                Array.Copy(vector, 0, copy, 0, copy.Length);
                VectorUtil.L2normalize(copy);
                vector = copy;
            }

            expectedVectors[i] = new byte[dim];
            expectedCorrections[i] = scalarQuantizer.Quantize(vector, expectedVectors[i], similarityFunction);
        }

        float[] randomlyReusedVector = new float[dim];
        // create lucene directory with codec
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetMaxBufferedDocs(numVectors + 1).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            for (int i = 0; i < numVectors; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                // randomly reuse a vector, this ensures the underlying codec doesn't rely on the array
                // reference
                float[] v;
                if (Random().NextBoolean())
                {
                    Array.Copy(vectors[i], 0, randomlyReusedVector, 0, dim);
                    v = randomlyReusedVector;
                }
                else
                {
                    v = vectors[i];
                }

                doc.Add(new KnnFloatVectorField("f", v, similarityFunction));
                w.AddDocument(doc);
            }

            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                if (r is CodecReader codecReader)
                {
                    KnnVectorsReader knnVectorsReader = codecReader.GetVectorReader();
                    if (knnVectorsReader is PerFieldKnnVectorsFormat.FieldsReader fieldsReader)
                    {
                        knnVectorsReader = fieldsReader.GetFieldReader("f");
                    }

                    if (knnVectorsReader is Lucene99HnswVectorsReader hnswReader)
                    {
                        AssertNotNull(hnswReader.GetQuantizationState("f"));
                        QuantizedByteVectorValues quantizedByteVectorValues = hnswReader.GetQuantizedVectorValues("f");
                        for (int ord = 0; ord < quantizedByteVectorValues.Count(); ord++)
                        {
                            byte[] vector = quantizedByteVectorValues.VectorValue(ord);
                            float offset = quantizedByteVectorValues.GetScoreCorrectionConstant(ord);
                            for (int i = 0; i < dim; i++)
                            {
                                AssertEquals(vector[i], expectedVectors[ord][i]);
                            }

                            AssertEquals(offset, expectedCorrections[ord], 0.00001F);
                        }
                    }
                    else
                    {
                        Fail("reader is not Lucene99HnswVectorsReader");
                    }
                }
                else
                {
                    Fail("reader is not CodecReader");
                }
            }
        }
    }

    public virtual void TestToString()
    {
        FilterCodec customCodec = new AnonymousFilterCodec("foo", Codec.GetDefault());
        string expectedPattern = "Lucene99HnswScalarQuantizedVectorsFormat(name=Lucene99HnswScalarQuantizedVectorsFormat, maxConn=10, beamWidth=20, flatVectorFormat=Lucene99ScalarQuantizedVectorsFormat(name=Lucene99ScalarQuantizedVectorsFormat, confidenceInterval=0.9, bits=4, compress=false, flatVectorScorer=ScalarQuantizedVectorScorer(nonQuantizedDelegate=DefaultFlatVectorScorer()), rawVectorFormat=Lucene99FlatVectorsFormat(vectorsScorer=%s())))";
        var defaultScorer = Format(Locale.ROOT, expectedPattern, "DefaultFlatVectorScorer");
        var memSegScorer = Format(Locale.ROOT, expectedPattern, "Lucene99MemorySegmentFlatVectorsScorer");
        AssertThat(customCodec.KnnVectorsFormat().ToString(), Is(OneOf(defaultScorer, memSegScorer)));
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return new Lucene99HnswScalarQuantizedVectorsFormat(10, 20, 1, (byte)(4), false, 0.9F, null);
        }
    }

    public virtual void TestLimits()
    {
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(-1, 20)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(0, 20)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(20, 0)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(20, -1)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(512 + 1, 20)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(20, 3201)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(20, 100, 0, 7, false, 1.1F, null)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(20, 100, 0, -1, false, null, null)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(20, 100, 0, 5, false, null, null)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(20, 100, 0, 9, false, null, null)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(20, 100, 0, 7, false, 0.8F, null)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99HnswScalarQuantizedVectorsFormat(20, 100, 1, 7, false, null, new SameThreadExecutorService())));
    }

    // Ensures that all expected vector similarity functions are translatable
    // in the format.
    public virtual void TestVectorSimilarityFuncs()
    {
        // This does not necessarily have to be all similarity functions, but
        // differences should be considered carefully.
        var expectedValues = DummyArrays.Stream(VectorSimilarityFunction.Values()).ToList();
        AssertEquals(Lucene99HnswVectorsReader.SIMILARITY_FUNCTIONS, expectedValues);
    }
}
