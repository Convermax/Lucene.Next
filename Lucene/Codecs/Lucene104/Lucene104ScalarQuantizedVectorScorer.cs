using static Lucene.Index.VectorSimilarityFunction;
using static Lucene.Util.Quantization.QuantizedByteVectorValues.ScalarEncoding;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Util.Quantization;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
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

namespace Lucene.Codecs.Lucene104;
public class Lucene104ScalarQuantizedVectorScorer : FlatVectorsScorer
{
    private readonly FlatVectorsScorer nonQuantizedDelegate;
    public Lucene104ScalarQuantizedVectorScorer(FlatVectorsScorer nonQuantizedDelegate)
    {
        this.nonQuantizedDelegate = nonQuantizedDelegate;
    }

    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        if (vectorValues is QuantizedByteVectorValues qv)
        {
            return new ScalarQuantizedVectorScorerSupplier(qv, similarityFunction);
        }

        // It is possible to get to this branch during initial indexing and flush
        return nonQuantizedDelegate.GetRandomVectorScorerSupplier(similarityFunction, vectorValues);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        if (vectorValues is QuantizedByteVectorValues qv)
        {
            FlatVectorsScorer.CheckDimensions(target.Length, qv.Dimension());
            // We make a copy as the quantization process mutates the input
            return GetRandomQuantizedVectorScorer(similarityFunction, qv, ArrayUtil.CopyArray(target));
        }

        // It is possible to get to this branch during initial indexing and flush
        return nonQuantizedDelegate.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        FlatVectorsScorer.CheckDimensions(target.Length, vectorValues.Dimension());
        return nonQuantizedDelegate.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, short[] target)
    {
        if (vectorValues is QuantizedByteVectorValues qv)
        {
            FlatVectorsScorer.CheckDimensions(target.Length, qv.Dimension());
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
    /// Quantizes {@code query} against the centroid of {@code qv} and returns a scorer over the
    /// quantized vectors. {@code query} is modified in place.
    /// </summary>
    private RandomVectorScorer GetRandomQuantizedVectorScorer(VectorSimilarityFunction similarityFunction, QuantizedByteVectorValues qv, float[] query)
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

        if (similarityFunction == COSINE)
        {
            VectorUtil.L2normalize(query);
        }

        var targetCorrectiveTerms = quantizer.ScalarQuantize(query, scratch, scalarEncoding.GetQueryBits(), qv.GetCentroid());
        // for asymmetric encodings with 4-bit query, we need to transpose the nibbles for fast
        // scoring comparisons
        if (scalarEncoding == ScalarEncoding.SINGLE_BIT_QUERY_NIBBLE || scalarEncoding == ScalarEncoding.DIBIT_QUERY_NIBBLE)
        {
            OptimizedScalarQuantizer.TransposeHalfByte(scratch, targetQuantized);
        }

        return new AnonymousAbstractRandomVectorScorer(qv, targetQuantized, targetCorrectiveTerms, similarityFunction);
    }

    private sealed class AnonymousAbstractRandomVectorScorer : RandomVectorScorer.AbstractRandomVectorScorer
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

    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, QuantizedByteVectorValues scoringVectors, QuantizedByteVectorValues targetVectors)
    {
        return new AsymmetricQuantizedRandomVectorScorerSupplier(scoringVectors, targetVectors, similarityFunction);
    }

    public override string ToString()
    {
        return "Lucene104ScalarQuantizedVectorScorer(nonQuantizedDelegate=" + nonQuantizedDelegate + ")";
    }

    internal class AsymmetricQuantizedRandomVectorScorerSupplier : RandomVectorScorerSupplier
    {
        private readonly QuantizedByteVectorValues queryVectors;
        private readonly QuantizedByteVectorValues targetVectors;
        private readonly VectorSimilarityFunction similarityFunction;
        internal AsymmetricQuantizedRandomVectorScorerSupplier(QuantizedByteVectorValues queryVectors, QuantizedByteVectorValues targetVectors, VectorSimilarityFunction similarityFunction)
        {
            if (Asserts.Enabled && !(targetVectors.GetScalarEncoding().IsAsymmetric()))
                throw new InvalidOperationException("targetVectors.GetScalarEncoding().IsAsymmetric()");
            this.queryVectors = queryVectors;
            this.targetVectors = targetVectors;
            this.similarityFunction = similarityFunction;
        }

        public virtual UpdateableRandomVectorScorer Scorer()
        {
            QuantizedByteVectorValues targetVectors = this.targetVectors.Copy();
            QuantizedByteVectorValues queryVectors = this.queryVectors.Copy();
            return new AnonymousAbstractUpdateableRandomVectorScorer(targetVectors, queryVectors, this);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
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

        public virtual RandomVectorScorerSupplier Copy()
        {
            return new AsymmetricQuantizedRandomVectorScorerSupplier(queryVectors.Copy(), targetVectors.Copy(), similarityFunction);
        }
    }

    private sealed class ScalarQuantizedVectorScorerSupplier : RandomVectorScorerSupplier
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

        public UpdateableRandomVectorScorer Scorer()
        {
            return new AnonymousAbstractUpdateableRandomVectorScorer1(values, this);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer1 : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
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
                    case UNSIGNED_BYTE:
                    case SEVEN_BIT:
                        targetVector = rawTargetVector;
                        break;
                    case PACKED_NIBBLE:
                    {
                        if (targetVector == null)
                        {
                            targetVector = new byte[OptimizedScalarQuantizer.Discretize(this.pclass.values.Dimension(), 2)];
                        }

                        OffHeapScalarQuantizedVectorValues.UnpackNibbles(rawTargetVector, targetVector);
                        break;
                    }

                    case SINGLE_BIT_QUERY_NIBBLE:
                    case DIBIT_QUERY_NIBBLE:
                    {
                        throw new InvalidOperationException(this.pclass.values.GetScalarEncoding().Name() + " encoding is not supported for symmetric quantization");
                    }
                }

                targetCorrectiveTerms = this.pclass.targetValues.GetCorrectiveTerms(node);
            }

            private readonly Lucene.Index.KnnVectorValues values;
            private readonly ScalarQuantizedVectorScorerSupplier pclass;
            public AnonymousAbstractUpdateableRandomVectorScorer1(Lucene.Index.KnnVectorValues values, ScalarQuantizedVectorScorerSupplier pclass) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
            }
        }

        public RandomVectorScorerSupplier Copy()
        {
            return new ScalarQuantizedVectorScorerSupplier(values.Copy(), similarity);
        }
    }

    private static readonly float[] SCALE_LUT = new float[]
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
            UNSIGNED_BYTE => VectorUtil.Uint8DotProduct(quantizedQuery, quantizedDoc),
            SEVEN_BIT => VectorUtil.DotProduct(quantizedQuery, quantizedDoc),
            PACKED_NIBBLE => VectorUtil.Int4DotProductSinglePacked(quantizedQuery, quantizedDoc),
            SINGLE_BIT_QUERY_NIBBLE => VectorUtil.Int4BitDotProduct(quantizedQuery, quantizedDoc),
            DIBIT_QUERY_NIBBLE => VectorUtil.Int4DibitDotProduct(quantizedQuery, quantizedDoc)};
        OptimizedScalarQuantizer.QuantizationResult indexCorrections = targetVectors.GetCorrectiveTerms(targetOrd);
        float queryScale = SCALE_LUT[scalarEncoding.GetQueryBits() - 1];
        float scale = SCALE_LUT[scalarEncoding.GetBits() - 1];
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
        if (similarityFunction == EUCLIDEAN)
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
            if (similarityFunction == MAXIMUM_INNER_PRODUCT)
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