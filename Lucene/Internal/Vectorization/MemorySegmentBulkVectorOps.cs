using System.Numerics;
using System.Runtime.InteropServices;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// Implementations of bulk vector comparison operations. Currently only supports float32.
/// <para/>
/// Java adds up one sum for each of the four vectors. A processor can do twice as much at a time, so here most have two.
/// </summary>
internal static class MemorySegmentBulkVectorOps
{
    internal static readonly DotProduct DotInstance = new DotProduct();
    internal static readonly Cosine CosInstance = new Cosine();
    internal static readonly SqrDistance SqrInstance = new SqrDistance();

    internal sealed class DotProduct
    {
        internal void DotProductBulk(MemorySegment dataSeg, float[] scores, float[] q, long d1, long d2, long d3, long d4, int elementCount)
        {
            using MemorySegment.Access data = dataSeg.Open();
            DotProductBulkImpl(q.AsSpan(0, elementCount), data.Get<float>(d1, elementCount), data.Get<float>(d2, elementCount), data.Get<float>(d3, elementCount), data.Get<float>(d4, elementCount), scores);
        }

        internal void DotProductBulk(MemorySegment seg, float[] scores, long q, long d1, long d2, long d3, long d4, int elementCount)
        {
            using MemorySegment.Access data = seg.Open();
            DotProductBulkImpl(data.Get<float>(q, elementCount), data.Get<float>(d1, elementCount), data.Get<float>(d2, elementCount), data.Get<float>(d3, elementCount), data.Get<float>(d4, elementCount), scores);
        }

        internal float DoDotProduct(MemorySegment seg, float[] q, long d, int elementCount)
        {
            using MemorySegment.Access data = seg.Open();
            return SimdVectorUtilSupport.DotProduct(q.AsSpan(0, elementCount), data.Get<float>(d, elementCount));
        }

        internal float DoDotProduct(MemorySegment seg, long q, long d, int elementCount)
        {
            using MemorySegment.Access data = seg.Open();
            return SimdVectorUtilSupport.DotProduct(data.Get<float>(q, elementCount), data.Get<float>(d, elementCount));
        }

        internal static void DotProductBulkImpl(ReadOnlySpan<float> q, ReadOnlySpan<float> d1, ReadOnlySpan<float> d2, ReadOnlySpan<float> d3, ReadOnlySpan<float> d4, float[] scores)
        {
            ref float q0 = ref MemoryMarshal.GetReference(q);
            ref float d10 = ref MemoryMarshal.GetReference(d1);
            ref float d20 = ref MemoryMarshal.GetReference(d2);
            ref float d30 = ref MemoryMarshal.GetReference(d3);
            ref float d40 = ref MemoryMarshal.GetReference(d4);
            Vector<float> sv1 = default, sv2 = default, sv3 = default, sv4 = default;
            Vector<float> tv1 = default, tv2 = default, tv3 = default, tv4 = default;
            int width = Vector<float>.Count;
            int i = 0;
            for (; i <= q.Length - 2 * width; i += 2 * width)
            {
                nuint s = (nuint)i, t = (nuint)(i + width);
                Vector<float> qs = Vector.LoadUnsafe(ref q0, s), qt = Vector.LoadUnsafe(ref q0, t);
                sv1 = Vector.MultiplyAddEstimate(qs, Vector.LoadUnsafe(ref d10, s), sv1);
                tv1 = Vector.MultiplyAddEstimate(qt, Vector.LoadUnsafe(ref d10, t), tv1);
                sv2 = Vector.MultiplyAddEstimate(qs, Vector.LoadUnsafe(ref d20, s), sv2);
                tv2 = Vector.MultiplyAddEstimate(qt, Vector.LoadUnsafe(ref d20, t), tv2);
                sv3 = Vector.MultiplyAddEstimate(qs, Vector.LoadUnsafe(ref d30, s), sv3);
                tv3 = Vector.MultiplyAddEstimate(qt, Vector.LoadUnsafe(ref d30, t), tv3);
                sv4 = Vector.MultiplyAddEstimate(qs, Vector.LoadUnsafe(ref d40, s), sv4);
                tv4 = Vector.MultiplyAddEstimate(qt, Vector.LoadUnsafe(ref d40, t), tv4);
            }

            for (; i <= q.Length - width; i += width)
            {
                Vector<float> qs = Vector.LoadUnsafe(ref q0, (nuint)i);
                sv1 = Vector.MultiplyAddEstimate(qs, Vector.LoadUnsafe(ref d10, (nuint)i), sv1);
                sv2 = Vector.MultiplyAddEstimate(qs, Vector.LoadUnsafe(ref d20, (nuint)i), sv2);
                sv3 = Vector.MultiplyAddEstimate(qs, Vector.LoadUnsafe(ref d30, (nuint)i), sv3);
                sv4 = Vector.MultiplyAddEstimate(qs, Vector.LoadUnsafe(ref d40, (nuint)i), sv4);
            }

            float sum1 = Vector.Sum(sv1 + tv1);
            float sum2 = Vector.Sum(sv2 + tv2);
            float sum3 = Vector.Sum(sv3 + tv3);
            float sum4 = Vector.Sum(sv4 + tv4);
            for (; i < q.Length; i++)
            {
                sum1 = float.MultiplyAddEstimate(q[i], d1[i], sum1);
                sum2 = float.MultiplyAddEstimate(q[i], d2[i], sum2);
                sum3 = float.MultiplyAddEstimate(q[i], d3[i], sum3);
                sum4 = float.MultiplyAddEstimate(q[i], d4[i], sum4);
            }

            scores[0] = sum1;
            scores[1] = sum2;
            scores[2] = sum3;
            scores[3] = sum4;
        }
    }

    // -- cosine
    internal sealed class Cosine
    {
        internal void CosineBulk(MemorySegment dataSeg, float[] scores, float[] q, long d1, long d2, long d3, long d4, int elementCount)
        {
            using MemorySegment.Access data = dataSeg.Open();
            CosineBulkImpl(q.AsSpan(0, elementCount), data.Get<float>(d1, elementCount), data.Get<float>(d2, elementCount), data.Get<float>(d3, elementCount), data.Get<float>(d4, elementCount), scores);
        }

        internal void CosineBulk(MemorySegment seg, float[] scores, long q, long d1, long d2, long d3, long d4, int elementCount)
        {
            using MemorySegment.Access data = seg.Open();
            CosineBulkImpl(data.Get<float>(q, elementCount), data.Get<float>(d1, elementCount), data.Get<float>(d2, elementCount), data.Get<float>(d3, elementCount), data.Get<float>(d4, elementCount), scores);
        }

        internal float DoCosine(MemorySegment seg, float[] q, long d, int elementCount)
        {
            using MemorySegment.Access data = seg.Open();
            return SimdVectorUtilSupport.Cosine(q.AsSpan(0, elementCount), data.Get<float>(d, elementCount));
        }

        internal float DoCosine(MemorySegment seg, long q, long d, int elementCount)
        {
            using MemorySegment.Access data = seg.Open();
            return SimdVectorUtilSupport.Cosine(data.Get<float>(q, elementCount), data.Get<float>(d, elementCount));
        }

        internal static void CosineBulkImpl(ReadOnlySpan<float> q, ReadOnlySpan<float> d1, ReadOnlySpan<float> d2, ReadOnlySpan<float> d3, ReadOnlySpan<float> d4, float[] scores)
        {
            ref float q0 = ref MemoryMarshal.GetReference(q);
            ref float d10 = ref MemoryMarshal.GetReference(d1);
            ref float d20 = ref MemoryMarshal.GetReference(d2);
            ref float d30 = ref MemoryMarshal.GetReference(d3);
            ref float d40 = ref MemoryMarshal.GetReference(d4);
            Vector<float> sv1 = default, sv2 = default, sv3 = default, sv4 = default;
            Vector<float> qvNorm = default, dv1Norm = default, dv2Norm = default, dv3Norm = default, dv4Norm = default;
            int width = Vector<float>.Count;
            int i = 0;
            for (; i <= q.Length - width; i += width)
            {
                Vector<float> qv = Vector.LoadUnsafe(ref q0, (nuint)i);
                Vector<float> dv1 = Vector.LoadUnsafe(ref d10, (nuint)i);
                Vector<float> dv2 = Vector.LoadUnsafe(ref d20, (nuint)i);
                Vector<float> dv3 = Vector.LoadUnsafe(ref d30, (nuint)i);
                Vector<float> dv4 = Vector.LoadUnsafe(ref d40, (nuint)i);
                qvNorm = Vector.MultiplyAddEstimate(qv, qv, qvNorm);
                dv1Norm = Vector.MultiplyAddEstimate(dv1, dv1, dv1Norm);
                sv1 = Vector.MultiplyAddEstimate(qv, dv1, sv1);
                dv2Norm = Vector.MultiplyAddEstimate(dv2, dv2, dv2Norm);
                sv2 = Vector.MultiplyAddEstimate(qv, dv2, sv2);
                dv3Norm = Vector.MultiplyAddEstimate(dv3, dv3, dv3Norm);
                sv3 = Vector.MultiplyAddEstimate(qv, dv3, sv3);
                dv4Norm = Vector.MultiplyAddEstimate(dv4, dv4, dv4Norm);
                sv4 = Vector.MultiplyAddEstimate(qv, dv4, sv4);
            }

            float sum1 = Vector.Sum(sv1);
            float sum2 = Vector.Sum(sv2);
            float sum3 = Vector.Sum(sv3);
            float sum4 = Vector.Sum(sv4);
            float qNorm = Vector.Sum(qvNorm);
            float d1Norm = Vector.Sum(dv1Norm);
            float d2Norm = Vector.Sum(dv2Norm);
            float d3Norm = Vector.Sum(dv3Norm);
            float d4Norm = Vector.Sum(dv4Norm);
            for (; i < q.Length; i++)
            {
                sum1 = float.MultiplyAddEstimate(q[i], d1[i], sum1);
                sum2 = float.MultiplyAddEstimate(q[i], d2[i], sum2);
                sum3 = float.MultiplyAddEstimate(q[i], d3[i], sum3);
                sum4 = float.MultiplyAddEstimate(q[i], d4[i], sum4);
                qNorm = float.MultiplyAddEstimate(q[i], q[i], qNorm);
                d1Norm = float.MultiplyAddEstimate(d1[i], d1[i], d1Norm);
                d2Norm = float.MultiplyAddEstimate(d2[i], d2[i], d2Norm);
                d3Norm = float.MultiplyAddEstimate(d3[i], d3[i], d3Norm);
                d4Norm = float.MultiplyAddEstimate(d4[i], d4[i], d4Norm);
            }

            scores[0] = (float)(sum1 / Math.Sqrt((double)qNorm * (double)d1Norm));
            scores[1] = (float)(sum2 / Math.Sqrt((double)qNorm * (double)d2Norm));
            scores[2] = (float)(sum3 / Math.Sqrt((double)qNorm * (double)d3Norm));
            scores[3] = (float)(sum4 / Math.Sqrt((double)qNorm * (double)d4Norm));
        }
    }

    // -- square distance
    internal sealed class SqrDistance
    {
        internal void SqrDistanceBulk(MemorySegment dataSeg, float[] scores, float[] q, long d1, long d2, long d3, long d4, int elementCount)
        {
            using MemorySegment.Access data = dataSeg.Open();
            SqrDistanceBulkImpl(q.AsSpan(0, elementCount), data.Get<float>(d1, elementCount), data.Get<float>(d2, elementCount), data.Get<float>(d3, elementCount), data.Get<float>(d4, elementCount), scores);
        }

        internal void SqrDistanceBulk(MemorySegment seg, float[] scores, long q, long d1, long d2, long d3, long d4, int elementCount)
        {
            using MemorySegment.Access data = seg.Open();
            SqrDistanceBulkImpl(data.Get<float>(q, elementCount), data.Get<float>(d1, elementCount), data.Get<float>(d2, elementCount), data.Get<float>(d3, elementCount), data.Get<float>(d4, elementCount), scores);
        }

        internal float DoSqrDistance(MemorySegment seg, float[] q, long d, int elementCount)
        {
            using MemorySegment.Access data = seg.Open();
            return SimdVectorUtilSupport.SquareDistance(q.AsSpan(0, elementCount), data.Get<float>(d, elementCount));
        }

        internal float DoSqrDistance(MemorySegment seg, long q, long d, int elementCount)
        {
            using MemorySegment.Access data = seg.Open();
            return SimdVectorUtilSupport.SquareDistance(data.Get<float>(q, elementCount), data.Get<float>(d, elementCount));
        }

        internal static void SqrDistanceBulkImpl(ReadOnlySpan<float> q, ReadOnlySpan<float> d1, ReadOnlySpan<float> d2, ReadOnlySpan<float> d3, ReadOnlySpan<float> d4, float[] scores)
        {
            ref float q0 = ref MemoryMarshal.GetReference(q);
            ref float d10 = ref MemoryMarshal.GetReference(d1);
            ref float d20 = ref MemoryMarshal.GetReference(d2);
            ref float d30 = ref MemoryMarshal.GetReference(d3);
            ref float d40 = ref MemoryMarshal.GetReference(d4);
            Vector<float> sv1 = default, sv2 = default, sv3 = default, sv4 = default;
            Vector<float> tv1 = default, tv2 = default, tv3 = default, tv4 = default;
            int width = Vector<float>.Count;
            int i = 0;
            for (; i <= q.Length - 2 * width; i += 2 * width)
            {
                nuint s = (nuint)i, t = (nuint)(i + width);
                Vector<float> qs = Vector.LoadUnsafe(ref q0, s), qt = Vector.LoadUnsafe(ref q0, t);
                Vector<float> diff = qs - Vector.LoadUnsafe(ref d10, s);
                sv1 = Vector.MultiplyAddEstimate(diff, diff, sv1);
                diff = qt - Vector.LoadUnsafe(ref d10, t);
                tv1 = Vector.MultiplyAddEstimate(diff, diff, tv1);
                diff = qs - Vector.LoadUnsafe(ref d20, s);
                sv2 = Vector.MultiplyAddEstimate(diff, diff, sv2);
                diff = qt - Vector.LoadUnsafe(ref d20, t);
                tv2 = Vector.MultiplyAddEstimate(diff, diff, tv2);
                diff = qs - Vector.LoadUnsafe(ref d30, s);
                sv3 = Vector.MultiplyAddEstimate(diff, diff, sv3);
                diff = qt - Vector.LoadUnsafe(ref d30, t);
                tv3 = Vector.MultiplyAddEstimate(diff, diff, tv3);
                diff = qs - Vector.LoadUnsafe(ref d40, s);
                sv4 = Vector.MultiplyAddEstimate(diff, diff, sv4);
                diff = qt - Vector.LoadUnsafe(ref d40, t);
                tv4 = Vector.MultiplyAddEstimate(diff, diff, tv4);
            }

            for (; i <= q.Length - width; i += width)
            {
                Vector<float> qs = Vector.LoadUnsafe(ref q0, (nuint)i);
                Vector<float> diff1 = qs - Vector.LoadUnsafe(ref d10, (nuint)i);
                Vector<float> diff2 = qs - Vector.LoadUnsafe(ref d20, (nuint)i);
                Vector<float> diff3 = qs - Vector.LoadUnsafe(ref d30, (nuint)i);
                Vector<float> diff4 = qs - Vector.LoadUnsafe(ref d40, (nuint)i);
                sv1 = Vector.MultiplyAddEstimate(diff1, diff1, sv1);
                sv2 = Vector.MultiplyAddEstimate(diff2, diff2, sv2);
                sv3 = Vector.MultiplyAddEstimate(diff3, diff3, sv3);
                sv4 = Vector.MultiplyAddEstimate(diff4, diff4, sv4);
            }

            float sum1 = Vector.Sum(sv1 + tv1);
            float sum2 = Vector.Sum(sv2 + tv2);
            float sum3 = Vector.Sum(sv3 + tv3);
            float sum4 = Vector.Sum(sv4 + tv4);
            for (; i < q.Length; i++)
            {
                float diff1 = q[i] - d1[i];
                float diff2 = q[i] - d2[i];
                float diff3 = q[i] - d3[i];
                float diff4 = q[i] - d4[i];
                sum1 = float.MultiplyAddEstimate(diff1, diff1, sum1);
                sum2 = float.MultiplyAddEstimate(diff2, diff2, sum2);
                sum3 = float.MultiplyAddEstimate(diff3, diff3, sum3);
                sum4 = float.MultiplyAddEstimate(diff4, diff4, sum4);
            }

            scores[0] = sum1;
            scores[1] = sum2;
            scores[2] = sum3;
            scores[3] = sum4;
        }
    }
}
