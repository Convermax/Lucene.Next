using Lucene.Codecs;
using Lucene.Codecs.Lucene104;
using Lucene.Codecs.Lucene99;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Quantization;

namespace Lucene.Search;

public class TestFullPrecisionFloat16VectorSimilarityValuesSource : LuceneTestCase
{
    private Codec savedCodec;

    private static readonly string KnnField = "knnField";
    private static readonly int NumVectors = 100;
    private static readonly int VectorDimension = 8;

    internal KnnVectorsFormat format;
    internal int bits;

    [Before]
    public override void SetUp()
    {
        base.SetUp();
        bits = Random().NextBoolean() ? 4 : 8;
        format = GetKnnFormat(bits);
        savedCodec = Codec.Default;
        Codec.Default = GetCodec();
    }

    public override void TearDown()
    {
        Codec.Default = savedCodec; // restore
        base.TearDown();
    }

    protected virtual Codec GetCodec()
    {
        return TestUtil.AlwaysKnnVectorsFormat(format);
    }

    private KnnVectorsFormat GetKnnFormat(int bits)
    {
        return new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncodingExtensions.FromNumBits(bits), Lucene99HnswVectorsFormat.DefaultMaxConn, Lucene99HnswVectorsFormat.DefaultBeamWidth, 1, null);
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestFullPrecisionVectorSimilarityDVS()
    {
        IList<short[]> vectors = new List<short[]>();
        int numVectors = AtLeast(NumVectors);
        int numSegments = Random().NextInt(2, 10);
        VectorSimilarityFunction indexingSimilarityFunction = Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];

        using (Directory dir = NewDirectory())
        {
            int id = 0;

            // index some 4 bit quantized vectors
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.Codec = TestUtil.AlwaysKnnVectorsFormat(GetKnnFormat(4));
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                for (int j = 0; j < numSegments; j++)
                {
                    for (int i = 0; i < numVectors; i++)
                    {
                        Document doc = new Document();
                        if (Random().NextInt(100) < 30)
                        {
                            // skip vector for some docs to create sparse vector field
                            doc.Add(new IntField("has_vector", 0, Field.Store.Yes));
                        }
                        else
                        {
                            short[] vector = TestVectorUtil.RandomVectorFloat16(VectorDimension);
                            vectors.Add(vector);
                            doc.Add(new IntField("id", id++, Field.Store.Yes));
                            doc.Add(new KnnFloat16VectorField(KnnField, vector, indexingSimilarityFunction));
                            doc.Add(new IntField("has_vector", 1, Field.Store.Yes));
                        }

                        w.AddDocument(doc);
                        w.Flush();
                    }
                }
                // add a segment with no vectors
                for (int i = 0; i < 100; i++)
                {
                    Document doc = new Document();
                    doc.Add(new IntField("has_vector", 0, Field.Store.Yes));
                    w.AddDocument(doc);
                }

                w.Flush();
            }

            // index some 8 bit quantized vectors
            IndexWriterConfig iwc1 = NewIndexWriterConfig();
            iwc1.Codec = TestUtil.AlwaysKnnVectorsFormat(GetKnnFormat(8));
            using (IndexWriter w = new IndexWriter(dir, iwc1))
            {
                for (int j = 0; j < numSegments; j++)
                {
                    for (int i = 0; i < numVectors; i++)
                    {
                        Document doc = new Document();
                        if (Random().NextInt(100) < 30)
                        {
                            // skip vector for some docs to create sparse vector field
                            doc.Add(new IntField("has_vector", 0, Field.Store.Yes));
                        }
                        else
                        {
                            short[] vector = TestVectorUtil.RandomVectorFloat16(VectorDimension);
                            vectors.Add(vector);
                            doc.Add(new IntField("id", id++, Field.Store.Yes));
                            doc.Add(new KnnFloat16VectorField(KnnField, vector, indexingSimilarityFunction));
                            doc.Add(new IntField("has_vector", 1, Field.Store.Yes));
                        }

                        w.AddDocument(doc);
                        w.Flush();
                    }
                }
                // add a segment with no vectors
                for (int i = 0; i < 100; i++)
                {
                    Document doc = new Document();
                    doc.Add(new IntField("has_vector", 0, Field.Store.Yes));
                    w.AddDocument(doc);
                }

                w.Flush();
            }

            short[] queryVector = TestVectorUtil.RandomVectorFloat16(VectorDimension);
            VectorSimilarityFunction rerankSimilarityFunction;
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in reader.Leaves)
                {
                    DoubleValues fpSimValues;
                    if (Random().NextBoolean())
                    {
                        rerankSimilarityFunction = Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];
                        fpSimValues = new FullPrecisionFloat16VectorSimilarityValuesSource(queryVector, KnnField, rerankSimilarityFunction).GetSimilarityScores(ctx);
                    }
                    else
                    {
                        fpSimValues = new FullPrecisionFloat16VectorSimilarityValuesSource(queryVector, KnnField).GetSimilarityScores(ctx);
                        rerankSimilarityFunction = indexingSimilarityFunction;
                    }

                    DoubleValues quantizedSimValues = DoubleValuesSource.SimilarityToQueryVector(ctx, queryVector, KnnField);
                    // validate when segment has no vectors
                    if (fpSimValues == DoubleValues.Empty || quantizedSimValues == DoubleValues.Empty)
                    {
                        AssertEquals(fpSimValues, quantizedSimValues);
                        AssertNull(ctx.Reader.GetFloat16VectorValues(KnnField));
                        continue;
                    }

                    StoredFields storedFields = ctx.Reader.GetStoredFields();
                    IVectorScorer quantizedScorer = ctx.Reader.GetFloat16VectorValues(KnnField).GetScorer(queryVector);
                    DocIdSetIterator disi = quantizedScorer.GetIterator();
                    while (disi.NextDoc() != DocIdSetIterator.NoMoreDocs)
                    {
                        int doc = disi.DocID;
                        fpSimValues.AdvanceExact(doc);
                        quantizedSimValues.AdvanceExact(doc);
                        int idValue = int.Parse(Objects.RequireNonNull(storedFields.GetDocument(doc).Get("id")));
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
