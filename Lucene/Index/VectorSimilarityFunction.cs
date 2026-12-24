using static Lucene.Util.VectorUtil;

namespace Lucene.Index;

/// <summary>
/// Vector similarity function; used in search to return top K most similar vectors to a target
/// vector. This is a label describing the method used during indexing and searching of the vectors
/// in order to determine the nearest neighbors.
/// </summary>
public enum VectorSimilarityFunction
{
    // Euclidean distance
     // /**
    //  * Euclidean distance
    //  */
    // EUCLIDEAN {
    //
    //     @Override
    //     public float compare(float[] v1, float[] v2) {
    //         return normalizeDistanceToUnitInterval(squareDistance(v1, v2));
    //     }
    //
    //     @Override
    //     public float compare(byte[] v1, byte[] v2) {
    //         return 1 / (1f + squareDistance(v1, v2));
    //     }
    // }
    //
    /// <summary>
    /// Euclidean distance
    /// </summary>
    EUCLIDEAN,
    // Dot product. NOTE: this similarity is intended as an optimized way to perform cosine
    // similarity. In order to use it, all vectors must be normalized, including both document and
    // query vectors. Using dot product with vectors that are not normalized can result in errors or
    // poor search results. Floating point vectors must be normalized to be of unit length, while byte
    // vectors should simply all have the same norm.
     // /**
    //  * Dot product. NOTE: this similarity is intended as an optimized way to perform cosine
    //  * similarity. In order to use it, all vectors must be normalized, including both document and
    //  * query vectors. Using dot product with vectors that are not normalized can result in errors or
    //  * poor search results. Floating point vectors must be normalized to be of unit length, while byte
    //  * vectors should simply all have the same norm.
    //  */
    // DOT_PRODUCT {
    //
    //     @Override
    //     public float compare(float[] v1, float[] v2) {
    //         return normalizeToUnitInterval(dotProduct(v1, v2));
    //     }
    //
    //     @Override
    //     public float compare(byte[] v1, byte[] v2) {
    //         return dotProductScore(v1, v2);
    //     }
    // }
    //
    /// <summary>
    /// Dot product. NOTE: this similarity is intended as an optimized way to perform cosine
    /// similarity. In order to use it, all vectors must be normalized, including both document and
    /// query vectors. Using dot product with vectors that are not normalized can result in errors or
    /// poor search results. Floating point vectors must be normalized to be of unit length, while byte
    /// vectors should simply all have the same norm.
    /// </summary>
    DOT_PRODUCT,
    // Cosine similarity. NOTE: the preferred way to perform cosine similarity is to normalize all
    // vectors to unit length, and instead use {@link VectorSimilarityFunction#DOT_PRODUCT}. You
    // should only use this function if you need to preserve the original vectors and cannot normalize
    // them in advance. The similarity score is normalised to assure it is positive.
     // /**
    //  * Cosine similarity. NOTE: the preferred way to perform cosine similarity is to normalize all
    //  * vectors to unit length, and instead use {@link VectorSimilarityFunction#DOT_PRODUCT}. You
    //  * should only use this function if you need to preserve the original vectors and cannot normalize
    //  * them in advance. The similarity score is normalised to assure it is positive.
    //  */
    //
    //     @Override
    //     public float compare(float[] v1, float[] v2) {
    //         return normalizeToUnitInterval(cosine(v1, v2));
    //     }
    //
    //     @Override
    //     public float compare(byte[] v1, byte[] v2) {
    //         return (1 + cosine(v1, v2)) / 2;
    //     }
    // }
    //
    /// <summary>
    /// Cosine similarity. NOTE: the preferred way to perform cosine similarity is to normalize all
    /// vectors to unit length, and instead use <see cref="VectorSimilarityFunction.DOT_PRODUCT"/>. You
    /// should only use this function if you need to preserve the original vectors and cannot normalize
    /// them in advance. The similarity score is normalised to assure it is positive.
    /// </summary>
    COSINE,
    // /**
    //  * Maximum inner product. This is like {@link VectorSimilarityFunction#DOT_PRODUCT}, but does not
    //  * require normalization of the inputs. Should be used when the embedding vectors store useful
    //  * information within the vector magnitude
    //  */
    /// <summary>
    /// Maximum inner product. This is like <see cref="VectorSimilarityFunction.DOT_PRODUCT"/>, but does not
    /// require normalization of the inputs. Should be used when the embedding vectors store useful
    /// information within the vector magnitude
    /// </summary>
    MAXIMUM_INNER_PRODUCT
}

public static class VectorSimilarityFunctionUtils
{
    public static float Compare(this VectorSimilarityFunction vsf, byte[] v1, byte[] v2)
    {
        switch (vsf)
        {
            case VectorSimilarityFunction.EUCLIDEAN:
                return 1 / (1f + SquareDistance(v1, v2));
            case VectorSimilarityFunction.DOT_PRODUCT:
                return DotProductScore(v1, v2);
            case VectorSimilarityFunction.COSINE:
                return (1 + Cosine(v1, v2)) / 2;
            case VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT:
                return ScaleMaxInnerProductScore(DotProduct(v1, v2));
            default:
                throw new NotImplementedException();
        }
    }

    public static float Compare(this VectorSimilarityFunction vsf, float[] v1, float[] v2)
    {
        switch (vsf)
        {
            case VectorSimilarityFunction.EUCLIDEAN:
                return 1 / (1 + SquareDistance(v1, v2));
            case VectorSimilarityFunction.DOT_PRODUCT:
                return Math.Max((1 + DotProduct(v1, v2)) / 2, 0);
            case VectorSimilarityFunction.COSINE:
                return Math.Max((1 + Cosine(v1, v2)) / 2, 0);
            case VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT:
                return ScaleMaxInnerProductScore(DotProduct(v1, v2));
            default:
                throw new NotImplementedException();
        }
    }

    /// <summary>
    /// Calculates a similarity score between the two vectors with a specified function. Higher
    /// similarity scores correspond to closer vectors. Each short represents a vector dimension.
    /// </summary>
    /// <param name = "v1">a vector</param>
    /// <param name = "v2">another vector, of the same dimension</param>
    /// <returns>the value of the similarity function applied to the two vectors</returns>
    public static float Compare(this VectorSimilarityFunction vsf, short[] v1, short[] v2)
    {
        switch (vsf)
        {
            case VectorSimilarityFunction.EUCLIDEAN:
                return NormalizeDistanceToUnitInterval(SquareDistance(v1, v2));
            case VectorSimilarityFunction.DOT_PRODUCT:
                return NormalizeToUnitInterval(DotProduct(v1, v2));
            case VectorSimilarityFunction.COSINE:
                return NormalizeToUnitInterval(Cosine(v1, v2));
            case VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT:
                return ScaleMaxInnerProductScore(DotProduct(v1, v2));
            default:
                throw new NotImplementedException();
        }
    }
}
