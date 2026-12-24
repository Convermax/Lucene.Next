using static Lucene.Codecs.Hnsw.ScalarQuantizedVectorScorer;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Index;
using Lucene.Store;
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

namespace Lucene.Internal.Vectorization;

internal class Lucene99MemorySegmentScalarQuantizedVectorScorer : FlatVectorsScorer
{
    internal static readonly Lucene99MemorySegmentScalarQuantizedVectorScorer INSTANCE = new Lucene99MemorySegmentScalarQuantizedVectorScorer();
    private static readonly FlatVectorsScorer DELEGATE = new Lucene99ScalarQuantizedVectorScorer(DefaultFlatVectorScorer.INSTANCE);
    private Lucene99MemorySegmentScalarQuantizedVectorScorer()
    {
    }

    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        if (vectorValues is LegacyQuantizedByteVectorValues quantized && quantized.GetSlice() is MemorySegmentAccessInput input)
        {
            return new RandomVectorScorerSupplierImpl(similarityFunction, quantized, input);
        }

        return DELEGATE.GetRandomVectorScorerSupplier(similarityFunction, vectorValues);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        if (vectorValues is LegacyQuantizedByteVectorValues quantized && quantized.GetSlice() is MemorySegmentAccessInput input)
        {
            if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
            {
                return new NativeRandomVectorScorerImpl(similarityFunction, quantized, input, target);
            }

            return new RandomVectorScorerImpl(similarityFunction, quantized, input, target);
        }

        return DELEGATE.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        return DELEGATE.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    public override string ToString()
    {
        return "Lucene99MemorySegmentScalarQuantizedVectorScorer()";
    }

    private abstract class RandomVectorScorerBase : RandomVectorScorer.AbstractRandomVectorScorer
    {
        private readonly ScalarQuantizer quantizer;
        private readonly float constMultiplier;
        private readonly MemorySegmentAccessInput input;
        private readonly int vectorByteSize;
        private readonly int nodeSize;
        private readonly Scorer scorer;
        private readonly FloatToFloatFunction scaler;
        private byte[] scratch;
        internal RandomVectorScorerBase(VectorSimilarityFunction similarityFunction, LegacyQuantizedByteVectorValues values, MemorySegmentAccessInput input) : base(values)
        {
            this.quantizer = values.GetScalarQuantizer();
            this.constMultiplier = this.quantizer.GetConstantMultiplier();
            this.input = input;
            this.vectorByteSize = values.GetVectorByteLength();
            this.nodeSize = this.vectorByteSize + sizeof(float);
            this.scorer = similarityFunction switch
            {
                EUCLIDEAN => (Func<object>)(() =>
                {
                    if (this.quantizer.GetBits() <= 4)
                    {
                        if (this.vectorByteSize != values.Dimension())
                        {
                            return this.CompressedInt4Euclidean();
                        }

                        return this.Int4Euclidean();
                    }

                    return this.Euclidean();
                })(),
                DOT_PRODUCT or COSINE or MAXIMUM_INNER_PRODUCT => (Func<object>)(() =>
                {
                    if (this.quantizer.GetBits() <= 4)
                    {
                        if (this.vectorByteSize != values.Dimension())
                        {
                            return this.CompressedInt4DotProduct();
                        }

                        return this.Int4DotProduct();
                    }

                    return this.DotProduct();
                })()
            };
            this.scaler = similarityFunction switch
            {
                EUCLIDEAN => VectorUtil.NormalizeDistanceToUnitInterval(),
                DOT_PRODUCT or COSINE => VectorUtil.NormalizeToUnitInterval(),
                MAXIMUM_INNER_PRODUCT => VectorUtil.ScaleMaxInnerProductScore()
            };
            CheckInvariants();
        }

        internal void CheckInvariants()
        {
            if (input.Length() < (long)(nodeSize) * MaxOrd())
            {
                throw new ArgumentException("input length is less than expected vector data");
            }
        }

        internal void CheckOrdinal(int ord)
        {
            if (ord < 0 || ord >= MaxOrd())
            {
                throw new ArgumentException("illegal ordinal: " + ord);
            }
        }

        internal virtual ScalarQuantizer GetQuantizer()
        {
            return quantizer;
        }

        private static readonly ValueLayout.OfInt INT_UNALIGNED_LE = JAVA_INT_UNALIGNED.WithOrder(ByteOrder.LittleEndian);
        internal virtual Node GetNode(int ord)
        {
            CheckOrdinal(ord);
            long byteOffset = (long)(ord) * nodeSize;
            MemorySegment node = input.SegmentSliceOrNull(byteOffset, nodeSize);
            if (node == null)
            {
                if (scratch == null)
                {
                    scratch = new byte[nodeSize];
                }

                input.ReadBytes(byteOffset, scratch, 0, nodeSize);
                node = MemorySegment.OfArray(scratch);
            }

            return new Node(node.Reinterpret(vectorByteSize), Float.IntBitsToFloat(node.Get(INT_UNALIGNED_LE, vectorByteSize)));
        }

        internal virtual float ScoreBody(int ord, float queryOffset)
        {
            CheckOrdinal(ord);
            Node node = GetNode(ord);
            return scaler.Apply(scorer.Score(node.vector) * constMultiplier + node.offset + queryOffset);
        }

        internal abstract int Euclidean(MemorySegment doc);
        internal abstract int Int4Euclidean(MemorySegment doc);
        internal abstract int CompressedInt4Euclidean(MemorySegment doc);
        internal abstract int DotProduct(MemorySegment doc);
        internal abstract int Int4DotProduct(MemorySegment doc);
        internal abstract int CompressedInt4DotProduct(MemorySegment doc);
        public record Node(MemorySegment vector, float offset)
        {
        }

        private interface Scorer
        {
            int Score(MemorySegment doc);
        }
    }

    private class RandomVectorScorerImpl : RandomVectorScorerBase
    {
        protected readonly byte[] targetBytes;
        private readonly float queryOffset;
        internal RandomVectorScorerImpl(VectorSimilarityFunction similarityFunction, LegacyQuantizedByteVectorValues values, MemorySegmentAccessInput input, float[] target) : base(similarityFunction, values, input)
        {
            this.targetBytes = new byte[target.Length];
            this.queryOffset = QuantizeQuery(target, targetBytes, similarityFunction, GetQuantizer());
        }

        public override float Score(int node)
        {
            return ScoreBody(node, queryOffset);
        }

        internal override int Euclidean(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Uint8SquareDistance(targetBytes, doc);
        }

        internal override int Int4Euclidean(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Int4SquareDistance(targetBytes, doc);
        }

        internal override int CompressedInt4Euclidean(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Int4SquareDistanceSinglePacked(targetBytes, doc);
        }

        internal override int DotProduct(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Uint8DotProduct(targetBytes, doc);
        }

        internal override int Int4DotProduct(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Int4DotProduct(targetBytes, doc);
        }

        internal override int CompressedInt4DotProduct(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Int4DotProductSinglePacked(targetBytes, doc);
        }
    }

    private class NativeRandomVectorScorerImpl : RandomVectorScorerImpl
    {
        internal NativeRandomVectorScorerImpl(VectorSimilarityFunction similarityFunction, LegacyQuantizedByteVectorValues values, MemorySegmentAccessInput input, float[] target) : base(similarityFunction, values, input, target)
        {
        }

        internal override int Euclidean(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Uint8SquareDistance(targetBytes, doc);
        }

        internal override int Int4Euclidean(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Int4SquareDistance(targetBytes, doc);
        }

        internal override int CompressedInt4Euclidean(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Int4SquareDistanceSinglePacked(targetBytes, doc);
        }

        internal override int DotProduct(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Uint8DotProduct(targetBytes, doc);
        }

        internal override int Int4DotProduct(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Int4DotProduct(targetBytes, doc);
        }

        internal override int CompressedInt4DotProduct(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Int4DotProductSinglePacked(targetBytes, doc);
        }
    }

    private record RandomVectorScorerSupplierImpl(VectorSimilarityFunction similarityFunction, LegacyQuantizedByteVectorValues values, MemorySegmentAccessInput input) : RandomVectorScorerSupplier
    {
        public virtual UpdateableRandomVectorScorer Scorer()
        {
            if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
            {
                return new NativeUpdateableRandomVectorScorerImpl(similarityFunction, values, input);
            }

            return new UpdateableRandomVectorScorerImpl(similarityFunction, values, input);
        }

        public virtual RandomVectorScorerSupplier Copy()
        {
            return new RandomVectorScorerSupplierImpl(similarityFunction, values, input);
        }
    }

    private class UpdateableRandomVectorScorerImpl : RandomVectorScorerBase, UpdateableRandomVectorScorer
    {
        protected MemorySegment query;
        private float queryOffset;
        internal UpdateableRandomVectorScorerImpl(VectorSimilarityFunction similarityFunction, LegacyQuantizedByteVectorValues values, MemorySegmentAccessInput input) : base(similarityFunction, values, input)
        {
        }

        public virtual void SetScoringOrdinal(int ord)
        {
            CheckOrdinal(ord);
            Node node = GetNode(ord);
            query = node.vector;
            queryOffset = node.offset;
        }

        public override float Score(int node)
        {
            return ScoreBody(node, queryOffset);
        }

        internal override int Euclidean(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Uint8SquareDistance(query, doc);
        }

        internal override int Int4Euclidean(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Int4SquareDistance(query, doc);
        }

        internal override int CompressedInt4Euclidean(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Int4SquareDistanceBothPacked(query, doc);
        }

        internal override int DotProduct(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Uint8DotProduct(query, doc);
        }

        internal override int Int4DotProduct(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Int4DotProduct(query, doc);
        }

        internal override int CompressedInt4DotProduct(MemorySegment doc)
        {
            return PanamaVectorUtilSupport.Int4DotProductBothPacked(query, doc);
        }
    }

    private class NativeUpdateableRandomVectorScorerImpl : UpdateableRandomVectorScorerImpl
    {
        internal NativeUpdateableRandomVectorScorerImpl(VectorSimilarityFunction similarityFunction, LegacyQuantizedByteVectorValues values, MemorySegmentAccessInput input) : base(similarityFunction, values, input)
        {
        }

        internal override int Euclidean(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Uint8SquareDistance(query, doc);
        }

        internal override int Int4Euclidean(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Int4SquareDistance(query, doc);
        }

        internal override int CompressedInt4Euclidean(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Int4SquareDistanceBothPacked(query, doc);
        }

        internal override int DotProduct(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Uint8DotProduct(query, doc);
        }

        internal override int Int4DotProduct(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Int4DotProduct(query, doc);
        }

        internal override int CompressedInt4DotProduct(MemorySegment doc)
        {
            return NativeVectorUtilSupport.Int4DotProductBothPacked(query, doc);
        }
    }
}
