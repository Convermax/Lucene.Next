using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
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
public abstract class Lucene99MemorySegmentFloatVectorScorerSupplier : RandomVectorScorerSupplier
{
    internal readonly int vectorByteSize;
    internal readonly int maxOrd;
    internal readonly int dims;
    internal readonly MemorySegment seg;
    // to support ordToDoc/getAcceptOrds
    internal readonly FloatVectorValues values;
    /// <summary>
    /// Return an optional whose value, if present, is the scorer supplier. Otherwise, an empty
    /// optional is returned.
    /// </summary>
    internal static Optional<RandomVectorScorerSupplier> Create(VectorSimilarityFunction type, IndexInput input, FloatVectorValues values)
    {
        input = FilterIndexInput.UnwrapOnlyTest(input);
        MemorySegment seg;
        if (!(input is MemorySegmentAccessInput msInput && (seg = msInput.SegmentSliceOrNull(0L, msInput.Length())) != null))
        {
            return Optional.Empty();
        }

        CheckInvariants(values.Count, values.GetVectorByteLength(), input);
        return type switch
        {
            COSINE => Optional.Of(new CosineSupplier(seg, values)),
            DOT_PRODUCT => Optional.Of(new DotProductSupplier(seg, values)),
            EUCLIDEAN => Optional.Of(new EuclideanSupplier(seg, values)),
            MAXIMUM_INNER_PRODUCT => Optional.Of(new MaxInnerProductSupplier(seg, values))};
    }

    internal Lucene99MemorySegmentFloatVectorScorerSupplier(MemorySegment seg, FloatVectorValues values)
    {
        this.seg = seg;
        this.values = values;
        this.vectorByteSize = values.GetVectorByteLength();
        this.maxOrd = values.Count();
        this.dims = values.Dimension();
    }

    internal static void CheckInvariants(int maxOrd, int vectorByteLength, IndexInput input)
    {
        if (input.Length() < (long)(vectorByteLength) * maxOrd)
        {
            throw new ArgumentException("input length is less than expected vector data");
        }
    }

    internal sealed class CosineSupplier : Lucene99MemorySegmentFloatVectorScorerSupplier
    {
        internal static readonly MemorySegmentBulkVectorOps.Cosine COS_OPS = MemorySegmentBulkVectorOps.COS_INSTANCE;
        internal CosineSupplier(MemorySegment seg, FloatVectorValues values) : base(seg, values)
        {
        }

        public override UpdateableRandomVectorScorer Scorer()
        {
            return new AnonymousAbstractBulkScorer(values, this);
        }

        private sealed class AnonymousAbstractBulkScorer : AbstractBulkScorer
        {
            internal override float VectorOp(MemorySegment seg, long q, long d, int elementCount)
            {
                return COS_OPS.Cosine(seg, q, d, this.pclass.pclass.dims);
            }

            internal override void VectorOp(MemorySegment seg, float[] scores, long queryOffset, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
            {
                COS_OPS.CosineBulk(seg, scores, queryOffset, node1Offset, node2Offset, node3Offset, node4Offset, this.pclass.pclass.dims);
            }

            internal override float NormalizeRawScore(float rawScore)
            {
                return VectorUtil.NormalizeToUnitInterval(rawScore);
            }

            private readonly Lucene.Index.FloatVectorValues values;
            private readonly CosineSupplier pclass;
            public AnonymousAbstractBulkScorer(Lucene.Index.FloatVectorValues values, CosineSupplier pclass) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
            }
        }

        public override CosineSupplier Copy()
        {
            // TODO: check copy
            return new CosineSupplier(seg, values.Copy());
        }
    }

    internal sealed class DotProductSupplier : Lucene99MemorySegmentFloatVectorScorerSupplier
    {
        internal static readonly MemorySegmentBulkVectorOps.DotProduct DOT_OPS = MemorySegmentBulkVectorOps.DOT_INSTANCE;
        internal DotProductSupplier(MemorySegment seg, FloatVectorValues values) : base(seg, values)
        {
        }

        public override UpdateableRandomVectorScorer Scorer()
        {
            return new AnonymousAbstractBulkScorer1(values, this);
        }

        private sealed class AnonymousAbstractBulkScorer1 : AbstractBulkScorer
        {
            internal override float VectorOp(MemorySegment seg, long q, long d, int elementCount)
            {
                return DOT_OPS.DotProduct(seg, q, d, this.pclass.pclass.dims);
            }

            internal override void VectorOp(MemorySegment seg, float[] scores, long queryOffset, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
            {
                DOT_OPS.DotProductBulk(seg, scores, queryOffset, node1Offset, node2Offset, node3Offset, node4Offset, this.pclass.pclass.dims);
            }

            internal override float NormalizeRawScore(float rawScore)
            {
                return VectorUtil.NormalizeToUnitInterval(rawScore);
            }

            private readonly Lucene.Index.FloatVectorValues values;
            private readonly DotProductSupplier pclass;
            public AnonymousAbstractBulkScorer1(Lucene.Index.FloatVectorValues values, DotProductSupplier pclass) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
            }
        }

        public override DotProductSupplier Copy()
        {
            return new DotProductSupplier(seg, values);
        }
    }

    internal sealed class EuclideanSupplier : Lucene99MemorySegmentFloatVectorScorerSupplier
    {
        internal static readonly MemorySegmentBulkVectorOps.SqrDistance SQR_OPS = MemorySegmentBulkVectorOps.SQR_INSTANCE;
        internal EuclideanSupplier(MemorySegment seg, FloatVectorValues values) : base(seg, values)
        {
        }

        public override UpdateableRandomVectorScorer Scorer()
        {
            return new AnonymousAbstractBulkScorer2(values, this);
        }

        private sealed class AnonymousAbstractBulkScorer2 : AbstractBulkScorer
        {
            internal override float VectorOp(MemorySegment seg, long q, long d, int elementCount)
            {
                return SQR_OPS.SqrDistance(seg, q, d, this.pclass.pclass.dims);
            }

            internal override void VectorOp(MemorySegment seg, float[] scores, long queryOffset, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
            {
                SQR_OPS.SqrDistanceBulk(seg, scores, queryOffset, node1Offset, node2Offset, node3Offset, node4Offset, this.pclass.pclass.dims);
            }

            internal override float NormalizeRawScore(float rawScore)
            {
                return VectorUtil.NormalizeDistanceToUnitInterval(rawScore);
            }

            private readonly Lucene.Index.FloatVectorValues values;
            private readonly EuclideanSupplier pclass;
            public AnonymousAbstractBulkScorer2(Lucene.Index.FloatVectorValues values, EuclideanSupplier pclass) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
            }
        }

        public override EuclideanSupplier Copy()
        {
            // TODO: need to copy ?
            return new EuclideanSupplier(seg, values);
        }
    }

    internal sealed class MaxInnerProductSupplier : Lucene99MemorySegmentFloatVectorScorerSupplier
    {
        internal static readonly MemorySegmentBulkVectorOps.DotProduct DOT_OPS = MemorySegmentBulkVectorOps.DOT_INSTANCE;
        internal MaxInnerProductSupplier(MemorySegment seg, FloatVectorValues values) : base(seg, values)
        {
        }

        public override UpdateableRandomVectorScorer Scorer()
        {
            return new AnonymousAbstractBulkScorer3(values, this);
        }

        private sealed class AnonymousAbstractBulkScorer3 : AbstractBulkScorer
        {
            internal override float VectorOp(MemorySegment seg, long q, long d, int elementCount)
            {
                return DOT_OPS.DotProduct(seg, q, d, this.pclass.pclass.dims);
            }

            internal override void VectorOp(MemorySegment seg, float[] scores, long queryOffset, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
            {
                DOT_OPS.DotProductBulk(seg, scores, queryOffset, node1Offset, node2Offset, node3Offset, node4Offset, this.pclass.pclass.dims);
            }

            internal override float NormalizeRawScore(float rawScore)
            {
                return VectorUtil.ScaleMaxInnerProductScore(rawScore);
            }

            private readonly Lucene.Index.FloatVectorValues values;
            private readonly MaxInnerProductSupplier pclass;
            public AnonymousAbstractBulkScorer3(Lucene.Index.FloatVectorValues values, MaxInnerProductSupplier pclass) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
            }
        }

        public override MaxInnerProductSupplier Copy()
        {
            return new MaxInnerProductSupplier(seg, values);
        }

        private readonly Lucene99MemorySegmentFloatVectorScorerSupplier pclass;
    }

    internal abstract class AbstractBulkScorer : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
    {
        private int queryOrd;
        internal readonly float[] scratchScores = new float[4];
        internal AbstractBulkScorer(FloatVectorValues values) : base(values)
        {
        }

        internal void CheckOrdinal(int ord)
        {
            if (ord < 0 || ord >= this.pclass.maxOrd)
            {
                throw new ArgumentException("illegal ordinal: " + ord);
            }
        }

        internal abstract float VectorOp(MemorySegment seg, long q, long d, int elementCount);
        internal abstract void VectorOp(MemorySegment seg, float[] scores, long queryOffset, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount);
        internal abstract float NormalizeRawScore(float rawScore);
        public override float Score(int node)
        {
            CheckOrdinal(node);
            long queryAddr = (long)(queryOrd) * this.pclass.vectorByteSize;
            long addr = (long)(node) * this.pclass.vectorByteSize;
            var raw = VectorOp(this.pclass.seg, queryAddr, addr, this.pclass.dims);
            return NormalizeRawScore(raw);
        }

        public virtual float BulkScore(int[] nodes, float[] scores, int numNodes)
        {
            int i = 0;
            long queryAddr = (long)(queryOrd) * this.pclass.vectorByteSize;
            float maxScore = Float.NEGATIVE_INFINITY;
            int limit = numNodes & ~3;
            for (; i < limit; i += 4)
            {
                long offset1 = (long)(nodes[i]) * this.pclass.vectorByteSize;
                long offset2 = (long)(nodes[i + 1]) * this.pclass.vectorByteSize;
                long offset3 = (long)(nodes[i + 2]) * this.pclass.vectorByteSize;
                long offset4 = (long)(nodes[i + 3]) * this.pclass.vectorByteSize;
                VectorOp(this.pclass.seg, scratchScores, queryAddr, offset1, offset2, offset3, offset4, this.pclass.dims);
                scores[i + 0] = NormalizeRawScore(scratchScores[0]);
                maxScore = Math.Max(maxScore, scores[i + 0]);
                scores[i + 1] = NormalizeRawScore(scratchScores[1]);
                maxScore = Math.Max(maxScore, scores[i + 1]);
                scores[i + 2] = NormalizeRawScore(scratchScores[2]);
                maxScore = Math.Max(maxScore, scores[i + 2]);
                scores[i + 3] = NormalizeRawScore(scratchScores[3]);
                maxScore = Math.Max(maxScore, scores[i + 3]);
            }

            // Handle remaining 1–3 nodes in bulk (if any)
            int remaining = numNodes - i;
            if (remaining > 0)
            {
                long addr1 = (long)(nodes[i]) * this.pclass.vectorByteSize;
                long addr2 = (remaining > 1) ? (long)(nodes[i + 1]) * this.pclass.vectorByteSize : addr1;
                long addr3 = (remaining > 2) ? (long)(nodes[i + 2]) * this.pclass.vectorByteSize : addr1;
                VectorOp(this.pclass.seg, scratchScores, queryAddr, addr1, addr2, addr3, addr1, this.pclass.dims);
                scores[i] = NormalizeRawScore(scratchScores[0]);
                maxScore = Math.Max(maxScore, scores[i]);
                if (remaining > 1)
                {
                    scores[i + 1] = NormalizeRawScore(scratchScores[1]);
                    maxScore = Math.Max(maxScore, scores[i + 1]);
                }

                if (remaining > 2)
                {
                    scores[i + 2] = NormalizeRawScore(scratchScores[2]);
                    maxScore = Math.Max(maxScore, scores[i + 2]);
                }
            }

            return maxScore;
        }

        public override void SetScoringOrdinal(int node)
        {
            CheckOrdinal(node);
            queryOrd = node;
        }

        private readonly Lucene99MemorySegmentFloatVectorScorerSupplier pclass;
    }

    public abstract Lucene.Util.Hnsw.UpdateableRandomVectorScorer Scorer();
    public abstract Lucene.Util.Hnsw.RandomVectorScorerSupplier Copy();
}
