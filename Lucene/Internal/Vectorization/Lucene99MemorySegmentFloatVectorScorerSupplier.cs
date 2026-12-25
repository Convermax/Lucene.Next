using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// A score supplier of vectors whose element size is float.
/// </summary>
internal abstract class Lucene99MemorySegmentFloatVectorScorerSupplier : IRandomVectorScorerSupplier
{
    internal readonly int vectorByteSize;
    internal readonly int maxOrd;
    internal readonly int dims;
    internal readonly MemorySegment seg;
    // to support ordToDoc/getAcceptOrds
    internal readonly FloatVectorValues values;
    /// <summary>
    /// Returns the supplier, or null if the vectors do not lie in one piece of mapped memory.
    /// </summary>
    internal static IRandomVectorScorerSupplier Create(VectorSimilarityFunction type, IndexInput input, FloatVectorValues values)
    {
        input = FilterIndexInput.UnwrapOnlyTest(input);
        MemorySegment seg;
        if (!(input is IMemorySegmentAccessInput msInput && (seg = msInput.SegmentSliceOrNull(0L, msInput.Length)) != null))
        {
            return null;
        }

        CheckInvariants(values.Count, values.VectorByteLength, input);
        return type switch
        {
            VectorSimilarityFunction.Cosine => new CosineSupplier(seg, values),
            VectorSimilarityFunction.DotProduct => new DotProductSupplier(seg, values),
            VectorSimilarityFunction.Euclidean => new EuclideanSupplier(seg, values),
            VectorSimilarityFunction.MaximumInnerProduct => new MaxInnerProductSupplier(seg, values)
        };
    }

    internal Lucene99MemorySegmentFloatVectorScorerSupplier(MemorySegment seg, FloatVectorValues values)
    {
        this.seg = seg;
        this.values = values;
        this.vectorByteSize = values.VectorByteLength;
        this.maxOrd = values.Count;
        this.dims = values.Dimension;
    }

    internal static void CheckInvariants(int maxOrd, int vectorByteLength, IndexInput input)
    {
        if (input.Length < (long)vectorByteLength * maxOrd)
        {
            throw new ArgumentException("input length is less than expected vector data");
        }
    }

    public abstract IUpdateableRandomVectorScorer GetScorer();

    public abstract IRandomVectorScorerSupplier Copy();

    internal sealed class CosineSupplier : Lucene99MemorySegmentFloatVectorScorerSupplier
    {
        internal static readonly MemorySegmentBulkVectorOps.Cosine CosOps = MemorySegmentBulkVectorOps.CosInstance;
        internal CosineSupplier(MemorySegment seg, FloatVectorValues values) : base(seg, values)
        {
        }

        public override IUpdateableRandomVectorScorer GetScorer()
        {
            return new AnonymousCosineBulkScorer(this);
        }

        private sealed class AnonymousCosineBulkScorer(CosineSupplier pclass) : AbstractBulkScorer(pclass)
        {
            internal override float VectorOp(MemorySegment seg, long q, long d, int elementCount)
            {
                return CosOps.DoCosine(seg, q, d, elementCount);
            }

            internal override void VectorOp(MemorySegment seg, float[] scores, long queryOffset, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
            {
                CosOps.CosineBulk(seg, scores, queryOffset, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
            }

            internal override float NormalizeRawScore(float rawScore)
            {
                return VectorUtil.NormalizeToUnitInterval(rawScore);
            }
        }

        public override CosineSupplier Copy()
        {
            return new CosineSupplier(seg, values.Copy());
        }
    }

    internal sealed class DotProductSupplier : Lucene99MemorySegmentFloatVectorScorerSupplier
    {
        internal static readonly MemorySegmentBulkVectorOps.DotProduct DotOps = MemorySegmentBulkVectorOps.DotInstance;
        internal DotProductSupplier(MemorySegment seg, FloatVectorValues values) : base(seg, values)
        {
        }

        public override IUpdateableRandomVectorScorer GetScorer()
        {
            return new AnonymousDotProductBulkScorer(this);
        }

        private sealed class AnonymousDotProductBulkScorer(DotProductSupplier pclass) : AbstractBulkScorer(pclass)
        {
            internal override float VectorOp(MemorySegment seg, long q, long d, int elementCount)
            {
                return DotOps.DoDotProduct(seg, q, d, elementCount);
            }

            internal override void VectorOp(MemorySegment seg, float[] scores, long queryOffset, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
            {
                DotOps.DotProductBulk(seg, scores, queryOffset, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
            }

            internal override float NormalizeRawScore(float rawScore)
            {
                return VectorUtil.NormalizeToUnitInterval(rawScore);
            }
        }

        public override DotProductSupplier Copy()
        {
            return new DotProductSupplier(seg, values);
        }
    }

    internal sealed class EuclideanSupplier : Lucene99MemorySegmentFloatVectorScorerSupplier
    {
        internal static readonly MemorySegmentBulkVectorOps.SqrDistance SqrOps = MemorySegmentBulkVectorOps.SqrInstance;
        internal EuclideanSupplier(MemorySegment seg, FloatVectorValues values) : base(seg, values)
        {
        }

        public override IUpdateableRandomVectorScorer GetScorer()
        {
            return new AnonymousEuclideanBulkScorer(this);
        }

        private sealed class AnonymousEuclideanBulkScorer(EuclideanSupplier pclass) : AbstractBulkScorer(pclass)
        {
            internal override float VectorOp(MemorySegment seg, long q, long d, int elementCount)
            {
                return SqrOps.DoSqrDistance(seg, q, d, elementCount);
            }

            internal override void VectorOp(MemorySegment seg, float[] scores, long queryOffset, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
            {
                SqrOps.SqrDistanceBulk(seg, scores, queryOffset, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
            }

            internal override float NormalizeRawScore(float rawScore)
            {
                return VectorUtil.NormalizeDistanceToUnitInterval(rawScore);
            }
        }

        public override EuclideanSupplier Copy()
        {
            return new EuclideanSupplier(seg, values);
        }
    }

    internal sealed class MaxInnerProductSupplier : Lucene99MemorySegmentFloatVectorScorerSupplier
    {
        internal static readonly MemorySegmentBulkVectorOps.DotProduct DotOps = MemorySegmentBulkVectorOps.DotInstance;
        internal MaxInnerProductSupplier(MemorySegment seg, FloatVectorValues values) : base(seg, values)
        {
        }

        public override IUpdateableRandomVectorScorer GetScorer()
        {
            return new AnonymousMaxInnerProductBulkScorer(this);
        }

        private sealed class AnonymousMaxInnerProductBulkScorer(MaxInnerProductSupplier pclass) : AbstractBulkScorer(pclass)
        {
            internal override float VectorOp(MemorySegment seg, long q, long d, int elementCount)
            {
                return DotOps.DoDotProduct(seg, q, d, elementCount);
            }

            internal override void VectorOp(MemorySegment seg, float[] scores, long queryOffset, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
            {
                DotOps.DotProductBulk(seg, scores, queryOffset, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
            }

            internal override float NormalizeRawScore(float rawScore)
            {
                return VectorUtil.ScaleMaxInnerProductScore(rawScore);
            }
        }

        public override MaxInnerProductSupplier Copy()
        {
            return new MaxInnerProductSupplier(seg, values);
        }
    }

    internal abstract class AbstractBulkScorer : IUpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer, IUpdateableRandomVectorScorer
    {
        private readonly Lucene99MemorySegmentFloatVectorScorerSupplier pclass;
        private int queryOrd;
        internal readonly float[] scratchScores = new float[4];
        internal AbstractBulkScorer(Lucene99MemorySegmentFloatVectorScorerSupplier pclass) : base(pclass.values)
        {
            this.pclass = pclass;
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
            long queryAddr = (long)queryOrd * this.pclass.vectorByteSize;
            long addr = (long)node * this.pclass.vectorByteSize;
            var raw = VectorOp(this.pclass.seg, queryAddr, addr, this.pclass.dims);
            return NormalizeRawScore(raw);
        }

        public float BulkScore(int[] nodes, float[] scores, int numNodes)
        {
            int i = 0;
            long queryAddr = (long)queryOrd * this.pclass.vectorByteSize;
            float maxScore = float.NegativeInfinity;
            int limit = numNodes & ~3;
            for (; i < limit; i += 4)
            {
                long offset1 = (long)nodes[i] * this.pclass.vectorByteSize;
                long offset2 = (long)nodes[i + 1] * this.pclass.vectorByteSize;
                long offset3 = (long)nodes[i + 2] * this.pclass.vectorByteSize;
                long offset4 = (long)nodes[i + 3] * this.pclass.vectorByteSize;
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
                long addr1 = (long)nodes[i] * this.pclass.vectorByteSize;
                long addr2 = (remaining > 1) ? (long)nodes[i + 1] * this.pclass.vectorByteSize : addr1;
                long addr3 = (remaining > 2) ? (long)nodes[i + 2] * this.pclass.vectorByteSize : addr1;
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
    }
}
