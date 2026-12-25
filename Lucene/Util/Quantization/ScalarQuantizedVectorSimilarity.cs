using Lucene.Index;
using static Lucene.Util.VectorUtil;

namespace Lucene.Util.Quantization;

/// <summary>
/// Calculates and adjust the scores correctly for quantized vectors given the scalar quantization
/// parameters
/// </summary>
public interface IScalarQuantizedVectorSimilarity
{
    /// <summary>
    /// Creates a <see cref="IScalarQuantizedVectorSimilarity"/> from a <see cref="VectorSimilarityFunction"/> and
    /// the constant multiplier used for quantization.
    /// </summary>
    /// <param name="sim">similarity function</param>
    /// <param name="constMultiplier">constant multiplier used for quantization</param>
    /// <param name="bits">number of bits used for quantization</param>
    /// <returns>a <see cref="IScalarQuantizedVectorSimilarity"/> that applies the appropriate corrections</returns>
    static IScalarQuantizedVectorSimilarity FromVectorSimilarity(VectorSimilarityFunction sim, float constMultiplier, byte bits)
    {
        return sim switch
        {
            VectorSimilarityFunction.Euclidean => new Euclidean(constMultiplier),
            VectorSimilarityFunction.Cosine or VectorSimilarityFunction.DotProduct => new DotProduct(constMultiplier, bits <= 4 ? VectorUtil.Int4DotProduct : VectorUtil.Uint8DotProduct),
            VectorSimilarityFunction.MaximumInnerProduct => new MaximumInnerProduct(constMultiplier, bits <= 4 ? VectorUtil.Int4DotProduct : VectorUtil.Uint8DotProduct)
        };
    }

    float Score(byte[] queryVector, float queryVectorOffset, byte[] storedVector, float vectorOffset);
    /// <summary>
    /// Calculates euclidean distance on quantized vectors, applying the appropriate corrections
    /// </summary>
    internal class Euclidean : IScalarQuantizedVectorSimilarity
    {
        private readonly float constMultiplier;
        public Euclidean(float constMultiplier)
        {
            this.constMultiplier = constMultiplier;
        }

        public virtual float Score(byte[] queryVector, float queryVectorOffset, byte[] storedVector, float vectorOffset)
        {
            int squareDistance = VectorUtil.Uint8SquareDistance(storedVector, queryVector);
            float adjustedDistance = squareDistance * constMultiplier;
            return 1 / (1F + adjustedDistance);
        }
    }

    /// <summary>
    /// Calculates dot product on quantized vectors, applying the appropriate corrections
    /// </summary>
    internal class DotProduct : IScalarQuantizedVectorSimilarity
    {
        private readonly float constMultiplier;
        private readonly ByteVectorComparator comparator;
        public DotProduct(float constMultiplier, ByteVectorComparator comparator)
        {
            this.constMultiplier = constMultiplier;
            this.comparator = comparator;
        }

        public virtual float Score(byte[] queryVector, float queryOffset, byte[] storedVector, float vectorOffset)
        {
            int dotProduct = comparator(storedVector, queryVector);
            // For the current implementation of scalar quantization, all dotproducts should be >= 0;
            if (Asserts.Enabled && !(dotProduct >= 0))
                throw new InvalidOperationException("dotProduct>=0");
            float adjustedDistance = dotProduct * constMultiplier + queryOffset + vectorOffset;
            return Math.Max((1 + adjustedDistance) / 2, 0);
        }
    }

    /// <summary>
    /// Calculates max inner product on quantized vectors, applying the appropriate corrections
    /// </summary>
    internal class MaximumInnerProduct : IScalarQuantizedVectorSimilarity
    {
        private readonly float constMultiplier;
        private readonly ByteVectorComparator comparator;
        public MaximumInnerProduct(float constMultiplier, ByteVectorComparator comparator)
        {
            this.constMultiplier = constMultiplier;
            this.comparator = comparator;
        }

        public virtual float Score(byte[] queryVector, float queryOffset, byte[] storedVector, float vectorOffset)
        {
            int dotProduct = comparator(storedVector, queryVector);
            // For the current implementation of scalar quantization, all dotproducts should be >= 0;
            if (Asserts.Enabled && !(dotProduct >= 0))
                throw new InvalidOperationException("dotProduct>=0");
            float adjustedDistance = dotProduct * constMultiplier + queryOffset + vectorOffset;
            return ScaleMaxInnerProductScore(adjustedDistance);
        }
    }

    /// <summary>
    /// Compares two byte vectors
    /// </summary>
    public delegate int ByteVectorComparator(byte[] v1, byte[] v2);
}
