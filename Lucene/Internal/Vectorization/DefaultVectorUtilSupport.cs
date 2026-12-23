using static Lucene.Util.VectorUtil;
using Lucene.Util;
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
internal sealed class DefaultVectorUtilSupport : VectorUtilSupport
{
    internal DefaultVectorUtilSupport()
    {
    }

    // the way FMA should work! if available use it, otherwise fall back to mul/add
    [SuppressForbidden(reason: "Uses FMA only where fast and carefully contained")]
    private static float Fma(float a, float b, float c)
    {
        if (Constants.HAS_FAST_SCALAR_FMA)
        {
            return MathF.FusedMultiplyAdd(a, b, c);
            //return Math.Fma(a, b, c);
        }
        else
        {
            return a * b + c;
        }
    }

    public float DotProduct(float[] a, float[] b)
    {
        float res = 0F;
        int i = 0;
        // if the array is big, unroll it
        if (a.Length > 32)
        {
            float acc1 = 0;
            float acc2 = 0;
            float acc3 = 0;
            float acc4 = 0;
            int upperBound = a.Length & ~(4 - 1);
            for (; i < upperBound; i += 4)
            {
                acc1 = Fma(a[i], b[i], acc1);
                acc2 = Fma(a[i + 1], b[i + 1], acc2);
                acc3 = Fma(a[i + 2], b[i + 2], acc3);
                acc4 = Fma(a[i + 3], b[i + 3], acc4);
            }

            res += acc1 + acc2 + acc3 + acc4;
        }

        for (; i < a.Length; i++)
        {
            res = Fma(a[i], b[i], res);
        }

        return res;
    }

    public float DotProduct(short[] a, short[] b)
    {
        if (Asserts.Enabled && !(a.Length == b.Length))
            throw new InvalidOperationException("Vector lengths must match");

        float sum = 0F;
        for (int i = 0; i < a.Length; i++)
        {
            sum = FloatUtils.Float16ToFloat(a[i]) * FloatUtils.Float16ToFloat(b[i]) + sum;
        }

        return sum;
    }

    public float Cosine(float[] a, float[] b)
    {
        float sum = 0.0F;
        float norm1 = 0.0F;
        float norm2 = 0.0F;
        int i = 0;
        // if the array is big, unroll it
        if (a.Length > 32)
        {
            float sum1 = 0;
            float sum2 = 0;
            float norm1_1 = 0;
            float norm1_2 = 0;
            float norm2_1 = 0;
            float norm2_2 = 0;
            int upperBound = a.Length & ~(2 - 1);
            for (; i < upperBound; i += 2)
            {
                // one
                sum1 = Fma(a[i], b[i], sum1);
                norm1_1 = Fma(a[i], a[i], norm1_1);
                norm2_1 = Fma(b[i], b[i], norm2_1);
                // two
                sum2 = Fma(a[i + 1], b[i + 1], sum2);
                norm1_2 = Fma(a[i + 1], a[i + 1], norm1_2);
                norm2_2 = Fma(b[i + 1], b[i + 1], norm2_2);
            }

            sum += sum1 + sum2;
            norm1 += norm1_1 + norm1_2;
            norm2 += norm2_1 + norm2_2;
        }

        for (; i < a.Length; i++)
        {
            sum = Fma(a[i], b[i], sum);
            norm1 = Fma(a[i], a[i], norm1);
            norm2 = Fma(b[i], b[i], norm2);
        }

        return (float)((sum / Math.Sqrt((double)(norm1) * (double)(norm2))));
    }

    public float Cosine(short[] a, short[] b)
    {
        float sum = 0.0F;
        float norm1 = 0.0F;
        float norm2 = 0.0F;

        for (int i = 0; i < a.Length; i++)
        {
            float f1 = FloatUtils.Float16ToFloat(a[i]);
            float f2 = FloatUtils.Float16ToFloat(b[i]);
            sum = Fma(f1, f2, sum);
            norm1 = Fma(f1, f1, norm1);
            norm2 = Fma(f2, f2, norm2);
        }

        return (float)(sum / Math.Sqrt((double)norm1 * (double)norm2));
    }

    public float SquareDistance(float[] a, float[] b)
    {
        float res = 0;
        int i = 0;
        // if the array is big, unroll it
        if (a.Length > 32)
        {
            float acc1 = 0;
            float acc2 = 0;
            float acc3 = 0;
            float acc4 = 0;
            int upperBound = a.Length & ~(4 - 1);
            for (; i < upperBound; i += 4)
            {
                // one
                float diff1 = a[i] - b[i];
                acc1 = Fma(diff1, diff1, acc1);
                // two
                float diff2 = a[i + 1] - b[i + 1];
                acc2 = Fma(diff2, diff2, acc2);
                // three
                float diff3 = a[i + 2] - b[i + 2];
                acc3 = Fma(diff3, diff3, acc3);
                // four
                float diff4 = a[i + 3] - b[i + 3];
                acc4 = Fma(diff4, diff4, acc4);
            }

            res += acc1 + acc2 + acc3 + acc4;
        }

        for (; i < a.Length; i++)
        {
            float diff = a[i] - b[i];
            res = Fma(diff, diff, res);
        }

        return res;
    }

    public float SquareDistance(short[] a, short[] b)
    {
        float res = 0F; // Accumulate in float32 for precision
        for (int i = 0; i < a.Length; i++)
        {
            float diff = FloatUtils.Float16ToFloat(a[i]) - FloatUtils.Float16ToFloat(b[i]);
            res += diff * diff;
        }

        return res;
    }

    public int DotProduct(byte[] a, byte[] b)
    {
        int total = 0;
        for (int i = 0; i < a.Length; i++)
        {
            total += (sbyte)a[i] * (sbyte)b[i];
        }

        return total;
    }

    public int Uint8DotProduct(byte[] a, byte[] b)
    {
        int total = 0;
        for (int i = 0; i < a.Length; i++)
        {
            total +=(int)( (uint)(a[i]) * (uint)(b[i]));
        }

        return total;
    }

    public int Int4DotProduct(byte[] a, byte[] b)
    {
        return DotProduct(a, b);
    }

    public int Int4DotProductSinglePacked(byte[] unpacked, byte[] packed)
    {
        int total = 0;
        for (int i = 0; i < packed.Length; i++)
        {
            byte packedByte = packed[i];
            byte unpacked1 = unpacked[i];
            byte unpacked2 = unpacked[i + packed.Length];
            total += (packedByte & 0x0F) * unpacked2;
            total += ((packedByte & 0xFF) >> 4) * unpacked1;
        }

        return total;
    }

    public void Int4Unpack(byte[] packed, byte[] unpacked)
    {
        for (int i = 0; i < packed.Length; i++)
        {
            unpacked[i] = (byte)((packed[i] >> 4) & 0x0F);
            unpacked[packed.Length + i] = (byte)(packed[i] & 0x0F);
        }
    }

    public int Int4DotProductBothPacked(byte[] a, byte[] b)
    {
        int total = 0;
        for (int i = 0; i < a.Length; i++)
        {
            byte aByte = a[i];
            byte bByte = b[i];
            total += (aByte & 0x0F) * (bByte & 0x0F);
            total += ((aByte & 0xFF) >> 4) * ((bByte & 0xFF) >> 4);
        }

        return total;
    }

    public float Cosine(byte[] a, byte[] b)
    {
        // Note: this will not overflow if dim < 2^18, since max(byte * byte) = 2^14.
        int sum = 0;
        int norm1 = 0;
        int norm2 = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sbyte elem1 = (sbyte)a[i];
            sbyte elem2 = (sbyte)b[i];
            sum += elem1 * elem2;
            norm1 += elem1 * elem1;
            norm2 += elem2 * elem2;
        }

        return (float)((sum / Math.Sqrt((double)(norm1) * (double)(norm2))));
    }

    public int SquareDistance(byte[] a, byte[] b)
    {
        // Note: this will not overflow if dim < 2^18, since max(byte * byte) = 2^14.
        int squareSum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            int diff = (sbyte)a[i] - (sbyte)b[i];
            squareSum += diff * diff;
        }

        return squareSum;
    }

    public int Int4SquareDistance(byte[] a, byte[] b)
    {
        return SquareDistance(a, b);
    }

    public int Int4SquareDistanceSinglePacked(byte[] unpacked, byte[] packed)
    {
        int total = 0;
        for (int i = 0; i < packed.Length; i++)
        {
            byte packedByte = packed[i];
            byte unpacked1 = unpacked[i];
            byte unpacked2 = unpacked[i + packed.Length];
            int diff1 = (packedByte & 0x0F) - unpacked2;
            int diff2 = ((packedByte & 0xFF) >> 4) - unpacked1;
            total += diff1 * diff1 + diff2 * diff2;
        }

        return total;
    }

    public int Int4SquareDistanceBothPacked(byte[] a, byte[] b)
    {
        int total = 0;
        for (int i = 0; i < a.Length; i++)
        {
            byte aByte = a[i];
            byte bByte = b[i];
            int diff1 = (aByte & 0x0F) - (bByte & 0x0F);
            int diff2 = ((aByte & 0xFF) >> 4) - ((bByte & 0xFF) >> 4);
            total += diff1 * diff1 + diff2 * diff2;
        }

        return total;
    }

    public int Uint8SquareDistance(byte[] a, byte[] b)
    {
        // Note: this will not overflow if dim < 2^16, since max(ubyte * ubyte) = 2^16.
        int squareSum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            int diff = ((int)((uint)(a[i]) - (uint)(b[i])));
            squareSum += diff * diff;
        }

        return squareSum;
    }

    public int FindNextGEQ(int[] buffer, int target, int from, int to)
    {
        for (int i = from; i < to; ++i)
        {
            if (buffer[i] >= target)
            {
                return i;
            }
        }

        return to;
    }

    public long Int4BitDotProduct(byte[] int4Quantized, byte[] binaryQuantized)
    {
        return Int4BitDotProductImpl(int4Quantized, binaryQuantized);
    }

    public static long Int4BitDotProductImpl(byte[] q, byte[] d)
    {
        if (Asserts.Enabled && !(q.Length == d.Length * 4))
            throw new InvalidOperationException("q.length==d.length*4");
        return Int4BitDotProductImpl(q, d, 0, d.Length);
    }

    public long Int4DibitDotProduct(byte[] int4Quantized, byte[] dibitQuantized)
    {
        return Int4DibitDotProductImpl(int4Quantized, dibitQuantized);
    }

    /// <summary>
    /// Computes the dot product between a transposed 4-bit query vector and a transposed 2-bit
    /// document vector. The dibit vector has 2 stripes (lower bits first, then upper bits), so the
    /// scoring is two passes of int4-bit dot product with results shifted appropriately.
    /// </summary>
    /// <param name = "q">transposed 4-bit query vector (4 stripes, each of size q.length/4)</param>
    /// <param name = "d">transposed 2-bit document vector (2 stripes, each of size d.length/2)</param>
    /// <returns>the dot product</returns>
    public static long Int4DibitDotProductImpl(byte[] q, byte[] d)
    {
        if (Asserts.Enabled && !(q.Length == d.Length * 2))
            throw new InvalidOperationException("q.length==d.length*2");
        int stripeSize = d.Length / 2;
        long ret0 = Int4BitDotProductImpl(q, d, 0, stripeSize);
        long ret1 = Int4BitDotProductImpl(q, d, stripeSize, stripeSize);
        return ret0 + (ret1 << 1);
    }

    /// <summary>
    /// Helper method to compute int4-bit dot product with a specific stripe of the document vector.
    /// </summary>
    /// <param name = "q">transposed 4-bit query vector (4 stripes)</param>
    /// <param name = "d">transposed document vector</param>
    /// <param name = "dOffset">offset into d for the stripe to use</param>
    /// <param name = "stripeSize">size of each stripe</param>
    /// <returns>the dot product for this stripe</returns>
    private static long Int4BitDotProductImpl(byte[] q, byte[] d, int dOffset, int stripeSize)
    {
        long ret = 0;
        for (int i = 0; i < 4; i++)
        {
            int r = 0;
            long subRet = 0;
            for (int upperBound = stripeSize & -sizeof(int); r < upperBound; r += sizeof(int))
            {
                subRet += Integer.BitCount((int)(BitUtil.VH_NATIVE_INT.Get(q, i * stripeSize + r)) & (int)(BitUtil.VH_NATIVE_INT.Get(d, dOffset + r)));
            }

            for (; r < stripeSize; r++)
            {
                subRet += Integer.BitCount((q[i * stripeSize + r] & d[dOffset + r]) & 0xFF);
            }

            ret += subRet << i;
        }

        return ret;
    }

    public float MinMaxScalarQuantize(float[] vector, byte[] dest, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        return new ScalarQuantizer(alpha, scale, minQuantile, maxQuantile).Quantize(vector, dest, 0);
    }

    public float RecalculateScalarQuantizationOffset(byte[] vector, float oldAlpha, float oldMinQuantile, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        return new ScalarQuantizer(alpha, scale, minQuantile, maxQuantile).RecalculateOffset(vector, 0, oldAlpha, oldMinQuantile);
    }

    internal class ScalarQuantizer
    {
        private readonly float alpha;
        private readonly float scale;
        private readonly float minQuantile, maxQuantile;
        internal ScalarQuantizer(float alpha, float scale, float minQuantile, float maxQuantile)
        {
            this.alpha = alpha;
            this.scale = scale;
            this.minQuantile = minQuantile;
            this.maxQuantile = maxQuantile;
        }

        internal virtual float Quantize(float[] vector, byte[] dest, int start)
        {
            if (Asserts.Enabled && !(vector.Length == dest.Length))
                throw new InvalidOperationException("vector.length==dest.length");
            float correction = 0;
            for (int i = start; i < vector.Length; i++)
            {
                correction += QuantizeFloat(vector[i], dest, i);
            }

            return correction;
        }

        internal virtual float RecalculateOffset(byte[] vector, int start, float oldAlpha, float oldMinQuantile)
        {
            float correction = 0;
            for (int i = start; i < vector.Length; i++)
            {
                // undo the old quantization
                float v = (oldAlpha * (uint)(vector[i])) + oldMinQuantile;
                correction += QuantizeFloat(v, null, 0);
            }

            return correction;
        }

        private float QuantizeFloat(float v, byte[] dest, int destIndex)
        {
            if (Asserts.Enabled && !(dest == null || destIndex < dest.Length))
                throw new InvalidOperationException("dest==null||destIndex<dest.length");
            // Make sure the value is within the quantile range, cutting off the tails
            // see first parenthesis in equation: byte = (float - minQuantile) * 127/(maxQuantile -
            // minQuantile)
            float dx = v - minQuantile;
            float dxc = Math.Max(minQuantile, Math.Min(maxQuantile, v)) - minQuantile;
            // Scale the value to the range [0, 127], this is our quantized value
            // scale = 127/(maxQuantile - minQuantile)
            int roundedDxs =(int) MathUtils.Round(scale * dxc);
            // We multiply by `alpha` here to get the quantized value back into the original range
            // to aid in calculating the corrective offset
            float dxq = roundedDxs * alpha;
            if (dest != null)
            {
                dest[destIndex] = (byte)(roundedDxs);
            }

            // Calculate the corrective offset that needs to be applied to the score
            // in addition to the `byte * minQuantile * alpha` term in the equation
            // we add the `(dx - dxq) * dxq` term to account for the fact that the quantized value
            // will be rounded to the nearest whole number and lose some accuracy
            // Additionally, we account for the global correction of `minQuantile^2` in the equation
            return minQuantile * (v - minQuantile / 2.0F) + (dx - dxq) * dxq;
        }
    }

    public int FilterByScore(int[] docBuffer, double[] scoreBuffer, double minScoreInclusive, int upTo)
    {
        int newSize = 0;
        for (int i = 0; i < upTo; ++i)
        {
            int doc = docBuffer[i];
            double score = scoreBuffer[i];
            docBuffer[newSize] = doc;
            scoreBuffer[newSize] = score;
            if (score >= minScoreInclusive)
            {
                newSize++;
            }
        }

        return newSize;
    }

    public float[] L2normalize(float[] v, bool throwOnZero)
    {
        double squaredNorm = this.DotProduct(v, v);
        if (squaredNorm == 0)
        {
            if (throwOnZero)
            {
                throw new ArgumentException("Cannot normalize a zero-length vector");
            }
            else
            {
                return v;
            }
        }

        if (IsUnitVector(squaredNorm))
        {
            return v;
        }

        int dim = v.Length;
        double l2norm = Math.Sqrt(squaredNorm);
        for (int i = 0; i < dim; i++)
        {
            v[i] /= (float)(l2norm);
        }

        return v;
    }

    public void Expand8(int[] arr)
    {
        // BLOCK_SIZE is 256
        for (int i = 0; i < 64; ++i)
        {
            int l = arr[i];
            arr[i] = (l >>> 24) & 0xFF;
            arr[64 + i] = (l >>> 16) & 0xFF;
            arr[128 + i] = (l >>> 8) & 0xFF;
            arr[192 + i] = l & 0xFF;
        }
    }
}