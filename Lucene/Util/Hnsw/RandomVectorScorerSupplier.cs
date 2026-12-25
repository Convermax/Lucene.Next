namespace Lucene.Util.Hnsw;

/// <summary>
/// A supplier that creates <see cref="IRandomVectorScorer"/> from an ordinal.
/// </summary>
public interface IRandomVectorScorerSupplier
{
    /// <summary>
    /// This creates a <see cref="IUpdateableRandomVectorScorer"/> for scoring random nodes in batches against
    /// an ordinal.
    /// </summary>
    /// <returns>a new <see cref="IUpdateableRandomVectorScorer"/></returns>
    IUpdateableRandomVectorScorer GetScorer();
    /// <summary>
    /// Make a copy of the supplier, which will copy the underlying vectorValues so the copy is safe to
    /// be used in other threads.
    /// </summary>
    IRandomVectorScorerSupplier Copy();
}
