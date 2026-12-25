using Lucene.Index;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// Provides mechanisms to score vectors that are stored in a flat file The purpose of this class is
/// for providing flexibility to the codec utilizing the vectors
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IFlatVectorsScorer
{
    /// <summary>
    /// Returns a <see cref="IRandomVectorScorerSupplier"/> that can be used to score vectors
    /// </summary>
    /// <param name="similarityFunction">the similarity function to use</param>
    /// <param name="vectorValues">the vector values to score</param>
    /// <returns>a <see cref="IRandomVectorScorerSupplier"/> that can be used to score vectors</returns>
    /// <exception cref="IOException">if an I/O error occurs</exception>
    IRandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues);
    /// <summary>
    /// Returns a <see cref="IRandomVectorScorer"/> for the given set of vectors and target vector.
    /// </summary>
    /// <param name="similarityFunction">the similarity function to use</param>
    /// <param name="vectorValues">the vector values to score</param>
    /// <param name="target">the target vector</param>
    /// <returns>a <see cref="IRandomVectorScorer"/> for the given field and target vector.</returns>
    /// <exception cref="IOException">if an I/O error occurs when reading from the index.</exception>
    IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target);
    /// <summary>
    /// Returns a <see cref="IRandomVectorScorer"/> for the given set of vectors and target vector.
    /// </summary>
    /// <param name="similarityFunction">the similarity function to use</param>
    /// <param name="vectorValues">the vector values to score</param>
    /// <param name="target">the target vector</param>
    /// <returns>a <see cref="IRandomVectorScorer"/> for the given field and target vector.</returns>
    /// <exception cref="IOException">if an I/O error occurs when reading from the index.</exception>
    IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target);

    IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, short[] target);

    static void CheckDimensions(int queryLen, int fieldLen)
    {
        if (queryLen != fieldLen)
        {
            throw new ArgumentException("vector query dimension: " + queryLen + " differs from field dimension: " + fieldLen);
        }
    }
}
