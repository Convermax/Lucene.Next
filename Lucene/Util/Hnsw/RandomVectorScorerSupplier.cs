namespace Lucene.Util.Hnsw;

public interface RandomVectorScorerSupplier
{
    /// <summary>
    /// This creates a {@link UpdateableRandomVectorScorer} for scoring random nodes in batches against
    /// an ordinal.
    /// </summary>
    /// <returns>a new {@link UpdateableRandomVectorScorer}</returns>
    UpdateableRandomVectorScorer Scorer();
    /// <summary>
    /// Make a copy of the supplier, which will copy the underlying vectorValues so the copy is safe to
    /// be used in other threads.
    /// </summary>
    RandomVectorScorerSupplier Copy();
}
