using static Lucene.Codecs.Hnsw.ScalarQuantizedVectorScorer;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Util.Quantization;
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

namespace Lucene.Codecs.Lucene99;
public class Lucene99ScalarQuantizedVectorScorer : FlatVectorsScorer
{
    private readonly FlatVectorsScorer nonQuantizedDelegate;
    public Lucene99ScalarQuantizedVectorScorer(FlatVectorsScorer flatVectorsScorer)
    {
        nonQuantizedDelegate = flatVectorsScorer;
    }

    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        if (vectorValues is LegacyQuantizedByteVectorValues quantizedByteVectorValues)
        {
            return new ScalarQuantizedRandomVectorScorerSupplier(quantizedByteVectorValues, similarityFunction);
        }

        // It is possible to get to this branch during initial indexing and flush
        return nonQuantizedDelegate.GetRandomVectorScorerSupplier(similarityFunction, vectorValues);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        if (vectorValues is LegacyQuantizedByteVectorValues quantizedByteVectorValues)
        {
            ScalarQuantizer scalarQuantizer = quantizedByteVectorValues.GetScalarQuantizer();
            byte[] targetBytes = new byte[target.Length];
            float offsetCorrection = QuantizeQuery(target, targetBytes, similarityFunction, scalarQuantizer);
            return FromVectorSimilarity(targetBytes, offsetCorrection, similarityFunction, scalarQuantizer.GetConstantMultiplier(), quantizedByteVectorValues);
        }

        // It is possible to get to this branch during initial indexing and flush
        return nonQuantizedDelegate.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        return nonQuantizedDelegate.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, short[] target)
    {
        // It is possible to get to this branch during initial indexing and flush
        return nonQuantizedDelegate.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    public override string ToString()
    {
        return "ScalarQuantizedVectorScorer(" + "nonQuantizedDelegate=" + nonQuantizedDelegate + ')';
    }

    internal static UpdateableRandomVectorScorer FromVectorSimilarity(byte[] targetBytes, float offsetCorrection, VectorSimilarityFunction sim, float constMultiplier, LegacyQuantizedByteVectorValues values)
    {
        FlatVectorsScorer.CheckDimensions(values.Dimension(), targetBytes.Length);
        return sim switch
        {
            VectorSimilarityFunction.EUCLIDEAN => new Euclidean(values, constMultiplier, targetBytes),
            VectorSimilarityFunction.COSINE or VectorSimilarityFunction.DOT_PRODUCT => DotProductFactory(targetBytes, offsetCorrection, constMultiplier, values, ((f) => Math.Max((1 + f) / 2, 0))),
            VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT => DotProductFactory(targetBytes, offsetCorrection, constMultiplier, values, VectorUtil.ScaleMaxInnerProductScore)};
    }

    private static UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer DotProductFactory(byte[] targetBytes, float offsetCorrection, float constMultiplier, LegacyQuantizedByteVectorValues values, FloatToFloatFunction scoreAdjustmentFunction)
    {
        if (values.GetScalarQuantizer().GetBits() <= 4)
        {
            if (values.GetVectorByteLength() != values.Dimension() && values.GetSlice() != null)
            {
                return new CompressedInt4DotProduct(values, constMultiplier, targetBytes, offsetCorrection, scoreAdjustmentFunction);
            }

            return new Int4DotProduct(values, constMultiplier, targetBytes, offsetCorrection, scoreAdjustmentFunction);
        }

        return new DotProduct(values, constMultiplier, targetBytes, offsetCorrection, scoreAdjustmentFunction);
    }

    private class Euclidean : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
    {
        private readonly float constMultiplier;
        private readonly byte[] targetBytes;
        private readonly BaseQuantizedByteVectorValues values;
        internal Euclidean(BaseQuantizedByteVectorValues values, float constMultiplier, byte[] targetBytes) : base(values)
        {
            this.values = values;
            this.constMultiplier = constMultiplier;
            this.targetBytes = targetBytes;
        }

        public override float Score(int node)
        {
            byte[] nodeVector = values.VectorValue(node);
            int squareDistance = VectorUtil.Uint8SquareDistance(nodeVector, targetBytes);
            float adjustedDistance = squareDistance * constMultiplier;
            return 1 / (1F + adjustedDistance);
        }

        public override void SetScoringOrdinal(int node)
        {
            Array.Copy(values.VectorValue(node), 0, targetBytes, 0, targetBytes.Length);
        }
    }

    /// <summary>
    /// Calculates dot product on quantized vectors, applying the appropriate corrections
    /// </summary>
    private class DotProduct : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
    {
        private readonly float constMultiplier;
        private readonly LegacyQuantizedByteVectorValues values;
        private readonly byte[] targetBytes;
        private float offsetCorrection;
        private readonly FloatToFloatFunction scoreAdjustmentFunction;
        public DotProduct(LegacyQuantizedByteVectorValues values, float constMultiplier, byte[] targetBytes, float offsetCorrection, FloatToFloatFunction scoreAdjustmentFunction) : base(values)
        {
            this.constMultiplier = constMultiplier;
            this.values = values;
            this.targetBytes = targetBytes;
            this.offsetCorrection = offsetCorrection;
            this.scoreAdjustmentFunction = scoreAdjustmentFunction;
        }

        public override float Score(int vectorOrdinal)
        {
            byte[] storedVector = values.VectorValue(vectorOrdinal);
            float vectorOffset = values.GetScoreCorrectionConstant(vectorOrdinal);
            int dotProduct = VectorUtil.Uint8DotProduct(storedVector, targetBytes);
            // For the current implementation of scalar quantization, all dotproducts should
            // be >= 0;
            if (Asserts.Enabled && !(dotProduct >= 0))
                throw new InvalidOperationException("dotProduct>=0");
            float adjustedDistance = dotProduct * constMultiplier + offsetCorrection + vectorOffset;
            return scoreAdjustmentFunction(adjustedDistance);
        }

        public override void SetScoringOrdinal(int node)
        {
            Array.Copy(values.VectorValue(node), 0, targetBytes, 0, targetBytes.Length);
            offsetCorrection = values.GetScoreCorrectionConstant(node);
        }
    }

    // TODO consider splitting this into two classes. right now the "query" vector
    // is always
    // decompressed
    // it could stay compressed if we had a compressed version of the target vector
    private class CompressedInt4DotProduct : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
    {
        private readonly float constMultiplier;
        private readonly LegacyQuantizedByteVectorValues values;
        private readonly byte[] compressedVector;
        private readonly byte[] targetBytes;
        private float offsetCorrection;
        private readonly FloatToFloatFunction scoreAdjustmentFunction;
        internal CompressedInt4DotProduct(LegacyQuantizedByteVectorValues values, float constMultiplier, byte[] targetBytes, float offsetCorrection, FloatToFloatFunction scoreAdjustmentFunction) : base(values)
        {
            this.constMultiplier = constMultiplier;
            this.values = values;
            this.compressedVector = new byte[values.GetVectorByteLength()];
            this.targetBytes = targetBytes;
            this.offsetCorrection = offsetCorrection;
            this.scoreAdjustmentFunction = scoreAdjustmentFunction;
        }

        public override float Score(int vectorOrdinal)
        {
            // get compressed vector, in Lucene99, vector values are stored and have a
            // single value for
            // offset correction
            values.GetSlice().Seek((long)(vectorOrdinal) * (values.GetVectorByteLength() + sizeof(float)));
            values.GetSlice().ReadBytes(compressedVector, 0, compressedVector.Length);
            float vectorOffset = values.GetScoreCorrectionConstant(vectorOrdinal);
            int dotProduct = VectorUtil.Int4DotProductSinglePacked(targetBytes, compressedVector);
            // For the current implementation of scalar quantization, all dotproducts should
            // be >= 0;
            if (Asserts.Enabled && !(dotProduct >= 0))
                throw new InvalidOperationException("dotProduct>=0");
            float adjustedDistance = dotProduct * constMultiplier + offsetCorrection + vectorOffset;
            return scoreAdjustmentFunction(adjustedDistance);
        }

        public override void SetScoringOrdinal(int node)
        {
            Array.Copy(values.VectorValue(node), 0, targetBytes, 0, targetBytes.Length);
            offsetCorrection = values.GetScoreCorrectionConstant(node);
        }
    }

    private class Int4DotProduct : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
    {
        private readonly float constMultiplier;
        private readonly LegacyQuantizedByteVectorValues values;
        private readonly byte[] targetBytes;
        private float offsetCorrection;
        private readonly FloatToFloatFunction scoreAdjustmentFunction;
        public Int4DotProduct(LegacyQuantizedByteVectorValues values, float constMultiplier, byte[] targetBytes, float offsetCorrection, FloatToFloatFunction scoreAdjustmentFunction) : base(values)
        {
            this.constMultiplier = constMultiplier;
            this.values = values;
            this.targetBytes = targetBytes;
            this.offsetCorrection = offsetCorrection;
            this.scoreAdjustmentFunction = scoreAdjustmentFunction;
        }

        public override float Score(int vectorOrdinal)
        {
            byte[] storedVector = values.VectorValue(vectorOrdinal);
            float vectorOffset = values.GetScoreCorrectionConstant(vectorOrdinal);
            int dotProduct = VectorUtil.Int4DotProduct(storedVector, targetBytes);
            // For the current implementation of scalar quantization, all dotproducts should
            // be >= 0;
            if (Asserts.Enabled && !(dotProduct >= 0))
                throw new InvalidOperationException("dotProduct>=0");
            float adjustedDistance = dotProduct * constMultiplier + offsetCorrection + vectorOffset;
            return scoreAdjustmentFunction(adjustedDistance);
        }

        public override void SetScoringOrdinal(int node)
        {
            Array.Copy(values.VectorValue(node), 0, targetBytes, 0, targetBytes.Length);
            offsetCorrection = values.GetScoreCorrectionConstant(node);
        }
    }

    private sealed class ScalarQuantizedRandomVectorScorerSupplier : RandomVectorScorerSupplier
    {
        private readonly VectorSimilarityFunction vectorSimilarityFunction;
        private readonly LegacyQuantizedByteVectorValues values;
        private readonly LegacyQuantizedByteVectorValues targetVectors;
        public ScalarQuantizedRandomVectorScorerSupplier(LegacyQuantizedByteVectorValues values, VectorSimilarityFunction vectorSimilarityFunction)
        {
            this.values = values;
            this.targetVectors = values.Copy();
            this.vectorSimilarityFunction = vectorSimilarityFunction;
        }

        public UpdateableRandomVectorScorer Scorer()
        {
            byte[] vectorValue = new byte[values.Dimension()];
            float offsetCorrection = 0;
            return FromVectorSimilarity(vectorValue, offsetCorrection, vectorSimilarityFunction, values.GetScalarQuantizer().GetConstantMultiplier(), targetVectors);
        }

        public ScalarQuantizedRandomVectorScorerSupplier Copy()
        {
            return new ScalarQuantizedRandomVectorScorerSupplier(values.Copy(), vectorSimilarityFunction);
        }

        public override string ToString()
        {
            return "ScalarQuantizedRandomVectorScorerSupplier(vectorSimilarityFunction=" + vectorSimilarityFunction + ")";
        }

        Lucene.Util.Hnsw.RandomVectorScorerSupplier Lucene.Util.Hnsw.RandomVectorScorerSupplier.Copy()
        {
            return Copy();
        }
    }
}