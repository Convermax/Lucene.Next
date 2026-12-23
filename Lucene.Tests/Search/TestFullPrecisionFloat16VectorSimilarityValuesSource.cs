using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Codecs;
using Lucene.Codecs.Lucene104;
using Lucene.Codecs.Lucene99;
using Lucene.Document;
using Lucene.Store;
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

namespace Lucene.Search;
public class TestFullPrecisionFloat16VectorSimilarityValuesSource : LuceneTestCase
{
    private Codec savedCodec;

    private static readonly string KNN_FIELD = "knnField";
    private static readonly int NUM_VECTORS = 100;
    private static readonly int VECTOR_DIMENSION = 8;

    internal KnnVectorsFormat format;
    internal int bits;

    [Before]
    public override void SetUp()
    {
        base.SetUp();
        bits = Random().NextBoolean() ? 4 : 8;
        format = GetKnnFormat(bits);
        savedCodec = Codec.GetDefault();
        Codec.SetDefault(GetCodec());
    }

    public override void TearDown()
    {
        Codec.SetDefault(savedCodec); // restore
        base.TearDown();
    }

    protected virtual Codec GetCodec()
    {
        return TestUtil.AlwaysKnnVectorsFormat(format);
    }

    private KnnVectorsFormat GetKnnFormat(int bits)
    {
        return new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncodingUtils.FromNumBits(bits), Lucene99HnswVectorsFormat.DEFAULT_MAX_CONN, Lucene99HnswVectorsFormat.DEFAULT_BEAM_WIDTH, 1, null);
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestFullPrecisionVectorSimilarityDVS()
    {
        IList<short[]> vectors = new List<short[]>();
        int numVectors = AtLeast(NUM_VECTORS);
        int numSegments = Random().NextInt(2, 10);
        VectorSimilarityFunction indexingSimilarityFunction = Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int id = 0;

            // index some 4 bit quantized vectors
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(GetKnnFormat(4)))))
            {
                for (int j = 0; j < numSegments; j++)
                {
                    for (int i = 0; i < numVectors; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        if (Random().NextInt(100) < 30)
                        {
                            // skip vector for some docs to create sparse vector field
                            doc.Add(new IntField("has_vector", 0, Field.Store.YES));
                        }
                        else
                        {
                            short[] vector = TestVectorUtil.RandomVectorFloat16(VECTOR_DIMENSION);
                            vectors.Add(vector);
                            doc.Add(new IntField("id", id++, Field.Store.YES));
                            doc.Add(new KnnFloat16VectorField(KNN_FIELD, vector, indexingSimilarityFunction));
                            doc.Add(new IntField("has_vector", 1, Field.Store.YES));
                        }

                        w.AddDocument(doc);
                        w.Flush();
                    }
                }
                // add a segment with no vectors
                for (int i = 0; i < 100; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new IntField("has_vector", 0, Field.Store.YES));
                    w.AddDocument(doc);
                }

                w.Flush();
            }

            // index some 8 bit quantized vectors
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(GetKnnFormat(8)))))
            {
                for (int j = 0; j < numSegments; j++)
                {
                    for (int i = 0; i < numVectors; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        if (Random().NextInt(100) < 30)
                        {
                            // skip vector for some docs to create sparse vector field
                            doc.Add(new IntField("has_vector", 0, Field.Store.YES));
                        }
                        else
                        {
                            short[] vector = TestVectorUtil.RandomVectorFloat16(VECTOR_DIMENSION);
                            vectors.Add(vector);
                            doc.Add(new IntField("id", id++, Field.Store.YES));
                            doc.Add(new KnnFloat16VectorField(KNN_FIELD, vector, indexingSimilarityFunction));
                            doc.Add(new IntField("has_vector", 1, Field.Store.YES));
                        }

                        w.AddDocument(doc);
                        w.Flush();
                    }
                }
                // add a segment with no vectors
                for (int i = 0; i < 100; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new IntField("has_vector", 0, Field.Store.YES));
                    w.AddDocument(doc);
                }

                w.Flush();
            }

            short[] queryVector = TestVectorUtil.RandomVectorFloat16(VECTOR_DIMENSION);
            VectorSimilarityFunction rerankSimilarityFunction;
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    DoubleValues fpSimValues;
                    if (Random().NextBoolean())
                    {
                        rerankSimilarityFunction = Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];
                        fpSimValues = new FullPrecisionFloat16VectorSimilarityValuesSource(queryVector, KNN_FIELD, rerankSimilarityFunction).GetSimilarityScores(ctx);
                    }
                    else
                    {
                        fpSimValues = new FullPrecisionFloat16VectorSimilarityValuesSource(queryVector, KNN_FIELD).GetSimilarityScores(ctx);
                        rerankSimilarityFunction = indexingSimilarityFunction;
                    }

                    DoubleValues quantizedSimValues = DoubleValuesSource.SimilarityToQueryVector(ctx, queryVector, KNN_FIELD);
                    // validate when segment has no vectors
                    if (fpSimValues == DoubleValues.EMPTY || quantizedSimValues == DoubleValues.EMPTY)
                    {
                        AssertEquals(fpSimValues, quantizedSimValues);
                        AssertNull(ctx.Reader().GetFloat16VectorValues(KNN_FIELD));
                        continue;
                    }

                    StoredFields storedFields = ctx.Reader().StoredFields();
                    VectorScorer quantizedScorer = ctx.Reader().GetFloat16VectorValues(KNN_FIELD).Scorer(queryVector);
                    DocIdSetIterator disi = quantizedScorer.GetEnumerator();
                    while (disi.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        int doc = disi.DocID();
                        fpSimValues.AdvanceExact(doc);
                        quantizedSimValues.AdvanceExact(doc);
                        int idValue = int.Parse(Objects.RequireNonNull(storedFields.Document(doc).Get("id")));
                        short[] docVector = vectors[idValue];
                        if (Asserts.Enabled && !(docVector != null))
                            throw new InvalidOperationException("Vector for id " + idValue + " not found");
                        // validate full precision vector scores
                        double expectedFpScore = rerankSimilarityFunction.Compare(queryVector, docVector);
                        double actualFpScore = fpSimValues.DoubleValue();
                        AssertEquals(expectedFpScore, actualFpScore, 1e-5);
                        // validate quantized vector scores
                        double expectedQScore = quantizedScorer.Score();
                        double actualQScore = quantizedSimValues.DoubleValue();
                        AssertEquals(expectedQScore, actualQScore, 1e-5);
                    }
                }
            }
        }
    }
}
