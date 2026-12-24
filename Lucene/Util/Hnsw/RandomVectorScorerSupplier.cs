namespace Lucene.Util.Hnsw;

/// <summary>
/// A supplier that creates <see cref="RandomVectorScorer"/> from an ordinal.
/// </summary>
public interface RandomVectorScorerSupplier
{
    /// <summary>
    /// This creates a <see cref="UpdateableRandomVectorScorer"/> for scoring random nodes in batches against
    /// an ordinal.
    /// </summary>
    /// <returns>a new <see cref="UpdateableRandomVectorScorer"/></returns>
    UpdateableRandomVectorScorer Scorer();
    /// <summary>
    /// Make a copy of the supplier, which will copy the underlying vectorValues so the copy is safe to
    /// be used in other threads.
    /// </summary>
    RandomVectorScorerSupplier Copy();
}
