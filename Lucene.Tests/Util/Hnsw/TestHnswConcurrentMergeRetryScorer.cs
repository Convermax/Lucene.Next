using J2N;
using Lucene.Search;
using Lucene.Tests.Util;

namespace Lucene.Util.Hnsw;

/// <summary>
/// Tests that a concurrent merge worker that loses the entry node promotion to another worker
/// retries the insertion of its node with a scorer that scores against that node.
/// </summary>
public class TestHnswConcurrentMergeRetryScorer : LuceneTestCase
{
    // one-dimensional vectors, scored with 1 / (1 + d^2)
    private static readonly float[] X = new float[] { 0, 1, 3, 7 };

    // worker 1's task, run inline by worker 0 to force the interleaving under test
    private Runnable forkedWorker1;

    private static float Sim(int a, int b)
    {
        float d = X[a] - X[b];
        return 1 / (1 + d * d);
    }

    /// <summary>
    /// A scorer that runs worker 1 the first time worker 0 points it away from node 1, i.e. while
    /// worker 0 links node 1 and before it tries to promote node 1 to entry node.
    /// </summary>
    private sealed class Scorer(TestHnswConcurrentMergeRetryScorer test) : UpdateableRandomVectorScorer
    {
        private int ord = -1;

        public void SetScoringOrdinal(int node)
        {
            if (ord == 1 && node != 1 && test.forkedWorker1 != null)
            {
                Runnable worker1 = test.forkedWorker1;
                test.forkedWorker1 = null;
                worker1();
            }

            ord = node;
        }

        public float Score(int node)
        {
            return Sim(ord, node);
        }

        public int MaxOrd()
        {
            return X.Length;
        }
    }

    public virtual void TestLostPromotionRetryScoresAgainstInsertedNode()
    {
        RandomVectorScorerSupplier supplier = new AnonymousRandomVectorScorerSupplier(this);
        OnHeapHnswGraph graph = new OnHeapHnswGraph(2, X.Length);
        long savedRandSeed = HnswGraphBuilder.randSeed;
        try
        {
            // with this seed node 1 (worker 0) and node 3 (worker 1) both open a new top level
            HnswGraphBuilder.randSeed = 42;
            HnswConcurrentMergeBuilder builder = new HnswConcurrentMergeBuilder(new TaskExecutor(WrapperUtils.Create((Runnable r) => forkedWorker1 = r)), 2, supplier, 10, graph, null);
            builder.SetBatchSize(2);
            builder.Build(X.Length);
        }
        finally
        {
            HnswGraphBuilder.randSeed = savedRandSeed;
        }

        // make sure the interleaving under test happened: node 3 won the promotion node 1 lost
        AssertEquals(3, graph.EntryNode());
        for (int level = 0; level < graph.NumLevels(); level++)
        {
            for (int node = 0; node < X.Length; node++)
            {
                if (graph.NodeExistAtLevel(level, node))
                {
                    NeighborArray neighbors = graph.GetNeighbors(level, node);
                    for (int i = 0; i < neighbors.Size(); i++)
                    {
                        int neighbor = neighbors.Nodes()[i];
                        string edge = "level " + level + ": " + node + " -> " + neighbor;
                        AssertEquals(edge, Sim(node, neighbor), neighbors.GetScores(i), 0F);
                    }
                }
            }
        }
    }

    private sealed class AnonymousRandomVectorScorerSupplier(TestHnswConcurrentMergeRetryScorer test) : RandomVectorScorerSupplier
    {
        public UpdateableRandomVectorScorer Scorer()
        {
            return new Scorer(test);
        }

        public RandomVectorScorerSupplier Copy()
        {
            return this;
        }
    }
}
