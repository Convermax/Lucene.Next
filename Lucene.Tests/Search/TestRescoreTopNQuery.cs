using Lucene.Codecs.Lucene104;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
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
public class TestRescoreTopNQuery : LuceneTestCase
{
    private static readonly string FIELD = "vector";
    private static readonly VectorSimilarityFunction VECTOR_SIMILARITY_FUNCTION = VectorSimilarityFunction.COSINE;
    private static readonly int NUM_VECTORS = 1000;
    private static readonly int VECTOR_DIMENSION = 128;
    private Lucene.Store.Directory directory;
    private Lucene.Index.IndexWriterConfig config;
    [Before]
    public override void SetUp()
    {
        base.SetUp();
        directory = new ByteBuffersDirectory();
        // Set up the IndexWriterConfig to use quantized vector storage
        config = new Lucene.Index.IndexWriterConfig();
        config.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene104HnswScalarQuantizedVectorsFormat()));
    }

    public virtual void TestInvalidN()
    {
        ExpectThrows(typeof(ArgumentException), (() => new RescoreTopNQuery(new TermQuery(new Term("test")), DoubleValuesSource.Constant(0), 0)));
    }

    public virtual void TestInnerQueryMatchesNothing()
    {
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, config))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new KnnFloatVectorField(FIELD, RandomFloatVector(VECTOR_DIMENSION, Random()), VECTOR_SIMILARITY_FUNCTION));
            writer.AddDocument(doc);
        }

        using (IndexReader reader = DirectoryReader.Open(directory))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            float[] targetVector = RandomFloatVector(VECTOR_DIMENSION, Random());
            int k = 5;
            // the filter matches no document, so the inner query returns no hits to rescore
            KnnFloatVectorQuery knnQuery = new KnnFloatVectorQuery(FIELD, targetVector, k, new TermQuery(new Term("missing", "value")));

            Query q = RescoreTopNQuery.CreateFullPrecisionRescorerQuery(knnQuery, targetVector, FIELD, k);
            AssertEquals(0, searcher.Search(q, k).scoreDocs.Length);

            q = new RescoreTopNQuery(knnQuery, DoubleValuesSource.SCORES, k);
            AssertEquals(0, searcher.Search(q, k).scoreDocs.Length);
        }
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestRescoreField()
    {
        Dictionary<int, float[]> vectors = new Dictionary<int, float[]>();
        Random random = Random();
        int numVectors = AtLeast(NUM_VECTORS);
        int numSegments = random.NextInt(2, 10);
        // Step 1: Index random vectors in quantized format
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, config))
        {
            for (int j = 0; j < numSegments; j++)
            {
                for (int i = 0; i < numVectors; i++)
                {
                    float[] vector = RandomFloatVector(VECTOR_DIMENSION, random);
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    int id = j * numVectors + i;
                    doc.Add(new IntField("id", id, Field.Store.YES));
                    doc.Add(new KnnFloatVectorField(FIELD, vector, VECTOR_SIMILARITY_FUNCTION));
                    writer.AddDocument(doc);
                    vectors.Put(id, vector);
                }

                writer.Flush();
            }
        }

        // Step 2: Run TwoPhaseKnnVectorQuery with a random target vector
        using (IndexReader reader = DirectoryReader.Open(directory))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            float[] targetVector = RandomFloatVector(VECTOR_DIMENSION, random);
            int k = 10;
            double oversample = random.NextFloat(1.5F, 3.0F);
            KnnFloatVectorQuery knnQuery = new KnnFloatVectorQuery(FIELD, targetVector, k + (int)((k * oversample)));
            Query query = RescoreTopNQuery.CreateFullPrecisionRescorerQuery(knnQuery, targetVector, FIELD, k);
            TopDocs topDocs = searcher.Search(query, k);
            // Step 3: Verify that TopDocs scores match similarity with unquantized vectors
            foreach (ScoreDoc scoreDoc in topDocs.scoreDocs)
            {
                Lucene.Document.Document retrievedDoc = searcher.StoredFields().Document(scoreDoc.doc);
                int id = retrievedDoc.GetField("id").NumericValue().IntValue();
                float[] docVector = vectors[id];
                if (Asserts.Enabled && !(docVector != null))
                    throw new InvalidOperationException("Vector for id " + id + " not found");
                float expectedScore = VECTOR_SIMILARITY_FUNCTION.Compare(targetVector, docVector);
                DummyAssert.AssertEquals("Score does not match expected similarity for doc ord: " + scoreDoc.doc + ", id: " + id, expectedScore, scoreDoc.score, 1E-5);
            }
        }
    }

    public virtual void TestMissingDoubleValues()
    {
        Random random = Random();
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, config))
        {
            float[] vector = RandomFloatVector(VECTOR_DIMENSION, random);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new KnnFloatVectorField(FIELD, vector, VECTOR_SIMILARITY_FUNCTION));
            writer.AddDocument(doc);
        }

        // Step 2: Run TwoPhaseKnnVectorQuery with a random target vector
        using (IndexReader reader = DirectoryReader.Open(directory))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            float[] targetVector = RandomFloatVector(VECTOR_DIMENSION, random);
            int k = 1;
            KnnFloatVectorQuery knnQuery = new KnnFloatVectorQuery(FIELD, targetVector, k);
            Query query = RescoreTopNQuery.CreateFullPrecisionRescorerQuery(knnQuery, targetVector, "field-1", k);
            TopDocs topDocs = searcher.Search(query, k);
            // Step 3: The rescoring field is invalid, so the score should be 0
            foreach (ScoreDoc scoreDoc in topDocs.scoreDocs)
            {
                DummyAssert.AssertEquals("Score must be 0 for missing DoubleValues", 0, scoreDoc.score, 1E-5);
            }
        }
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestRescoreFieldFloat16()
    {
        Dictionary<int, short[]> vectors = new Dictionary<int, short[]>();

        Random random = Random();

        int numVectors = AtLeast(NUM_VECTORS);
        int numSegments = random.NextInt(2, 10);

        // Step 1: Index random FLOAT16 vectors in quantized format
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, config))
        {
            for (int j = 0; j < numSegments; j++)
            {
                for (int i = 0; i < numVectors; i++)
                {
                    short[] vector = RandomFloat16Vector(VECTOR_DIMENSION, random);
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    int id = j * numVectors + i;
                    doc.Add(new IntField("id", id, Field.Store.YES));
                    doc.Add(new KnnFloat16VectorField(FIELD, vector, VECTOR_SIMILARITY_FUNCTION));
                    writer.AddDocument(doc);
                    vectors.Put(id, vector);
                }

                writer.Flush();
            }
        }

        // Step 2: Run an approximate FLOAT16 KNN query, then rescore with full-precision FLOAT16
        // vectors
        using (IndexReader reader = DirectoryReader.Open(directory))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            short[] targetVector = RandomFloat16Vector(VECTOR_DIMENSION, random);
            int k = 10;
            double oversample = random.NextFloat(1.5F, 3.0F);

            KnnFloat16VectorQuery knnQuery = new KnnFloat16VectorQuery(FIELD, targetVector, k + (int)(k * oversample));

            Query query = RescoreTopNQuery.CreateFullPrecisionRescorerQuery(knnQuery, targetVector, FIELD, k);
            TopDocs topDocs = searcher.Search(query, k);

            // Step 3: Verify that TopDocs scores match similarity with the raw FLOAT16 vectors
            foreach (ScoreDoc scoreDoc in topDocs.scoreDocs)
            {
                Lucene.Document.Document retrievedDoc = searcher.StoredFields().Document(scoreDoc.doc);
                int id = retrievedDoc.GetField("id").NumericValue().IntValue();
                short[] docVector = vectors.GetValueOrDefault(id);
                if (Asserts.Enabled && !(docVector != null))
                    throw new InvalidOperationException("Vector for id " + id + " not found");
                float expectedScore = VECTOR_SIMILARITY_FUNCTION.Compare(targetVector, docVector);
                AssertEquals("Score does not match expected similarity for doc ord: " + scoreDoc.doc + ", id: " + id, expectedScore, scoreDoc.score, 1e-5);
            }
        }
    }

    public virtual void TestMissingDoubleValuesFloat16()
    {
        Random random = Random();

        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, config))
        {
            short[] vector = RandomFloat16Vector(VECTOR_DIMENSION, random);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new KnnFloat16VectorField(FIELD, vector, VECTOR_SIMILARITY_FUNCTION));
            writer.AddDocument(doc);
        }

        using (IndexReader reader = DirectoryReader.Open(directory))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            short[] targetVector = RandomFloat16Vector(VECTOR_DIMENSION, random);
            int k = 1;

            KnnFloat16VectorQuery knnQuery = new KnnFloat16VectorQuery(FIELD, targetVector, k);

            Query query = RescoreTopNQuery.CreateFullPrecisionRescorerQuery(knnQuery, targetVector, "field-1", k);
            TopDocs topDocs = searcher.Search(query, k);

            // The rescoring field is invalid, so the score should be 0
            foreach (ScoreDoc scoreDoc in topDocs.scoreDocs)
            {
                AssertEquals("Score must be 0 for missing DoubleValues", 0, scoreDoc.score, 1e-5);
            }
        }
    }

    public virtual void TestLateInteractionQuery()
    {
        string LATE_I_FIELD = "li_vector";
        string KNN_FIELD = "knn_vector";
        List<float[][]> corpus = new List<float[][]>();
        int numDocs = AtLeast(100);
        int numSegments = AtLeast(2);
        int dim = 8;
        VectorSimilarityFunction vectorSimilarityFunction = Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];
        LateInteractionFloatValuesSource.ScoreFunction scoreFunction = Enum.GetValues<LateInteractionFloatValuesSource.ScoreFunction>()[Random().NextInt(Enum.GetValues<LateInteractionFloatValuesSource.ScoreFunction>().Length)];
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int id = 0;
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int j = 0; j < numSegments; j++)
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        if (Random().NextInt(100) < 30)
                        {
                            // skip value for some docs to create sparse field
                            doc.Add(new IntField("has_li_vector", 0, Field.Store.YES));
                        }
                        else
                        {
                            float[][] value = CreateMultiVector(dim);
                            corpus.Add(value);
                            doc.Add(new IntField("id", id++, Field.Store.YES));
                            doc.Add(new LateInteractionField(LATE_I_FIELD, value));
                            doc.Add(new KnnFloatVectorField(KNN_FIELD, RandomFloatVector(dim, Random())));
                            doc.Add(new IntField("has_li_vector", 1, Field.Store.YES));
                        }

                        w.AddDocument(doc);
                    }

                    w.Flush();
                }

                // add a segment with no vectors
                for (int i = 0; i < 100; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new IntField("has_li_vector", 0, Field.Store.YES));
                    w.AddDocument(doc);
                }

                w.Flush();
            }

            float[][] lateIQueryVector = CreateMultiVector(dim);
            float[] knnQueryVector = RandomFloatVector(dim, Random());
            KnnFloatVectorQuery knnQuery = new KnnFloatVectorQuery(KNN_FIELD, knnQueryVector, 50);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                int topN = 10;
                IndexSearcher s = new IndexSearcher(reader);
                TopDocs knnHits = s.Search(knnQuery, 5 * topN);
                HashSet<int> knnHitDocs = DummyArrays.Stream(knnHits.scoreDocs).Map(((k) => k.doc)).Collect(Collectors.ToSet<int>());
                Query lateIQuery = RescoreTopNQuery.CreateLateInteractionQuery(knnQuery, topN, LATE_I_FIELD, lateIQueryVector, vectorSimilarityFunction);
                TopDocs lateIHits = s.Search(lateIQuery, 3 * topN);
                // total match-set for RescoreTopNQuery is topN
                AssertEquals(topN, lateIHits.scoreDocs.Length);
                StoredFields storedFields = reader.StoredFields();
                foreach (ScoreDoc hit in lateIHits.scoreDocs)
                {
                    AssertTrue(knnHitDocs.Contains(hit.doc));
                    int idValue = int.Parse(storedFields.Document(hit.doc)["id"]);
                    float[][] docVector = corpus[idValue];
                    float expected = scoreFunction.Compare(lateIQueryVector, docVector, vectorSimilarityFunction);
                    AssertEquals(expected, hit.score, 1E-5);
                }
            }
        }
    }

    private float[][] CreateMultiVector(int dimension)
    {
        float[][] value = new float[Random().NextInt(3, 12)][];
        for (int i = 0; i < value.Length; i++)
        {
            value[i] = RandomFloatVector(dimension, Random());
        }

        return value;
    }

    private float[] RandomFloatVector(int dimension, Random random)
    {
        float[] vector = new float[dimension];
        for (int i = 0; i < dimension; i++)
        {
            vector[i] = random.NextFloat();
        }

        return vector;
    }

    private short[] RandomFloat16Vector(int dimension, Random random)
    {
        short[] vector = new short[dimension];
        for (int i = 0; i < dimension; i++)
        {
            vector[i] = FloatUtils.FloatToFloat16(random.NextFloat());
        }

        return vector;
    }
}