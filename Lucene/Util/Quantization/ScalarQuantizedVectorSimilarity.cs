using static Lucene.Util.VectorUtil;
using static Lucene.Index.VectorSimilarityFunction;
using Lucene.Index;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Util.Quantization;
public interface ScalarQuantizedVectorSimilarity
{
    /// <summary>
    /// Creates a {@link ScalarQuantizedVectorSimilarity} from a {@link VectorSimilarityFunction} and
    /// the constant multiplier used for quantization.
    /// </summary>
    /// <param name = "sim">similarity function</param>
    /// <param name = "constMultiplier">constant multiplier used for quantization</param>
    /// <param name = "bits">number of bits used for quantization</param>
    /// <returns>a {@link ScalarQuantizedVectorSimilarity} that applies the appropriate corrections</returns>
    static ScalarQuantizedVectorSimilarity FromVectorSimilarity(VectorSimilarityFunction sim, float constMultiplier, byte bits)
    {
        return sim switch
        {
            EUCLIDEAN => new Euclidean(constMultiplier),
            COSINE or DOT_PRODUCT => new DotProduct(constMultiplier, bits <= 4 ? VectorUtil.Int4DotProduct : VectorUtil.Uint8DotProduct),
            MAXIMUM_INNER_PRODUCT => new MaximumInnerProduct(constMultiplier, bits <= 4 ? VectorUtil.Int4DotProduct : VectorUtil.Uint8DotProduct)};
    }

    float Score(byte[] queryVector, float queryVectorOffset, byte[] storedVector, float vectorOffset);
    /// <summary>
    /// Calculates euclidean distance on quantized vectors, applying the appropriate corrections
    /// </summary>
    internal class Euclidean : ScalarQuantizedVectorSimilarity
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
    internal class DotProduct : ScalarQuantizedVectorSimilarity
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
    internal class MaximumInnerProduct : ScalarQuantizedVectorSimilarity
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