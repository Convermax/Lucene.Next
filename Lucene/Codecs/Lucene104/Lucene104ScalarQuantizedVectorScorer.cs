using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Util.Quantization;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// Vector scorer over OptimizedScalarQuantized vectors
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Lucene104ScalarQuantizedVectorScorer : IFlatVectorsScorer
{
    private readonly IFlatVectorsScorer nonQuantizedDelegate;
    public Lucene104ScalarQuantizedVectorScorer(IFlatVectorsScorer nonQuantizedDelegate)
    {
        this.nonQuantizedDelegate = nonQuantizedDelegate;
    }

    public virtual IRandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        if (vectorValues is QuantizedByteVectorValues qv)
        {
            return new ScalarQuantizedVectorScorerSupplier(qv, similarityFunction);
        }

        // It is possible to get to this branch during initial indexing and flush
        return nonQuantizedDelegate.GetRandomVectorScorerSupplier(similarityFunction, vectorValues);
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        if (vectorValues is QuantizedByteVectorValues qv)
        {
            IFlatVectorsScorer.CheckDimensions(target.Length, qv.Dimension());
            // We make a copy as the quantization process mutates the input
            return GetRandomQuantizedVectorScorer(similarityFunction, qv, ArrayUtil.CopyArray(target));
        }

        // It is possible to get to this branch during initial indexing and flush
        return nonQuantizedDelegate.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        IFlatVectorsScorer.CheckDimensions(target.Length, vectorValues.Dimension());
        return nonQuantizedDelegate.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, short[] target)
    {
        if (vectorValues is QuantizedByteVectorValues qv)
        {
            IFlatVectorsScorer.CheckDimensions(target.Length, qv.Dimension());
            // Quantization operates on fp32, so inflate the fp16 query first
            // TODO: quantize fp16 directly, see https://github.com/apache/lucene/issues/16533
            float[] inflated = new float[target.Length];
            for (int i = 0; i < target.Length; i++)
            {
                inflated[i] = FloatUtils.Float16ToFloat(target[i]);
            }

            return GetRandomQuantizedVectorScorer(similarityFunction, qv, inflated);
        }
        // It is possible to get to this branch during initial indexing and flush
        return nonQuantizedDelegate.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    /// <summary>
    /// Quantizes <c>query</c> against the centroid of <c>qv</c> and returns a scorer over the
    /// quantized vectors. <c>query</c> is modified in place.
    /// </summary>
    private IRandomVectorScorer GetRandomQuantizedVectorScorer(VectorSimilarityFunction similarityFunction, QuantizedByteVectorValues qv, float[] query)
    {
        OptimizedScalarQuantizer quantizer = qv.GetQuantizer();
        ScalarEncoding scalarEncoding = qv.GetScalarEncoding();
        byte[] scratch = new byte[scalarEncoding.GetDiscreteDimensions(qv.Dimension())];
        byte[] targetQuantized;
        if (scalarEncoding.IsAsymmetric() == false)
        {
            targetQuantized = scratch;
        }
        else
        {
            // This is asymmetric quantization, we will pack the vector
            targetQuantized = new byte[scalarEncoding.GetQueryPackedLength(scratch.Length)];
        }

        if (similarityFunction == VectorSimilarityFunction.Cosine)
        {
            VectorUtil.L2normalize(query);
        }

        var targetCorrectiveTerms = quantizer.ScalarQuantize(query, scratch, scalarEncoding.GetQueryBits(), qv.GetCentroid());
        // for asymmetric encodings with 4-bit query, we need to transpose the nibbles for fast
        // scoring comparisons
        if (scalarEncoding == ScalarEncoding.SingleBitQueryNibble || scalarEncoding == ScalarEncoding.DibitQueryNibble)
        {
            OptimizedScalarQuantizer.TransposeHalfByte(scratch, targetQuantized);
        }

        return new AnonymousAbstractRandomVectorScorer(qv, targetQuantized, targetCorrectiveTerms, similarityFunction);
    }

    private sealed class AnonymousAbstractRandomVectorScorer : IRandomVectorScorer.AbstractRandomVectorScorer
    {
        public override float Score(int node)
        {
            return QuantizedScore(targetQuantized, targetCorrectiveTerms, qv, node, similarityFunction);
        }

        private readonly QuantizedByteVectorValues qv;
        private readonly byte[] targetQuantized;
        private readonly OptimizedScalarQuantizer.QuantizationResult targetCorrectiveTerms;
        private readonly VectorSimilarityFunction similarityFunction;
        public AnonymousAbstractRandomVectorScorer(QuantizedByteVectorValues qv, byte[] targetQuantized, OptimizedScalarQuantizer.QuantizationResult targetCorrectiveTerms, VectorSimilarityFunction similarityFunction) : base(qv)
        {
            this.qv = qv;
            this.targetQuantized = targetQuantized;
            this.targetCorrectiveTerms = targetCorrectiveTerms;
            this.similarityFunction = similarityFunction;
        }
    }

    public virtual IRandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, QuantizedByteVectorValues scoringVectors, QuantizedByteVectorValues targetVectors)
    {
        return new AsymmetricQuantizedRandomVectorScorerSupplier(scoringVectors, targetVectors, similarityFunction);
    }

    public override string ToString()
    {
        return "Lucene104ScalarQuantizedVectorScorer(nonQuantizedDelegate=" + nonQuantizedDelegate + ")";
    }

    internal class AsymmetricQuantizedRandomVectorScorerSupplier : IRandomVectorScorerSupplier
    {
        private readonly QuantizedByteVectorValues queryVectors;
        private readonly QuantizedByteVectorValues targetVectors;
        private readonly VectorSimilarityFunction similarityFunction;
        internal AsymmetricQuantizedRandomVectorScorerSupplier(QuantizedByteVectorValues queryVectors, QuantizedByteVectorValues targetVectors, VectorSimilarityFunction similarityFunction)
        {
            if (Asserts.Enabled && !targetVectors.GetScalarEncoding().IsAsymmetric())
                throw new InvalidOperationException("targetVectors.GetScalarEncoding().IsAsymmetric()");
            this.queryVectors = queryVectors;
            this.targetVectors = targetVectors;
            this.similarityFunction = similarityFunction;
        }

        public virtual IUpdateableRandomVectorScorer Scorer()
        {
            QuantizedByteVectorValues targetVectors = this.targetVectors.Copy();
            QuantizedByteVectorValues queryVectors = this.queryVectors.Copy();
            return new AnonymousAbstractUpdateableRandomVectorScorer(targetVectors, queryVectors, this);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer : IUpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
        {
            private OptimizedScalarQuantizer.QuantizationResult queryCorrections = null;
            private byte[] vector = null;
            public override void SetScoringOrdinal(int node)
            {
                vector = queryVectors.VectorValue(node);
                queryCorrections = queryVectors.GetCorrectiveTerms(node);
            }

            public override float Score(int node)
            {
                if (vector == null || queryCorrections == null)
                {
                    throw new InvalidOperationException("setScoringOrdinal was not called");
                }

                return QuantizedScore(vector, queryCorrections, targetVectors, node, this.pclass.similarityFunction);
            }

            private readonly QuantizedByteVectorValues targetVectors;
            private readonly QuantizedByteVectorValues queryVectors;
            private readonly AsymmetricQuantizedRandomVectorScorerSupplier pclass;
            public AnonymousAbstractUpdateableRandomVectorScorer(QuantizedByteVectorValues targetVectors, QuantizedByteVectorValues queryVectors, AsymmetricQuantizedRandomVectorScorerSupplier pclass) : base(targetVectors)
            {
                this.targetVectors = targetVectors;
                this.queryVectors = queryVectors;
                this.pclass = pclass;
            }
        }

        public virtual IRandomVectorScorerSupplier Copy()
        {
            return new AsymmetricQuantizedRandomVectorScorerSupplier(queryVectors.Copy(), targetVectors.Copy(), similarityFunction);
        }
    }

    private sealed class ScalarQuantizedVectorScorerSupplier : IRandomVectorScorerSupplier
    {
        private readonly QuantizedByteVectorValues targetValues;
        private readonly QuantizedByteVectorValues values;
        private readonly VectorSimilarityFunction similarity;
        public ScalarQuantizedVectorScorerSupplier(QuantizedByteVectorValues values, VectorSimilarityFunction similarity)
        {
            if (Asserts.Enabled && !(values.GetScalarEncoding().IsAsymmetric() == false))
                throw new InvalidOperationException("values.GetScalarEncoding().IsAsymmetric()==false");
            this.targetValues = values.Copy();
            this.values = values;
            this.similarity = similarity;
        }

        public IUpdateableRandomVectorScorer Scorer()
        {
            return new AnonymousAbstractUpdateableRandomVectorScorer1(values, this);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer1 : IUpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
        {
            private byte[] targetVector;
            private OptimizedScalarQuantizer.QuantizationResult targetCorrectiveTerms;
            public override float Score(int node)
            {
                return QuantizedScore(targetVector, targetCorrectiveTerms, this.pclass.values, node, this.pclass.similarity);
            }

            public override void SetScoringOrdinal(int node)
            {
                var rawTargetVector = this.pclass.targetValues.VectorValue(node);
                switch (this.pclass.values.GetScalarEncoding())
                {
                    case ScalarEncoding.UnsignedByte:
                    case ScalarEncoding.SevenBit:
                        targetVector = rawTargetVector;
                        break;
                    case ScalarEncoding.PackedNibble:
                        {
                            if (targetVector == null)
                            {
                                targetVector = new byte[OptimizedScalarQuantizer.Discretize(this.pclass.values.Dimension(), 2)];
                            }

                            OffHeapScalarQuantizedVectorValues.UnpackNibbles(rawTargetVector, targetVector);
                            break;
                        }

                    case ScalarEncoding.SingleBitQueryNibble:
                    case ScalarEncoding.DibitQueryNibble:
                        {
                            throw new InvalidOperationException(this.pclass.values.GetScalarEncoding().Name() + " encoding is not supported for symmetric quantization");
                        }
                }

                targetCorrectiveTerms = this.pclass.targetValues.GetCorrectiveTerms(node);
            }

            private readonly ScalarQuantizedVectorScorerSupplier pclass;
            public AnonymousAbstractUpdateableRandomVectorScorer1(KnnVectorValues values, ScalarQuantizedVectorScorerSupplier pclass) : base(values)
            {
                this.pclass = pclass;
            }
        }

        public IRandomVectorScorerSupplier Copy()
        {
            return new ScalarQuantizedVectorScorerSupplier(values.Copy(), similarity);
        }
    }

    private static readonly float[] ScaleLut = new float[]
    {
        1F,
        1F / ((1 << 2) - 1),
        1F / ((1 << 3) - 1),
        1F / ((1 << 4) - 1),
        1F / ((1 << 5) - 1),
        1F / ((1 << 6) - 1),
        1F / ((1 << 7) - 1),
        1F / ((1 << 8) - 1)
    };
    private static float QuantizedScore(byte[] quantizedQuery, OptimizedScalarQuantizer.QuantizationResult queryCorrections, QuantizedByteVectorValues targetVectors, int targetOrd, VectorSimilarityFunction similarityFunction)
    {
        var scalarEncoding = targetVectors.GetScalarEncoding();
        byte[] quantizedDoc = targetVectors.VectorValue(targetOrd);
        float qcDist = scalarEncoding switch
        {
            ScalarEncoding.UnsignedByte => VectorUtil.Uint8DotProduct(quantizedQuery, quantizedDoc),
            ScalarEncoding.SevenBit => VectorUtil.DotProduct(quantizedQuery, quantizedDoc),
            ScalarEncoding.PackedNibble => VectorUtil.Int4DotProductSinglePacked(quantizedQuery, quantizedDoc),
            ScalarEncoding.SingleBitQueryNibble => VectorUtil.Int4BitDotProduct(quantizedQuery, quantizedDoc),
            ScalarEncoding.DibitQueryNibble => VectorUtil.Int4DibitDotProduct(quantizedQuery, quantizedDoc)
        };
        OptimizedScalarQuantizer.QuantizationResult indexCorrections = targetVectors.GetCorrectiveTerms(targetOrd);
        float queryScale = ScaleLut[scalarEncoding.GetQueryBits() - 1];
        float scale = ScaleLut[scalarEncoding.GetBits() - 1];
        float x1 = indexCorrections.quantizedComponentSum;
        float ax = indexCorrections.lowerInterval;
        // Here we must scale according to the bits
        float lx = (indexCorrections.upperInterval - ax) * scale;
        float ay = queryCorrections.lowerInterval;
        float ly = (queryCorrections.upperInterval - ay) * queryScale;
        float y1 = queryCorrections.quantizedComponentSum;
        float score = ax * ay * targetVectors.Dimension() + ay * lx * x1 + ax * ly * y1 + lx * ly * qcDist;
        // For euclidean, we need to invert the score and apply the additional correction, which is
        // assumed to be the squared l2norm of the centroid centered vectors.
        if (similarityFunction == VectorSimilarityFunction.Euclidean)
        {
            score = queryCorrections.additionalCorrection + indexCorrections.additionalCorrection - 2 * score;
            // Ensure that 'score' (the squared euclidean distance) is non-negative. The computed value
            // may be negative as a result of quantization loss.
            return 1 / (1F + Math.Max(score, 0F));
        }
        else
        {
            // For cosine and max inner product, we need to apply the additional correction, which is
            // assumed to be the non-centered dot-product between the vector and the centroid
            score += queryCorrections.additionalCorrection + indexCorrections.additionalCorrection - targetVectors.GetCentroidDP();
            if (similarityFunction == VectorSimilarityFunction.MaximumInnerProduct)
            {
                return VectorUtil.ScaleMaxInnerProductScore(score);
            }

            // Ensure that 'score' (a normalized dot product) is in [-1,1]. The computed value may be out
            // of bounds as a result of quantization loss.
            score = Math.Clamp(score, -1, 1);
            return (1F + score) / 2F;
        }
    }
}
