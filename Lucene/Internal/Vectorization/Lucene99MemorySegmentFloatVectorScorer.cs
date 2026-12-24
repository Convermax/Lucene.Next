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

internal abstract class Lucene99MemorySegmentFloatVectorScorer : RandomVectorScorer.AbstractRandomVectorScorer
{
    internal readonly FloatVectorValues values;
    internal readonly int vectorByteSize;
    internal readonly MemorySegment seg;
    internal readonly float[] query;
    internal readonly float[] scratchScores = new float[4];
    /// <summary>
    /// Return an optional whose value, if present, is the scorer. Otherwise, an empty optional is
    /// returned.
    /// </summary>
    public static Optional<Lucene99MemorySegmentFloatVectorScorer> Create(VectorSimilarityFunction type, IndexInput input, FloatVectorValues values, float[] query)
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
            COSINE => Optional.Of(new CosineScorer(seg, values, query)),
            DOT_PRODUCT => Optional.Of(new DotProductScorer(seg, values, query)),
            EUCLIDEAN => Optional.Of(new EuclideanScorer(seg, values, query)),
            MAXIMUM_INNER_PRODUCT => Optional.Of(new MaxInnerProductScorer(seg, values, query))
        };
    }

    internal Lucene99MemorySegmentFloatVectorScorer(MemorySegment seg, FloatVectorValues values, float[] query) : base(values)
    {
        this.values = values;
        this.seg = seg;
        this.vectorByteSize = values.GetVectorByteLength();
        this.query = query;
    }

    internal static void CheckInvariants(int maxOrd, int vectorByteLength, IndexInput input)
    {
        if (input.Length() < (long)(vectorByteLength) * maxOrd)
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

    public virtual float BulkScore(int[] nodes, float[] scores, int numNodes)
    {
        int i = 0;
        int limit = numNodes & ~3;
        float maxScore = Float.NEGATIVE_INFINITY;
        for (; i < limit; i += 4)
        {
            long offset1 = (long)(nodes[i]) * vectorByteSize;
            long offset2 = (long)(nodes[i + 1]) * vectorByteSize;
            long offset3 = (long)(nodes[i + 2]) * vectorByteSize;
            long offset4 = (long)(nodes[i + 3]) * vectorByteSize;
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
            long addr1 = (long)(nodes[i]) * vectorByteSize;
            long addr2 = (remaining > 1) ? (long)(nodes[i + 1]) * vectorByteSize : addr1;
            long addr3 = (remaining > 2) ? (long)(nodes[i + 2]) * vectorByteSize : addr1;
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
        internal static readonly MemorySegmentBulkVectorOps.Cosine COS_OPS = MemorySegmentBulkVectorOps.COS_INSTANCE;
        internal CosineScorer(MemorySegment seg, FloatVectorValues values, float[] query) : base(seg, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            // just delegates to existing scorer that copies on-heap
            return VectorSimilarityFunction.COSINE.Compare(query, values.VectorValue(node));
        }

        internal override void VectorOp(MemorySegment seg, float[] scores, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
        {
            COS_OPS.CosineBulk(seg, scores, query, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
        }

        internal override float NormalizeRawScore(float rawScore)
        {
            return VectorUtil.NormalizeToUnitInterval(rawScore);
        }
    }

    internal sealed class DotProductScorer : Lucene99MemorySegmentFloatVectorScorer
    {
        internal static readonly MemorySegmentBulkVectorOps.DotProduct DOT_OPS = MemorySegmentBulkVectorOps.DOT_INSTANCE;
        internal DotProductScorer(MemorySegment input, FloatVectorValues values, float[] query) : base(input, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            // just delegates to existing scorer that copies on-heap
            return VectorSimilarityFunction.DOT_PRODUCT.Compare(query, values.VectorValue(node));
        }

        internal override void VectorOp(MemorySegment seg, float[] scores, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
        {
            DOT_OPS.DotProductBulk(seg, scores, query, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
        }

        internal override float NormalizeRawScore(float rawScore)
        {
            return VectorUtil.NormalizeToUnitInterval(rawScore);
        }
    }

    internal sealed class EuclideanScorer : Lucene99MemorySegmentFloatVectorScorer
    {
        internal static readonly MemorySegmentBulkVectorOps.SqrDistance SQR_OPS = MemorySegmentBulkVectorOps.SQR_INSTANCE;
        internal EuclideanScorer(MemorySegment seg, FloatVectorValues values, float[] query) : base(seg, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            // just delegates to existing scorer that copies on-heap
            return VectorSimilarityFunction.EUCLIDEAN.Compare(query, values.VectorValue(node));
        }

        internal override void VectorOp(MemorySegment seg, float[] scores, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
        {
            SQR_OPS.SqrDistanceBulk(seg, scores, query, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
        }

        internal override float NormalizeRawScore(float rawScore)
        {
            return VectorUtil.NormalizeDistanceToUnitInterval(rawScore);
        }
    }

    internal sealed class MaxInnerProductScorer : Lucene99MemorySegmentFloatVectorScorer
    {
        internal static readonly MemorySegmentBulkVectorOps.DotProduct DOT_OPS = MemorySegmentBulkVectorOps.DOT_INSTANCE;
        internal MaxInnerProductScorer(MemorySegment seg, FloatVectorValues values, float[] query) : base(seg, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            // just delegates to existing scorer that copies on-heap
            return VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT.Compare(query, values.VectorValue(node));
        }

        internal override void VectorOp(MemorySegment seg, float[] scores, long node1Offset, long node2Offset, long node3Offset, long node4Offset, int elementCount)
        {
            DOT_OPS.DotProductBulk(seg, scores, query, node1Offset, node2Offset, node3Offset, node4Offset, elementCount);
        }

        internal override float NormalizeRawScore(float rawScore)
        {
            return VectorUtil.ScaleMaxInnerProductScore(rawScore);
        }
    }
}
