using static Org.Apache.Lucene.Codecs.Lucene99.OffHeapQuantizedByteVectorValues;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Perfield;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene99;
public class TestLucene99ScalarQuantizedVectorScorer : LuceneTestCase
{
    private static Codec GetCodec(int bits, bool compress)
    {
        return new AnonymousLucene99Codec(bits, compress);
    }

    private sealed class AnonymousLucene99Codec : Lucene99Codec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return new Lucene99HnswScalarQuantizedVectorsFormat(Lucene99HnswVectorsFormat.DEFAULT_MAX_CONN, Lucene99HnswVectorsFormat.DEFAULT_BEAM_WIDTH, 1, bits, compress, 0F, null);
        }

        private readonly int bits;
        private readonly bool compress;
        public AnonymousLucene99Codec(int bits, bool compress)
        {
            this.bits = bits;
            this.compress = compress;
        }
    }

    public virtual void TestNonZeroScores()
    {
        foreach (int bits in new int[]
        {
            4,
            7
        }

        )
        {
            foreach (bool compress in new bool[]
            {
                true,
                false
            }

            )
            {
                VectorNonZeroScoringTest(bits, compress);
            }
        }
    }

    private void VectorNonZeroScoringTest(int bits, bool compress)
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            // keep vecs `0` so dot product is `0`
            byte[] vec1 = new byte[32];
            byte[] vec2 = new byte[32];
            if (compress && bits == 4)
            {
                byte[] vec1Compressed = new byte[16];
                byte[] vec2Compressed = new byte[16];
                CompressBytes(vec1, vec1Compressed);
                CompressBytes(vec2, vec2Compressed);
                vec1 = vec1Compressed;
                vec2 = vec2Compressed;
            }

            string fileName = GetTestName() + "-32";
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                // ensure negative values that need to be snapped to `0`
                var negativeOffset = FloatToByteArray(-50F);
                byte[] bytes = Concat(vec1, negativeOffset, vec2, negativeOffset);
                @out.WriteBytes(bytes, 0, bytes.Length);
            }

            ScalarQuantizer scalarQuantizer = new ScalarQuantizer(0.1F, 0.9F, (byte)(bits));
            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                Lucene99ScalarQuantizedVectorScorer scorer = new Lucene99ScalarQuantizedVectorScorer(new DefaultFlatVectorScorer());
                RandomAccessQuantizedByteVectorValues values = new AnonymousRandomAccessQuantizedByteVectorValues(compress, bits, scalarQuantizer);
                float[] queryVector = new float[32];
                for (int i = 0; i < 32; i++)
                {
                    queryVector[i] = i * 0.1F;
                }

                foreach (VectorSimilarityFunction function in VectorSimilarityFunction.Values())
                {
                    RandomVectorScorer randomScorer = scorer.GetRandomVectorScorer(function, values, queryVector);
                    AssertTrue(randomScorer.Score(0) >= 0F);
                    AssertTrue(randomScorer.Score(1) >= 0F);
                }
            }
        }
    }

    private sealed class AnonymousRandomAccessQuantizedByteVectorValues : RandomAccessQuantizedByteVectorValues
    {
        public int Dimension()
        {
            return 32;
        }

        public int GetVectorByteLength()
        {
            return compress && bits == 4 ? 16 : 32;
        }

        public int Size()
        {
            return 2;
        }

        public byte[] VectorValue(int ord)
        {
            return new byte[32];
        }

        public float GetScoreCorrectionConstant(int ord)
        {
            return -50;
        }

        public RandomAccessQuantizedByteVectorValues Copy()
        {
            return this;
        }

        public IndexInput GetSlice()
        {
            return @in;
        }

        public ScalarQuantizer GetScalarQuantizer()
        {
            return scalarQuantizer;
        }

        Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Bytes Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Bytes.Copy()
        {
            return Copy();
        }

        Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Copy()
        {
            return Copy();
        }

        private readonly bool compress;
        private readonly int bits;
        private readonly ScalarQuantizer scalarQuantizer;
        public AnonymousRandomAccessQuantizedByteVectorValues(bool compress, int bits, ScalarQuantizer scalarQuantizer)
        {
            this.compress = compress;
            this.bits = bits;
            this.scalarQuantizer = scalarQuantizer;
        }
    }

    public virtual void TestScoringCompressedInt4()
    {
        VectorScoringTest(4, true);
    }

    public virtual void TestScoringUncompressedInt4()
    {
        VectorScoringTest(4, false);
    }

    public virtual void TestScoringInt7()
    {
        VectorScoringTest(7, Random().NextBoolean());
    }

    private void VectorScoringTest(int bits, bool compress)
    {
        float[][] storedVectors = new float[10][];
        int numVectors = 10;
        int vectorDimensions = Random().NextInt(10) + 4;
        if (bits == 4 && vectorDimensions % 2 == 1)
        {
            vectorDimensions++;
        }

        for (int i = 0; i < numVectors; i++)
        {
            float[] vector = new float[vectorDimensions];
            for (int j = 0; j < vectorDimensions; j++)
            {
                vector[j] = i + j;
            }

            VectorUtil.L2normalize(vector);
            storedVectors[i] = vector;
        }

        // create lucene directory with codec
        foreach (VectorSimilarityFunction similarityFunction in new VectorSimilarityFunction[]
        {
            VectorSimilarityFunction.DOT_PRODUCT,
            VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT,
            VectorSimilarityFunction.EUCLIDEAN
        }

        )
        {
            using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
            {
                IndexVectors(dir, storedVectors, similarityFunction, bits, compress);
                using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    LeafReader leafReader = reader.Leaves()[0].Reader();
                    float[] vector = new float[vectorDimensions];
                    for (int i = 0; i < vectorDimensions; i++)
                    {
                        vector[i] = i + 1;
                    }

                    VectorUtil.L2normalize(vector);
                    RandomVectorScorer randomScorer = GetRandomVectorScorer(similarityFunction, leafReader, vector);
                    float[] rawScores = new float[10];
                    for (int i = 0; i < 10; i++)
                    {
                        rawScores[i] = similarityFunction.Compare(vector, storedVectors[i]);
                    }

                    for (int i = 0; i < 10; i++)
                    {
                        AssertEquals(similarityFunction.ToString(), rawScores[i], randomScorer.Score(i), 0.05F);
                    }
                }
            }
        }
    }

    private RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction function, LeafReader leafReader, float[] vector)
    {
        if (leafReader is CodecReader codecReader)
        {
            KnnVectorsReader format = codecReader.GetVectorReader();
            if (format is PerFieldKnnVectorsFormat.FieldsReader perFieldFormat)
            {
                format = perFieldFormat.GetFieldReader("field");
            }

            if (format is Lucene99HnswVectorsReader hnswFormat)
            {
                OffHeapQuantizedByteVectorValues quantizedByteVectorReader = (OffHeapQuantizedByteVectorValues)(hnswFormat.GetQuantizedVectorValues("field"));
                return new Lucene99ScalarQuantizedVectorScorer(new DefaultFlatVectorScorer()).GetRandomVectorScorer(function, quantizedByteVectorReader, vector);
            }
        }

        throw new ArgumentException("Unsupported reader");
    }

    private static void IndexVectors(Org.Apache.Lucene.Store.Directory dir, float[][] vectors, VectorSimilarityFunction function, int bits, bool compress)
    {
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(bits, compress))))
        {
            for (int i = 0; i < vectors.Length; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                if (Random().NextBoolean())
                {
                    // index a document without a vector
                    writer.AddDocument(doc);
                }

                writer.AddDocument(doc);
                doc.Add(new KnnFloatVectorField("field", vectors[i], function));
                writer.AddDocument(doc);
            }

            writer.Commit();
            writer.ForceMerge(1);
        }
    }

    public virtual void TestSingleVectorPerSegmentCosine()
    {
        TestSingleVectorPerSegment(VectorSimilarityFunction.COSINE);
    }

    public virtual void TestSingleVectorPerSegmentDot()
    {
        TestSingleVectorPerSegment(VectorSimilarityFunction.DOT_PRODUCT);
    }

    public virtual void TestSingleVectorPerSegmentEuclidean()
    {
        TestSingleVectorPerSegment(VectorSimilarityFunction.EUCLIDEAN);
    }

    public virtual void TestSingleVectorPerSegmentMIP()
    {
        TestSingleVectorPerSegment(VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT);
    }

    private void TestSingleVectorPerSegment(VectorSimilarityFunction sim)
    {
        var codec = GetCodec(7, false);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(codec)))
            {
                Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
                doc2.Add(new KnnFloatVectorField("field", new float[] { 0.8F, 0.6F }, sim));
                doc2.Add(NewTextField("id", "A", Field.Store.YES));
                writer.AddDocument(doc2);
                writer.Commit();
                Org.Apache.Lucene.Document.Document doc1 = new Org.Apache.Lucene.Document.Document();
                doc1.Add(new KnnFloatVectorField("field", new float[] { 0.6F, 0.8F }, sim));
                doc1.Add(NewTextField("id", "B", Field.Store.YES));
                writer.AddDocument(doc1);
                writer.Commit();
                Org.Apache.Lucene.Document.Document doc3 = new Org.Apache.Lucene.Document.Document();
                doc3.Add(new KnnFloatVectorField("field", new float[] { -0.6F, -0.8F }, sim));
                doc3.Add(NewTextField("id", "C", Field.Store.YES));
                writer.AddDocument(doc3);
                writer.Commit();
                writer.ForceMerge(1);
            }

            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                LeafReader leafReader = GetOnlyLeafReader(reader);
                StoredFields storedFields = reader.StoredFields();
                float[] queryVector = new float[]
                {
                    0.6F,
                    0.8F
                };
                var hits = leafReader.SearchNearestVectors("field", queryVector, 3, null, 100);
                AssertEquals(hits.scoreDocs.Length, 3);
                AssertEquals("B", storedFields.Document(hits.scoreDocs[0].doc)["id"]);
                AssertEquals("A", storedFields.Document(hits.scoreDocs[1].doc)["id"]);
                AssertEquals("C", storedFields.Document(hits.scoreDocs[2].doc)["id"]);
            }
        }
    }

    private static byte[] FloatToByteArray(float value)
    {
        return ByteBuffer.Allocate(4).Order(ByteOrder.LITTLE_ENDIAN).PutFloat(value).Array();
    }

    private static byte[] Concat(params byte[] arrays)
    {
        using (System.IO.MemoryStream baos = new System.IO.MemoryStream())
        {
            foreach (var ba in arrays)
            {
                baos.Write(ba);
            }

            return baos.ToByteArray();
        }
    }
}