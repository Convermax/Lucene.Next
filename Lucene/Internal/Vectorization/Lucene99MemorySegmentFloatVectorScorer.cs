using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Internal.Vectorization;

internal abstract class Lucene99MemorySegmentFloatVectorScorer : IRandomVectorScorer.AbstractRandomVectorScorer, IRandomVectorScorer
{
    internal readonly FloatVectorValues values;
    internal readonly int vectorByteSize;
    internal readonly MemorySegment seg;
    internal readonly float[] query;
    internal readonly float[] scratchScores = new float[4];
    /// <summary>
    /// Returns the scorer, or null if the vectors do not lie in one piece of mapped memory.
    /// </summary>
    public static Lucene99MemorySegmentFloatVectorScorer Create(VectorSimilarityFunction type, IndexInput input, FloatVectorValues values, float[] query)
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
            VectorSimilarityFunction.Cosine => new CosineScorer(seg, values, query),
            VectorSimilarityFunction.DotProduct => new DotProductScorer(seg, values, query),
            VectorSimilarityFunction.Euclidean => new EuclideanScorer(seg, values, query),
            VectorSimilarityFunction.MaximumInnerProduct => new MaxInnerProductScorer(seg, values, query)
        };
    }

    internal Lucene99MemorySegmentFloatVectorScorer(MemorySegment seg, FloatVectorValues values, float[] query) : base(values)
    {
        this.values = values;
        this.seg = seg;
        this.vectorByteSize = values.VectorByteLength;
        this.query = query;
    }

    internal static void CheckInvariants(int maxOrd, int vectorByteLength, IndexInput input)
    {
        if (input.Length < (long)vectorByteLength * maxOrd)
        {
            throw new ArgumentException("input length is less than expected vector data");
        }
    }

    internal void CheckOrdinal(int ord)
    {
        if (ord < 0 || ord >= MaxOrd)
        {
            throw new ArgumentException("illegal ordinal: " + ord);
        }
    }

    public float BulkScore(int[] nodes, float[] scores, int numNodes)
    {
        int i = 0;
        int limit = numNodes & ~3;
        float maxScore = float.NegativeInfinity;
        for (; i < limit; i += 4)
        {
            long offset1 = (long)nodes[i] * vectorByteSize;
            long offset2 = (long)nodes[i + 1] * vectorByteSize;
            long offset3 = (long)nodes[i + 2] * vectorByteSize;
            long offset4 = (long)nodes[i + 3] * vectorByteSize;
            VectorOp(seg, scratchScores, offset1, offset2, offset3, offset4, query.Length);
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
            long addr1 = (long)nodes[i] * vectorByteSize;
            long addr2 = (remaining > 1) ? (long)nodes[i + 1] * vectorByteSize : addr1;
            long addr3 = (remaining > 2) ? (long)nodes[i + 2] * vectorByteSize : addr1;
            VectorOp(seg, scratchScores, addr1, addr2, addr3, addr3, query.Length);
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

    internal abstract void VectorOp(MemorySegment seg, float[] scores, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount);
    internal abstract float NormalizeRawScore(float value);
    internal sealed class CosineScorer : Lucene99MemorySegmentFloatVectorScorer
    {
        internal static readonly MemorySegmentBulkVectorOps.Cosine CosOps = MemorySegmentBulkVectorOps.CosInstance;
        internal CosineScorer(MemorySegment seg, FloatVectorValues values, float[] query) : base(seg, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            // Java copies a single vector first, to compare it as any other
            return NormalizeRawScore(CosOps.DoCosine(seg, query, (long)node * vectorByteSize, query.Length));
        }

        internal override void VectorOp(MemorySegment seg, float[] scores, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
        {
            CosOps.CosineBulk(seg, scores, query, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
        }

        internal override float NormalizeRawScore(float rawScore)
        {
            return VectorUtil.NormalizeToUnitInterval(rawScore);
        }
    }

    internal sealed class DotProductScorer : Lucene99MemorySegmentFloatVectorScorer
    {
        internal static readonly MemorySegmentBulkVectorOps.DotProduct DotOps = MemorySegmentBulkVectorOps.DotInstance;
        internal DotProductScorer(MemorySegment input, FloatVectorValues values, float[] query) : base(input, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            return NormalizeRawScore(DotOps.DoDotProduct(seg, query, (long)node * vectorByteSize, query.Length));
        }

        internal override void VectorOp(MemorySegment seg, float[] scores, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
        {
            DotOps.DotProductBulk(seg, scores, query, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
        }

        internal override float NormalizeRawScore(float rawScore)
        {
            return VectorUtil.NormalizeToUnitInterval(rawScore);
        }
    }

    internal sealed class EuclideanScorer : Lucene99MemorySegmentFloatVectorScorer
    {
        internal static readonly MemorySegmentBulkVectorOps.SqrDistance SqrOps = MemorySegmentBulkVectorOps.SqrInstance;
        internal EuclideanScorer(MemorySegment seg, FloatVectorValues values, float[] query) : base(seg, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            return NormalizeRawScore(SqrOps.DoSqrDistance(seg, query, (long)node * vectorByteSize, query.Length));
        }

        internal override void VectorOp(MemorySegment seg, float[] scores, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
        {
            SqrOps.SqrDistanceBulk(seg, scores, query, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
        }

        internal override float NormalizeRawScore(float rawScore)
        {
            return VectorUtil.NormalizeDistanceToUnitInterval(rawScore);
        }
    }

    internal sealed class MaxInnerProductScorer : Lucene99MemorySegmentFloatVectorScorer
    {
        internal static readonly MemorySegmentBulkVectorOps.DotProduct DotOps = MemorySegmentBulkVectorOps.DotInstance;
        internal MaxInnerProductScorer(MemorySegment seg, FloatVectorValues values, float[] query) : base(seg, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            return NormalizeRawScore(DotOps.DoDotProduct(seg, query, (long)node * vectorByteSize, query.Length));
        }

        internal override void VectorOp(MemorySegment seg, float[] scores, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
        {
            DotOps.DotProductBulk(seg, scores, query, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
        }

        internal override float NormalizeRawScore(float rawScore)
        {
            return VectorUtil.ScaleMaxInnerProductScore(rawScore);
        }
    }
}
