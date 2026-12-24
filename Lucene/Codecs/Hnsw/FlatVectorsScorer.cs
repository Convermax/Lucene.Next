using Lucene.Index;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

public interface FlatVectorsScorer
{
    /// <summary>
    /// Returns a {@link RandomVectorScorerSupplier} that can be used to score vectors
    /// </summary>
    /// <param name = "similarityFunction">the similarity function to use</param>
    /// <param name = "vectorValues">the vector values to score</param>
    /// <returns>a {@link RandomVectorScorerSupplier} that can be used to score vectors</returns>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues);
    /// <summary>
    /// Returns a {@link RandomVectorScorer} for the given set of vectors and target vector.
    /// </summary>
    /// <param name = "similarityFunction">the similarity function to use</param>
    /// <param name = "vectorValues">the vector values to score</param>
    /// <param name = "target">the target vector</param>
    /// <returns>a {@link RandomVectorScorer} for the given field and target vector.</returns>
    /// <exception cref = "IOException">if an I/O error occurs when reading from the index.</exception>
    RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target);
    /// <summary>
    /// Returns a {@link RandomVectorScorer} for the given set of vectors and target vector.
    /// </summary>
    /// <param name = "similarityFunction">the similarity function to use</param>
    /// <param name = "vectorValues">the vector values to score</param>
    /// <param name = "target">the target vector</param>
    /// <returns>a {@link RandomVectorScorer} for the given field and target vector.</returns>
    /// <exception cref = "IOException">if an I/O error occurs when reading from the index.</exception>
    RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target);

    RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, short[] target);

    static void CheckDimensions(int queryLen, int fieldLen)
    {
        if (queryLen != fieldLen)
        {
            throw new ArgumentException("vector query dimension: " + queryLen + " differs from field dimension: " + fieldLen);
        }
    }
}
