using static Org.Apache.Lucene.Codecs.Hnsw.ScalarQuantizedVectorScorer;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
using Org.Apache.Lucene.Util.Quantization;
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

namespace Org.Apache.Lucene.Codecs.Lucene99;
public class Lucene99ScalarQuantizedVectorScorer : FlatVectorsScorer
{
    private readonly FlatVectorsScorer nonQuantizedDelegate;
    public Lucene99ScalarQuantizedVectorScorer(FlatVectorsScorer flatVectorsScorer)
    {
        nonQuantizedDelegate = flatVectorsScorer;
    }

    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        if (vectorValues is QuantizedByteVectorValues quantizedByteVectorValues)
        {
            return new ScalarQuantizedRandomVectorScorerSupplier(quantizedByteVectorValues, similarityFunction);
        }

        // It is possible to get to this branch during initial indexing and flush
        return nonQuantizedDelegate.GetRandomVectorScorerSupplier(similarityFunction, vectorValues);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        if (vectorValues is QuantizedByteVectorValues quantizedByteVectorValues)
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

    public override string ToString()
    {
        return "ScalarQuantizedVectorScorer(" + "nonQuantizedDelegate=" + nonQuantizedDelegate + ')';
    }

    internal static RandomVectorScorer FromVectorSimilarity(byte[] targetBytes, float offsetCorrection, VectorSimilarityFunction sim, float constMultiplier, QuantizedByteVectorValues values)
    {
        return sim switch
        {
            EUCLIDEAN => new Euclidean(values, constMultiplier, targetBytes),
            COSINE or DOT_PRODUCT => DotProductFactory(targetBytes, offsetCorrection, constMultiplier, values, ((f) => Math.Max((1 + f) / 2, 0))),
            MAXIMUM_INNER_PRODUCT => DotProductFactory(targetBytes, offsetCorrection, constMultiplier, values, VectorUtil.ScaleMaxInnerProductScore())};
    }

    private static RandomVectorScorer.AbstractRandomVectorScorer DotProductFactory(byte[] targetBytes, float offsetCorrection, float constMultiplier, QuantizedByteVectorValues values, FloatToFloatFunction scoreAdjustmentFunction)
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

    private class Euclidean : RandomVectorScorer.AbstractRandomVectorScorer
    {
        private readonly float constMultiplier;
        private readonly byte[] targetBytes;
        private readonly QuantizedByteVectorValues values;
        private Euclidean(QuantizedByteVectorValues values, float constMultiplier, byte[] targetBytes) : base(values)
        {
            this.values = values;
            this.constMultiplier = constMultiplier;
            this.targetBytes = targetBytes;
        }

        public override float Score(int node)
        {
            byte[] nodeVector = values.VectorValue(node);
            int squareDistance = VectorUtil.SquareDistance(nodeVector, targetBytes);
            float adjustedDistance = squareDistance * constMultiplier;
            return 1 / (1F + adjustedDistance);
        }
    }

    /// <summary>
    /// Calculates dot product on quantized vectors, applying the appropriate corrections
    /// </summary>
    private class DotProduct : RandomVectorScorer.AbstractRandomVectorScorer
    {
        private readonly float constMultiplier;
        private readonly QuantizedByteVectorValues values;
        private readonly byte[] targetBytes;
        private readonly float offsetCorrection;
        private readonly FloatToFloatFunction scoreAdjustmentFunction;
        public DotProduct(QuantizedByteVectorValues values, float constMultiplier, byte[] targetBytes, float offsetCorrection, FloatToFloatFunction scoreAdjustmentFunction) : base(values)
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
            int dotProduct = VectorUtil.DotProduct(storedVector, targetBytes);
            // For the current implementation of scalar quantization, all dotproducts should be >= 0;
            if (!(dotProduct >= 0))
                Debug.Fail("dotProduct>=0");
            float adjustedDistance = dotProduct * constMultiplier + offsetCorrection + vectorOffset;
            return scoreAdjustmentFunction.Apply(adjustedDistance);
        }
    }

    private class CompressedInt4DotProduct : RandomVectorScorer.AbstractRandomVectorScorer
    {
        private readonly float constMultiplier;
        private readonly QuantizedByteVectorValues values;
        private readonly byte[] compressedVector;
        private readonly byte[] targetBytes;
        private readonly float offsetCorrection;
        private readonly FloatToFloatFunction scoreAdjustmentFunction;
        private CompressedInt4DotProduct(QuantizedByteVectorValues values, float constMultiplier, byte[] targetBytes, float offsetCorrection, FloatToFloatFunction scoreAdjustmentFunction) : base(values)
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
            // get compressed vector, in Lucene99, vector values are stored and have a single value for
            // offset correction
            values.GetSlice().Seek((long)(vectorOrdinal) * (values.GetVectorByteLength() + sizeof(float)));
            values.GetSlice().ReadBytes(compressedVector, 0, compressedVector.Length);
            float vectorOffset = values.GetScoreCorrectionConstant(vectorOrdinal);
            int dotProduct = VectorUtil.Int4DotProductPacked(targetBytes, compressedVector);
            // For the current implementation of scalar quantization, all dotproducts should be >= 0;
            if (!(dotProduct >= 0))
                Debug.Fail("dotProduct>=0");
            float adjustedDistance = dotProduct * constMultiplier + offsetCorrection + vectorOffset;
            return scoreAdjustmentFunction.Apply(adjustedDistance);
        }
    }

    private class Int4DotProduct : RandomVectorScorer.AbstractRandomVectorScorer
    {
        private readonly float constMultiplier;
        private readonly QuantizedByteVectorValues values;
        private readonly byte[] targetBytes;
        private readonly float offsetCorrection;
        private readonly FloatToFloatFunction scoreAdjustmentFunction;
        public Int4DotProduct(QuantizedByteVectorValues values, float constMultiplier, byte[] targetBytes, float offsetCorrection, FloatToFloatFunction scoreAdjustmentFunction) : base(values)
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
            // For the current implementation of scalar quantization, all dotproducts should be >= 0;
            if (!(dotProduct >= 0))
                Debug.Fail("dotProduct>=0");
            float adjustedDistance = dotProduct * constMultiplier + offsetCorrection + vectorOffset;
            return scoreAdjustmentFunction.Apply(adjustedDistance);
        }
    }

    private interface FloatToFloatFunction
    {
        float Apply(float f);
    }

    private sealed class ScalarQuantizedRandomVectorScorerSupplier : RandomVectorScorerSupplier
    {
        private readonly VectorSimilarityFunction vectorSimilarityFunction;
        private readonly QuantizedByteVectorValues values;
        private readonly QuantizedByteVectorValues values1;
        private readonly QuantizedByteVectorValues values2;
        public ScalarQuantizedRandomVectorScorerSupplier(QuantizedByteVectorValues values, VectorSimilarityFunction vectorSimilarityFunction)
        {
            this.values = values;
            this.values1 = values.Copy();
            this.values2 = values.Copy();
            this.vectorSimilarityFunction = vectorSimilarityFunction;
        }

        public RandomVectorScorer Scorer(int ord)
        {
            byte[] vectorValue = values1.VectorValue(ord);
            float offsetCorrection = values1.GetScoreCorrectionConstant(ord);
            return FromVectorSimilarity(vectorValue, offsetCorrection, vectorSimilarityFunction, values.GetScalarQuantizer().GetConstantMultiplier(), values2);
        }

        public ScalarQuantizedRandomVectorScorerSupplier Copy()
        {
            return new ScalarQuantizedRandomVectorScorerSupplier(values.Copy(), vectorSimilarityFunction);
        }

        public override string ToString()
        {
            return "ScalarQuantizedRandomVectorScorerSupplier(vectorSimilarityFunction=" + vectorSimilarityFunction + ")";
        }

        Org.Apache.Lucene.Util.Hnsw.RandomVectorScorerSupplier Org.Apache.Lucene.Util.Hnsw.RandomVectorScorerSupplier.Copy()
        {
            return Copy();
        }
    }
}