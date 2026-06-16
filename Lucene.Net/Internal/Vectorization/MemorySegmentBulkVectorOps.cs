using static Lucene.Internal.Vectorization.PanamaVectorConstants;
using static Lucene.Internal.Vectorization.PanamaVectorUtilSupport;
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
public sealed class MemorySegmentBulkVectorOps
{
    internal static readonly VectorSpecies<float> FLOAT_SPECIES = VectorSpecies.Of(typeof(float), VectorShape.ForBitSize(PREFERRED_VECTOR_BITSIZE));
    internal static readonly ByteOrder LE = ByteOrder.LittleEndian;
    internal static readonly ValueLayout.OfFloat LAYOUT_LE_FLOAT = ValueLayout.JAVA_FLOAT_UNALIGNED.WithOrder(LE);
    public static readonly DotProduct DOT_INSTANCE = new DotProduct();
    public static readonly Cosine COS_INSTANCE = new Cosine();
    public static readonly SqrDistance SQR_INSTANCE = new SqrDistance();
    private MemorySegmentBulkVectorOps()
    {
    }

    public sealed class DotProduct
    {
        private DotProduct()
        {
        }

        public void DotProductBulk(MemorySegment dataSeg, float[] scores, float[] q, long d1, long d2, long d3, long d4, int elementCount)
        {
            DotProductBulkImpl(dataSeg, scores, q, -1L, d1, d2, d3, d4, elementCount);
        }

        public void DotProductBulk(MemorySegment seg, float[] scores, long q, long d1, long d2, long d3, long d4, int elementCount)
        {
            DotProductBulkImpl(seg, scores, null, q, d1, d2, d3, d4, elementCount);
        }

        public float DotProduct(MemorySegment seg, long q, long d, int elementCount)
        {
            int i = 0;
            FloatVector sv = FloatVector.Zero(FLOAT_SPECIES);
            int limit = FLOAT_SPECIES.LoopBound(elementCount);
            for (; i < limit; i += FLOAT_SPECIES.length())
            {
                long offset = (long)(i) * sizeof(float);
                FloatVector qv = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, q + offset, LE);
                FloatVector dv = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d + offset, LE);
                sv = Fma(qv, dv, sv);
            }

            float score = sv.ReduceLanes(VectorOperators.ADD);
            for (; i < elementCount; i++)
            {
                long offset = (long)(i) * sizeof(float);
                score += seg.Get(LAYOUT_LE_FLOAT, q + offset) * seg.Get(LAYOUT_LE_FLOAT, d + offset);
            }

            return score;
        }

        private void DotProductBulkImpl(MemorySegment seg, float[] scores, float[] qArray, long qOffset, long d1, long d2, long d3, long d4, int elementCount)
        {
            int i = 0;
            FloatVector sv1 = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector sv2 = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector sv3 = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector sv4 = FloatVector.Zero(FLOAT_SPECIES);
            int limit = FLOAT_SPECIES.LoopBound(elementCount);
            for (; i < limit; i += FLOAT_SPECIES.length())
            {
                long offset = (long)(i) * sizeof(float);
                FloatVector dv1 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d1 + offset, LE);
                FloatVector dv2 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d2 + offset, LE);
                FloatVector dv3 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d3 + offset, LE);
                FloatVector dv4 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d4 + offset, LE);
                FloatVector qv;
                if (qOffset == -1L)
                {
                    qv = FloatVector.FromArray(FLOAT_SPECIES, qArray, i);
                }
                else
                {
                    qv = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, qOffset + offset, LE);
                }

                sv1 = Fma(qv, dv1, sv1);
                sv2 = Fma(qv, dv2, sv2);
                sv3 = Fma(qv, dv3, sv3);
                sv4 = Fma(qv, dv4, sv4);
            }

            float sum1 = sv1.ReduceLanes(VectorOperators.ADD);
            float sum2 = sv2.ReduceLanes(VectorOperators.ADD);
            float sum3 = sv3.ReduceLanes(VectorOperators.ADD);
            float sum4 = sv4.ReduceLanes(VectorOperators.ADD);
            for (; i < elementCount; i++)
            {
                long offset = (long)(i) * sizeof(float);
                float qValue;
                if (qOffset == -1L)
                {
                    qValue = qArray[i];
                }
                else
                {
                    qValue = seg.Get(LAYOUT_LE_FLOAT, qOffset + offset);
                }

                sum1 = Fma(qValue, seg.Get(LAYOUT_LE_FLOAT, d1 + offset), sum1);
                sum2 = Fma(qValue, seg.Get(LAYOUT_LE_FLOAT, d2 + offset), sum2);
                sum3 = Fma(qValue, seg.Get(LAYOUT_LE_FLOAT, d3 + offset), sum3);
                sum4 = Fma(qValue, seg.Get(LAYOUT_LE_FLOAT, d4 + offset), sum4);
            }

            scores[0] = sum1;
            scores[1] = sum2;
            scores[2] = sum3;
            scores[3] = sum4;
        }
    }

    public sealed class Cosine
    {
        private Cosine()
        {
        }

        public void CosineBulk(MemorySegment dataSeg, float[] scores, float[] q, long d1, long d2, long d3, long d4, int elementCount)
        {
            CosineBulkImpl(dataSeg, scores, q, -1L, d1, d2, d3, d4, elementCount);
        }

        public void CosineBulk(MemorySegment seg, float[] scores, long q, long d1, long d2, long d3, long d4, int elementCount)
        {
            CosineBulkImpl(seg, scores, null, q, d1, d2, d3, d4, elementCount);
        }

        public float Cosine(MemorySegment seg, long q, long d, int elementCount)
        {
            int i = 0;
            FloatVector sv = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector qvNorm = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector dvNorm = FloatVector.Zero(FLOAT_SPECIES);
            int limit = FLOAT_SPECIES.LoopBound(elementCount);
            for (; i < limit; i += FLOAT_SPECIES.length())
            {
                long offset = (long)(i) * sizeof(float);
                FloatVector qv = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, q + offset, LE);
                FloatVector dv = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d + offset, LE);
                sv = Fma(qv, dv, sv);
                qvNorm = Fma(qv, qv, qvNorm);
                dvNorm = Fma(dv, dv, dvNorm);
            }

            float sum = sv.ReduceLanes(VectorOperators.ADD);
            float qNorm = qvNorm.ReduceLanes(VectorOperators.ADD);
            float dNorm = dvNorm.ReduceLanes(VectorOperators.ADD);
            for (; i < elementCount; i++)
            {
                long offset = (long)(i) * sizeof(float);
                float qValue = seg.Get(LAYOUT_LE_FLOAT, q + offset);
                float dValue = seg.Get(LAYOUT_LE_FLOAT, d + offset);
                sum = Fma(qValue, dValue, sum);
                qNorm = Fma(qValue, qValue, qNorm);
                dNorm = Fma(dValue, dValue, dNorm);
            }

            return (float)((sum / Math.Sqrt((double)(qNorm) * (double)(dNorm))));
        }

        private void CosineBulkImpl(MemorySegment seg, float[] scores, float[] qArray, long qOffset, long d1, long d2, long d3, long d4, int elementCount)
        {
            int i = 0;
            FloatVector sv1 = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector sv2 = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector sv3 = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector sv4 = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector qvNorm = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector dv1Norm = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector dv2Norm = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector dv3Norm = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector dv4Norm = FloatVector.Zero(FLOAT_SPECIES);
            int limit = FLOAT_SPECIES.LoopBound(elementCount);
            for (; i < limit; i += FLOAT_SPECIES.length())
            {
                long offset = (long)(i) * sizeof(float);
                FloatVector dv1 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d1 + offset, LE);
                FloatVector dv2 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d2 + offset, LE);
                FloatVector dv3 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d3 + offset, LE);
                FloatVector dv4 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d4 + offset, LE);
                FloatVector qv;
                if (qOffset == -1L)
                {
                    qv = FloatVector.FromArray(FLOAT_SPECIES, qArray, i);
                }
                else
                {
                    qv = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, qOffset + offset, LE);
                }

                qvNorm = Fma(qv, qv, qvNorm);
                dv1Norm = Fma(dv1, dv1, dv1Norm);
                sv1 = Fma(qv, dv1, sv1);
                dv2Norm = Fma(dv2, dv2, dv2Norm);
                sv2 = Fma(qv, dv2, sv2);
                dv3Norm = Fma(dv3, dv3, dv3Norm);
                sv3 = Fma(qv, dv3, sv3);
                dv4Norm = Fma(dv4, dv4, dv4Norm);
                sv4 = Fma(qv, dv4, sv4);
            }

            float sum1 = sv1.ReduceLanes(VectorOperators.ADD);
            float sum2 = sv2.ReduceLanes(VectorOperators.ADD);
            float sum3 = sv3.ReduceLanes(VectorOperators.ADD);
            float sum4 = sv4.ReduceLanes(VectorOperators.ADD);
            float qNorm = qvNorm.ReduceLanes(VectorOperators.ADD);
            float d1Norm = dv1Norm.ReduceLanes(VectorOperators.ADD);
            float d2Norm = dv2Norm.ReduceLanes(VectorOperators.ADD);
            float d3Norm = dv3Norm.ReduceLanes(VectorOperators.ADD);
            float d4Norm = dv4Norm.ReduceLanes(VectorOperators.ADD);
            for (; i < elementCount; i++)
            {
                long offset = (long)(i) * sizeof(float);
                float qValue;
                if (qOffset == -1L)
                {
                    qValue = qArray[i];
                }
                else
                {
                    qValue = seg.Get(LAYOUT_LE_FLOAT, qOffset + offset);
                }

                float d1Value = seg.Get(LAYOUT_LE_FLOAT, d1 + offset);
                float d2Value = seg.Get(LAYOUT_LE_FLOAT, d2 + offset);
                float d3Value = seg.Get(LAYOUT_LE_FLOAT, d3 + offset);
                float d4Value = seg.Get(LAYOUT_LE_FLOAT, d4 + offset);
                sum1 = Fma(qValue, d1Value, sum1);
                sum2 = Fma(qValue, d2Value, sum2);
                sum3 = Fma(qValue, d3Value, sum3);
                sum4 = Fma(qValue, d4Value, sum4);
                qNorm = Fma(qValue, qValue, qNorm);
                d1Norm = Fma(d1Value, d1Value, d1Norm);
                d2Norm = Fma(d2Value, d2Value, d2Norm);
                d3Norm = Fma(d3Value, d3Value, d3Norm);
                d4Norm = Fma(d4Value, d4Value, d4Norm);
            }

            scores[0] = (float)((sum1 / Math.Sqrt((double)(qNorm) * (double)(d1Norm))));
            scores[1] = (float)((sum2 / Math.Sqrt((double)(qNorm) * (double)(d2Norm))));
            scores[2] = (float)((sum3 / Math.Sqrt((double)(qNorm) * (double)(d3Norm))));
            scores[3] = (float)((sum4 / Math.Sqrt((double)(qNorm) * (double)(d4Norm))));
        }
    }

    public sealed class SqrDistance
    {
        private SqrDistance()
        {
        }

        public void SqrDistanceBulk(MemorySegment dataSeg, float[] scores, float[] q, long d1, long d2, long d3, long d4, int elementCount)
        {
            SqrDistanceBulkImpl(dataSeg, scores, q, -1L, d1, d2, d3, d4, elementCount);
        }

        public void SqrDistanceBulk(MemorySegment seg, float[] scores, long q, long d1, long d2, long d3, long d4, int elementCount)
        {
            SqrDistanceBulkImpl(seg, scores, null, q, d1, d2, d3, d4, elementCount);
        }

        public float SqrDistance(MemorySegment seg, long q, long d, int elementCount)
        {
            int i = 0;
            FloatVector sv = FloatVector.Zero(FLOAT_SPECIES);
            int limit = FLOAT_SPECIES.LoopBound(elementCount);
            for (; i < limit; i += FLOAT_SPECIES.length())
            {
                long offset = (long)(i) * sizeof(float);
                FloatVector qv = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, q + offset, LE);
                FloatVector dv = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d + offset, LE);
                FloatVector diff = qv.Sub(dv);
                sv = Fma(diff, diff, sv);
            }

            float score = sv.ReduceLanes(VectorOperators.ADD);
            for (; i < elementCount; i++)
            {
                long offset = (long)(i) * sizeof(float);
                float diff = seg.Get(LAYOUT_LE_FLOAT, q + offset) - seg.Get(LAYOUT_LE_FLOAT, d + offset);
                score = Fma(diff, diff, score);
            }

            return score;
        }

        private void SqrDistanceBulkImpl(MemorySegment seg, float[] scores, float[] qArray, long qOffset, long d1, long d2, long d3, long d4, int elementCount)
        {
            int i = 0;
            FloatVector sv1 = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector sv2 = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector sv3 = FloatVector.Zero(FLOAT_SPECIES);
            FloatVector sv4 = FloatVector.Zero(FLOAT_SPECIES);
            int limit = FLOAT_SPECIES.LoopBound(elementCount);
            for (; i < limit; i += FLOAT_SPECIES.length())
            {
                long offset = (long)(i) * sizeof(float);
                FloatVector dv1 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d1 + offset, LE);
                FloatVector dv2 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d2 + offset, LE);
                FloatVector dv3 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d3 + offset, LE);
                FloatVector dv4 = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, d4 + offset, LE);
                FloatVector qv;
                if (qOffset == -1L)
                {
                    qv = FloatVector.FromArray(FLOAT_SPECIES, qArray, i);
                }
                else
                {
                    qv = FloatVector.FromMemorySegment(FLOAT_SPECIES, seg, qOffset + offset, LE);
                }

                FloatVector diff1 = qv.Sub(dv1);
                FloatVector diff2 = qv.Sub(dv2);
                FloatVector diff3 = qv.Sub(dv3);
                FloatVector diff4 = qv.Sub(dv4);
                sv1 = Fma(diff1, diff1, sv1);
                sv2 = Fma(diff2, diff2, sv2);
                sv3 = Fma(diff3, diff3, sv3);
                sv4 = Fma(diff4, diff4, sv4);
            }

            float sum1 = sv1.ReduceLanes(VectorOperators.ADD);
            float sum2 = sv2.ReduceLanes(VectorOperators.ADD);
            float sum3 = sv3.ReduceLanes(VectorOperators.ADD);
            float sum4 = sv4.ReduceLanes(VectorOperators.ADD);
            for (; i < elementCount; i++)
            {
                long offset = (long)(i) * sizeof(float);
                float qValue;
                if (qOffset == -1L)
                {
                    qValue = qArray[i];
                }
                else
                {
                    qValue = seg.Get(LAYOUT_LE_FLOAT, qOffset + offset);
                }

                float diff1 = qValue - seg.Get(LAYOUT_LE_FLOAT, d1 + offset);
                float diff2 = qValue - seg.Get(LAYOUT_LE_FLOAT, d2 + offset);
                float diff3 = qValue - seg.Get(LAYOUT_LE_FLOAT, d3 + offset);
                float diff4 = qValue - seg.Get(LAYOUT_LE_FLOAT, d4 + offset);
                sum1 = Fma(diff1, diff1, sum1);
                sum2 = Fma(diff2, diff2, sum2);
                sum3 = Fma(diff3, diff3, sum3);
                sum4 = Fma(diff4, diff4, sum4);
            }

            scores[0] = sum1;
            scores[1] = sum2;
            scores[2] = sum3;
            scores[3] = sum4;
        }
    }
}