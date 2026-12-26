using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// Our own: vectors in memory are compared four at a time, which Java does in mapped files only. The scores have to be those of single comparisons.
/// </summary>
public class TestFloatsInMemory : LuceneTestCase
{
    public virtual void TestScores()
    {
        foreach (VectorSimilarityFunction similarity in Enum.GetValues<VectorSimilarityFunction>())
        {
            for (int round = 0; round < 20; round++)
            {
                int dimension = TestUtil.NextInt(Random(), 1, 300), count = TestUtil.NextInt(Random(), 1, 40);
                float[][] vectors = Enumerable.Range(0, count).Select(_ => RandomVector(dimension)).ToArray();
                FloatVectorValues values = FloatVectorValues.FromFloats(vectors.ToList(), dimension);
                int[] nodes = Enumerable.Range(0, TestUtil.NextInt(Random(), 1, 50)).Select(_ => Random().NextInt(count)).ToArray();

                float[] query = RandomVector(dimension);
                Check(DefaultFlatVectorScorer.Instance.GetRandomVectorScorer(similarity, values, query), similarity, query, vectors, nodes);
                IUpdateableRandomVectorScorer scorer = DefaultFlatVectorScorer.Instance.GetRandomVectorScorerSupplier(similarity, values).GetScorer();
                for (int i = 0; i < 3; i++)
                {
                    int node = Random().NextInt(count);
                    scorer.SetScoringOrdinal(node);
                    Check(scorer, similarity, vectors[node], vectors, nodes);
                }
            }
        }
    }

    private static float[] RandomVector(int dimension)
    {
        float[] vector = new float[dimension];
        for (int i = 0; i < dimension; i++)
            vector[i] = Random().NextFloat() - 0.4F;
        return VectorUtil.L2normalize(vector);
    }

    private static void Check(IRandomVectorScorer scorer, VectorSimilarityFunction similarity, float[] query, float[][] vectors, int[] nodes)
    {
        // more room than nodes, and what is behind them stays as it is
        float[] scores = new float[nodes.Length + 3];
        Array.Fill(scores, -7F);
        float best = scorer.BulkScore(nodes, scores, nodes.Length);
        for (int i = 0; i < nodes.Length; i++)
            AssertEquals(similarity + ", " + i, similarity.Compare(query, vectors[nodes[i]]), scores[i], 1e-5F);
        AssertEquals(scores.Take(nodes.Length).Max(), best, 0F);
        AssertTrue(scores.Skip(nodes.Length).All(score => score == -7F));
        AssertEquals(float.NegativeInfinity, scorer.BulkScore(nodes, scores, 0), 0F);
    }
}
