using Lucene.Search.Knn;
using Lucene.Tests.Util;
using static Lucene.Search.AbstractVectorSimilarityQuery;

namespace Lucene.Search;

public class TestVectorSimilarityCollector : LuceneTestCase
{
    public virtual void TestResultCollection()
    {
        float resultSimilarity = 0.5F;
        VectorSimilarityCollector collector = new VectorSimilarityCollector(resultSimilarity, DefaultDecay, int.MaxValue);
        int[] nodes = new[]
        {
            1,
            5,
            10,
            4,
            8,
            3,
            2,
            6,
            7,
            9
        };
        float[] scores = new[]
        {
            0.1F,
            0.2F,
            0.3F,
            0.5F,
            0.2F,
            0.6F,
            0.9F,
            0.3F,
            0.7F,
            0.8F
        };
        for (int i = 0; i < nodes.Length; i++)
        {
            collector.Collect(nodes[i], scores[i]);
        }

        ScoreDoc[] scoreDocs = collector.TopDocs().scoreDocs;
        int[] resultNodes = new int[scoreDocs.Length];
        float[] resultScores = new float[scoreDocs.Length];
        for (int i = 0; i < scoreDocs.Length; i++)
        {
            resultNodes[i] = scoreDocs[i].doc;
            resultScores[i] = scoreDocs[i].score;
        }

        // All nodes above resultSimilarity appear in order of collection
        AssertArrayEquals(new int[] { 4, 3, 2, 7, 9 }, resultNodes);
        AssertArrayEquals(new float[] { 0.5F, 0.6F, 0.9F, 0.7F, 0.8F }, resultScores, 1E-3F);
    }

    public virtual void TestDefaultConstructorUsesDefaultStrategy()
    {
        VectorSimilarityCollector collector = new VectorSimilarityCollector(0.5F, DefaultDecay, int.MaxValue);
        AssertEquals(DefaultStrategy, collector.GetSearchStrategy());
    }

    public virtual void TestCustomStrategyIsPropagated()
    {
        KnnSearchStrategy strategy = new KnnSearchStrategy.Hnsw(42);
        VectorSimilarityCollector collector = new VectorSimilarityCollector(0.5F, DefaultDecay, int.MaxValue, strategy);
        AssertSame(strategy, collector.GetSearchStrategy());
    }

    public virtual void TestNullStrategyDefaultsToDefault()
    {
        VectorSimilarityCollector collector = new VectorSimilarityCollector(0.5F, DefaultDecay, int.MaxValue, null);
        AssertSame(DefaultStrategy, collector.GetSearchStrategy());
    }
}
