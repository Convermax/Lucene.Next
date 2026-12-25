using static Lucene.Util.VectorUtil;

namespace Lucene.Index;

/// <summary>
/// Vector similarity function; used in search to return top K most similar vectors to a target
/// vector. This is a label describing the method used during indexing and searching of the vectors
/// in order to determine the nearest neighbors.
/// </summary>
public enum VectorSimilarityFunction
{
    /// <summary>
    /// Euclidean distance
    /// </summary>
    Euclidean,
    /// <summary>
    /// Dot product. NOTE: this similarity is intended as an optimized way to perform cosine
    /// similarity. In order to use it, all vectors must be normalized, including both document and
    /// query vectors. Using dot product with vectors that are not normalized can result in errors or
    /// poor search results. Floating point vectors must be normalized to be of unit length, while byte
    /// vectors should simply all have the same norm.
    /// </summary>
    DotProduct,
    /// <summary>
    /// Cosine similarity. NOTE: the preferred way to perform cosine similarity is to normalize all
    /// vectors to unit length, and instead use <see cref="VectorSimilarityFunction.DotProduct"/>. You
    /// should only use this function if you need to preserve the original vectors and cannot normalize
    /// them in advance. The similarity score is normalised to assure it is positive.
    /// </summary>
    Cosine,
    /// <summary>
    /// Maximum inner product. This is like <see cref="VectorSimilarityFunction.DotProduct"/>, but does not
    /// require normalization of the inputs. Should be used when the embedding vectors store useful
    /// information within the vector magnitude
    /// </summary>
    MaximumInnerProduct
}

public static class VectorSimilarityFunctionExtensions
{
    public static float Compare(this VectorSimilarityFunction vsf, byte[] v1, byte[] v2)
    {
        switch (vsf)
        {
            case VectorSimilarityFunction.Euclidean:
                return 1 / (1f + SquareDistance(v1, v2));
            case VectorSimilarityFunction.DotProduct:
                return DotProductScore(v1, v2);
            case VectorSimilarityFunction.Cosine:
                return (1 + Cosine(v1, v2)) / 2;
            case VectorSimilarityFunction.MaximumInnerProduct:
                return ScaleMaxInnerProductScore(DotProduct(v1, v2));
            default:
                throw new NotImplementedException();
        }
    }

    public static float Compare(this VectorSimilarityFunction vsf, float[] v1, float[] v2)
    {
        switch (vsf)
        {
            case VectorSimilarityFunction.Euclidean:
                return 1 / (1 + SquareDistance(v1, v2));
            case VectorSimilarityFunction.DotProduct:
                return Math.Max((1 + DotProduct(v1, v2)) / 2, 0);
            case VectorSimilarityFunction.Cosine:
                return Math.Max((1 + Cosine(v1, v2)) / 2, 0);
            case VectorSimilarityFunction.MaximumInnerProduct:
                return ScaleMaxInnerProductScore(DotProduct(v1, v2));
            default:
                throw new NotImplementedException();
        }
    }

    /// <summary>
    /// Calculates a similarity score between the two vectors with a specified function. Higher
    /// similarity scores correspond to closer vectors. Each short represents a vector dimension.
    /// </summary>
    /// <param name="v1">a vector</param>
    /// <param name="v2">another vector, of the same dimension</param>
    /// <returns>the value of the similarity function applied to the two vectors</returns>
    public static float Compare(this VectorSimilarityFunction vsf, short[] v1, short[] v2)
    {
        switch (vsf)
        {
            case VectorSimilarityFunction.Euclidean:
                return NormalizeDistanceToUnitInterval(SquareDistance(v1, v2));
            case VectorSimilarityFunction.DotProduct:
                return NormalizeToUnitInterval(DotProduct(v1, v2));
            case VectorSimilarityFunction.Cosine:
                return NormalizeToUnitInterval(Cosine(v1, v2));
            case VectorSimilarityFunction.MaximumInnerProduct:
                return ScaleMaxInnerProductScore(DotProduct(v1, v2));
            default:
                throw new NotImplementedException();
        }
    }
}
