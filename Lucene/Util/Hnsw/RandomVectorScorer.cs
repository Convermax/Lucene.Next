using Lucene.Index;

namespace Lucene.Util.Hnsw;

/// <summary>
/// A <see cref="IRandomVectorScorer"/> for scoring random nodes in batches against an abstract query. This
/// class isn't thread-safe and should be used by a single thread.
/// </summary>
public interface IRandomVectorScorer
{
    /// <summary>
    /// Returns the score between the query and the provided node.
    /// </summary>
    /// <param name="node">a random node in the graph</param>
    /// <returns>the computed score</returns>
    float Score(int node);
    /// <summary>
    /// <para>
    /// Score a list of numNodes and store the results in the scores array.
    /// </para>
    /// <para>
    /// This may be more efficient than calling <c>Score(int)</c> for each node.
    /// </para>
    /// </summary>
    /// <param name="nodes">array of nodes to score.</param>
    /// <param name="scores">output array of scores corresponding to each node.</param>
    /// <param name="numNodes">number of nodes to score. Must not exceed length of nodes or scores arrays.</param>
    /// <returns>the maximum scored value of any node, or Float.NegativeInfinity if numNodes == 0.</returns>
    float BulkScore(int[] nodes, float[] scores, int numNodes)
    {
        return DefaultBulkScore(this, nodes, scores, numNodes);
    }

    internal static float DefaultBulkScore(IRandomVectorScorer scorer, int[] nodes, float[] scores, int numNodes)
    {
        float max = float.NegativeInfinity;
        for (int i = 0; i < numNodes; i++)
        {
            scores[i] = scorer.Score(nodes[i]);
            max = Math.Max(max, scores[i]);
        }

        return max;
    }

    /// <summary>
    /// </summary>
    /// <returns>the maximum possible ordinal for this scorer</returns>
    int MaxOrd { get; }
    /// <summary>
    /// Translates vector ordinal to the correct document ID. By default, this is an identity function.
    /// </summary>
    /// <param name="ord">the vector ordinal</param>
    /// <returns>the document Id for that vector ordinal</returns>
    int OrdToDoc(int ord)
    {
        return ord;
    }

    /// <summary>
    /// Returns the <see cref="Lucene.Util.IBits"/> representing live documents. By default, this is an identity function.
    /// </summary>
    /// <param name="acceptDocs">the accept docs</param>
    /// <returns>the accept docs</returns>
    IBits GetAcceptOrds(IBits acceptDocs)
    {
        return acceptDocs;
    }

    /// <summary>
    /// Creates a default scorer for random access vectors.
    /// </summary>
    internal abstract class AbstractRandomVectorScorer : IRandomVectorScorer, IHasKnnVectorValues
    {
        private readonly KnnVectorValues values;
        /// <summary>
        /// Creates a new scorer for the given vector values.
        /// </summary>
        /// <param name="values">the vector values</param>
        public AbstractRandomVectorScorer(KnnVectorValues values)
        {
            this.values = values;
        }

        public virtual int MaxOrd => values.Count;

        public virtual int OrdToDoc(int ord)
        {
            return values.OrdToDoc(ord);
        }

        public virtual IBits GetAcceptOrds(IBits acceptDocs)
        {
            return values.GetAcceptOrds(acceptDocs);
        }

        public virtual KnnVectorValues Values => values;

        public abstract float Score(int node);
    }
}
