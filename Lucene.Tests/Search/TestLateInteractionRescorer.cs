using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Util;
using static Lucene.Search.LateInteractionFloatValuesSource;

namespace Lucene.Search;

public class TestLateInteractionRescorer : LuceneTestCase
{
    private readonly string LateIField = "li_vector";
    private readonly string KnnField = "knn_vector";
    private readonly int Dimension = 16;
    public virtual void TestBasic()
    {
        List<float[][]> corpus = new List<float[][]>();
        VectorSimilarityFunction vectorSimilarityFunction = Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];
        ScoreFunction scoreFunction = ScoreFunction.SumMaxSim;
        using (Directory dir = NewDirectory())
        {
            IndexMultiVectors(dir, corpus);
            float[][] lateIQueryVector = CreateMultiVector(Dimension);
            float[] knnQueryVector = RandomFloatVector(Dimension, Random());
            KnnFloatVectorQuery knnQuery = new KnnFloatVectorQuery(KnnField, knnQueryVector, 50);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                int topN = 10;
                IndexSearcher s = new IndexSearcher(reader);
                TopDocs knnHits = s.Search(knnQuery, 5 * topN);
                LateInteractionRescorer rescorer = LateInteractionRescorer.Create(LateIField, lateIQueryVector, vectorSimilarityFunction);
                TopDocs rerankedHits = rescorer.Rescore(s, knnHits, topN);
                HashSet<int> knnHitDocs = Arrays.Stream(knnHits.ScoreDocs).Map((k) => k.Doc).Collect(Collectors.ToSet<int>());
                AssertEquals(topN, rerankedHits.ScoreDocs.Length);
                StoredFields storedFields = reader.GetStoredFields();
                for (int i = 0; i < rerankedHits.ScoreDocs.Length; i++)
                {
                    AssertTrue(knnHitDocs.Contains(rerankedHits.ScoreDocs[i].Doc));
                    int idValue = int.Parse(storedFields.GetDocument(rerankedHits.ScoreDocs[i].Doc)["id"]);
                    float[][] docVector = corpus[idValue];
                    float expected = scoreFunction.Compare(lateIQueryVector, docVector, vectorSimilarityFunction);
                    AssertEquals(expected, rerankedHits.ScoreDocs[i].Score, 1E-4F);
                    if (i > 0)
                    {
                        AssertTrue(rerankedHits.ScoreDocs[i].Score <= rerankedHits.ScoreDocs[i - 1].Score);
                    }
                }
            }
        }
    }

    public virtual void TestMissingLateIValues()
    {
        List<float[][]> corpus = new List<float[][]>();
        VectorSimilarityFunction vectorSimilarityFunction = Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];
        using (Directory dir = NewDirectory())
        {
            IndexMultiVectors(dir, corpus);
            float[][] lateIQueryVector = CreateMultiVector(Dimension);
            float[] knnQueryVector = RandomFloatVector(Dimension, Random());
            KnnFloatVectorQuery knnQuery = new KnnFloatVectorQuery(KnnField, knnQueryVector, 50);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                int topN = 10;
                IndexSearcher s = new IndexSearcher(reader);
                TopDocs knnHits = s.Search(knnQuery, 5 * topN);
                LateInteractionRescorer rescorer = LateInteractionRescorer.Create("bad-test-field", lateIQueryVector, vectorSimilarityFunction);
                TopDocs rerankedHits = rescorer.Rescore(s, knnHits, topN);
                HashSet<int> knnHitDocs = Arrays.Stream(knnHits.ScoreDocs).Map((k) => k.Doc).Collect(Collectors.ToSet<int>());
                AssertEquals(topN, rerankedHits.ScoreDocs.Length);
                for (int i = 0; i < rerankedHits.ScoreDocs.Length; i++)
                {
                    AssertTrue(knnHitDocs.Contains(rerankedHits.ScoreDocs[i].Doc));
                    AssertEquals(0F, rerankedHits.ScoreDocs[i].Score, 1E-5);
                }

                LateInteractionRescorer rescorerWithFallback = LateInteractionRescorer.WithFallbackToFirstPassScore("bad-test-field", lateIQueryVector, vectorSimilarityFunction);
                knnHits = s.Search(knnQuery, 5 * topN);
                rerankedHits = rescorerWithFallback.Rescore(s, knnHits, topN);
                knnHitDocs = Arrays.Stream(knnHits.ScoreDocs).Map((k) => k.Doc).Collect(Collectors.ToSet<int>());
                AssertEquals(topN, rerankedHits.ScoreDocs.Length);
                for (int i = 0; i < rerankedHits.ScoreDocs.Length; i++)
                {
                    AssertTrue(knnHitDocs.Contains(rerankedHits.ScoreDocs[i].Doc));
                    AssertEquals(knnHits.ScoreDocs[i].Score, rerankedHits.ScoreDocs[i].Score, 1E-5);
                }
            }
        }
    }

    private void IndexMultiVectors(Directory dir, List<float[][]> corpus)
    {
        int numDocs = AtLeast(100);
        int numSegments = Random().NextInt(2, 5);
        int id = 0;
        using (IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig()))
        {
            for (int j = 0; j < numSegments; j++)
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Document doc = new Document();
                    if (Random().NextInt(100) < 30)
                    {
                        // skip value for some docs to create sparse field
                        doc.Add(new IntField("has_li_vector", 0, Field.Store.Yes));
                    }
                    else
                    {
                        float[][] value = CreateMultiVector(Dimension);
                        corpus.Add(value);
                        doc.Add(new IntField("id", id++, Field.Store.Yes));
                        doc.Add(new LateInteractionField(LateIField, value));
                        doc.Add(new KnnFloatVectorField(KnnField, RandomFloatVector(Dimension, Random())));
                        doc.Add(new IntField("has_li_vector", 1, Field.Store.Yes));
                    }

                    w.AddDocument(doc);
                    w.Flush();
                }
            }

            // add a segment with no vectors
            for (int i = 0; i < 100; i++)
            {
                Document doc = new Document();
                doc.Add(new IntField("has_li_vector", 0, Field.Store.Yes));
                w.AddDocument(doc);
            }

            w.Flush();
        }
    }

    private float[][] CreateMultiVector(int dimension)
    {
        float[][] value = new float[Random().NextInt(2, 5)][];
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
}
