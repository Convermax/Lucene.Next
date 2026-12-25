using Lucene.Index;

namespace Lucene.Util.Hnsw;

/// <summary>
/// Just like a <see cref="IRandomVectorScorer"/> but allows the scoring ordinal to be changed. Useful
/// during indexing operations
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IUpdateableRandomVectorScorer : IRandomVectorScorer
{
    /// <summary>
    /// Changes the scoring ordinal to the given node. If the same scorer object is being used
    /// continually, this can be used to avoid creating a new scorer for each node.
    /// </summary>
    /// <param name = "node">the node to score against</param>
    /// <exception cref = "IOException">if an exception occurs initializing the scorer for the given node</exception>
    void SetScoringOrdinal(int node);
    /// <summary>
    /// Creates a default scorer for random access vectors.
    /// </summary>
    internal abstract class AbstractUpdateableRandomVectorScorer : IUpdateableRandomVectorScorer, IHasKnnVectorValues
    {
        private readonly KnnVectorValues values;
        /// <summary>
        /// Creates a new scorer for the given vector values.
        /// </summary>
        /// <param name = "values">the vector values</param>
        public AbstractUpdateableRandomVectorScorer(KnnVectorValues values)
        {
            this.values = values;
        }

        public virtual int MaxOrd()
        {
            return values.Size();
        }

        public virtual int OrdToDoc(int ord)
        {
            return values.OrdToDoc(ord);
        }

        public virtual IBits GetAcceptOrds(IBits acceptDocs)
        {
            return values.GetAcceptOrds(acceptDocs);
        }

        public virtual KnnVectorValues Values()
        {
            return values;
        }

        public abstract void SetScoringOrdinal(int node);
        public abstract float Score(int node);
    }
}
