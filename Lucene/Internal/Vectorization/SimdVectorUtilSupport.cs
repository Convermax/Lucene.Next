using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Lucene.Util;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// The .NET counterpart of the Panama implementation: float vectors use <see cref="Vector{T}"/>,
/// byte vectors use the scalar code.
/// </summary>
internal sealed class SimdVectorUtilSupport : VectorUtilSupport
{
    private readonly DefaultVectorUtilSupport scalar = new DefaultVectorUtilSupport();

    public float DotProduct(float[] a, float[] b)
    {
        var va = MemoryMarshal.Cast<float, Vector<float>>(a.AsSpan());
        var vb = MemoryMarshal.Cast<float, Vector<float>>(b.AsSpan());
        var acc1 = Vector<float>.Zero;
        var acc2 = Vector<float>.Zero;
        var acc3 = Vector<float>.Zero;
        var acc4 = Vector<float>.Zero;
        int i = 0;
        for (; i + 4 <= va.Length; i += 4)
        {
            acc1 = Vector.MultiplyAddEstimate(va[i], vb[i], acc1);
            acc2 = Vector.MultiplyAddEstimate(va[i + 1], vb[i + 1], acc2);
            acc3 = Vector.MultiplyAddEstimate(va[i + 2], vb[i + 2], acc3);
            acc4 = Vector.MultiplyAddEstimate(va[i + 3], vb[i + 3], acc4);
        }

        for (; i < va.Length; i++)
        {
            acc1 = Vector.MultiplyAddEstimate(va[i], vb[i], acc1);
        }

        float res = Vector.Sum(acc1 + acc2 + (acc3 + acc4));
        for (int j = va.Length * Vector<float>.Count; j < a.Length; j++)
        {
            res += a[j] * b[j];
        }

        return res;
    }

    public float Cosine(float[] a, float[] b)
    {
        var va = MemoryMarshal.Cast<float, Vector<float>>(a.AsSpan());
        var vb = MemoryMarshal.Cast<float, Vector<float>>(b.AsSpan());
        var sum1 = Vector<float>.Zero;
        var sum2 = Vector<float>.Zero;
        var norm1_1 = Vector<float>.Zero;
        var norm1_2 = Vector<float>.Zero;
        var norm2_1 = Vector<float>.Zero;
        var norm2_2 = Vector<float>.Zero;
        int i = 0;
        for (; i + 2 <= va.Length; i += 2)
        {
            var x1 = va[i];
            var y1 = vb[i];
            sum1 = Vector.MultiplyAddEstimate(x1, y1, sum1);
            norm1_1 = Vector.MultiplyAddEstimate(x1, x1, norm1_1);
            norm2_1 = Vector.MultiplyAddEstimate(y1, y1, norm2_1);
            var x2 = va[i + 1];
            var y2 = vb[i + 1];
            sum2 = Vector.MultiplyAddEstimate(x2, y2, sum2);
            norm1_2 = Vector.MultiplyAddEstimate(x2, x2, norm1_2);
            norm2_2 = Vector.MultiplyAddEstimate(y2, y2, norm2_2);
        }

        if (i < va.Length)
        {
            var x = va[i];
            var y = vb[i];
            sum1 = Vector.MultiplyAddEstimate(x, y, sum1);
            norm1_1 = Vector.MultiplyAddEstimate(x, x, norm1_1);
            norm2_1 = Vector.MultiplyAddEstimate(y, y, norm2_1);
        }

        float sum = Vector.Sum(sum1 + sum2);
        float norm1 = Vector.Sum(norm1_1 + norm1_2);
        float norm2 = Vector.Sum(norm2_1 + norm2_2);
        for (int j = va.Length * Vector<float>.Count; j < a.Length; j++)
        {
            sum += a[j] * b[j];
            norm1 += a[j] * a[j];
            norm2 += b[j] * b[j];
        }

        return (float)(sum / Math.Sqrt((double)norm1 * (double)norm2));
    }

    public float SquareDistance(float[] a, float[] b)
    {
        var va = MemoryMarshal.Cast<float, Vector<float>>(a.AsSpan());
        var vb = MemoryMarshal.Cast<float, Vector<float>>(b.AsSpan());
        var acc1 = Vector<float>.Zero;
        var acc2 = Vector<float>.Zero;
        var acc3 = Vector<float>.Zero;
        var acc4 = Vector<float>.Zero;
        int i = 0;
        for (; i + 4 <= va.Length; i += 4)
        {
            var diff1 = va[i] - vb[i];
            acc1 = Vector.MultiplyAddEstimate(diff1, diff1, acc1);
            var diff2 = va[i + 1] - vb[i + 1];
            acc2 = Vector.MultiplyAddEstimate(diff2, diff2, acc2);
            var diff3 = va[i + 2] - vb[i + 2];
            acc3 = Vector.MultiplyAddEstimate(diff3, diff3, acc3);
            var diff4 = va[i + 3] - vb[i + 3];
            acc4 = Vector.MultiplyAddEstimate(diff4, diff4, acc4);
        }

        for (; i < va.Length; i++)
        {
            var diff = va[i] - vb[i];
            acc1 = Vector.MultiplyAddEstimate(diff, diff, acc1);
        }

        float res = Vector.Sum(acc1 + acc2 + (acc3 + acc4));
        for (int j = va.Length * Vector<float>.Count; j < a.Length; j++)
        {
            float diff = a[j] - b[j];
            res += diff * diff;
        }

        return res;
    }

    // float16 (short[]) operations delegate to scalar implementation, as in Java
    public float DotProduct(short[] a, short[] b)
    {
        return scalar.DotProduct(a, b);
    }

    public float Cosine(short[] a, short[] b)
    {
        return scalar.Cosine(a, b);
    }

    public float SquareDistance(short[] a, short[] b)
    {
        return scalar.SquareDistance(a, b);
    }

    public int DotProduct(byte[] a, byte[] b)
    {
        if (a.Length < 16)
        {
            int s = 0;
            for (int k = 0; k < a.Length; k++)
            {
                s += (sbyte)a[k] * (sbyte)b[k];
            }

            return s;
        }

        return DotProductBytesSimd(a, b);
    }

    private static int DotProductBytesSimd(byte[] a, byte[] b)
    {
        int total = 0;
        int i = 0;
        if (AvxVnni.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var mask80 = Vector256.Create((byte)0x80);
            var ones = Vector256<byte>.One;
            var acc = Vector256<int>.Zero;
            var sumB = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var y = vb[i].AsSByte();
                acc = AvxVnni.MultiplyWideningAndAdd(acc, va[i] ^ mask80, y);
                sumB = AvxVnni.MultiplyWideningAndAdd(sumB, ones, y);
            }

            total = Vector256.Sum(acc) - (Vector256.Sum(sumB) << 7);
            i *= Vector256<byte>.Count;
        }
        else if (Avx2.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var acc0 = Vector256<int>.Zero;
            var acc1 = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var x = va[i];
                var y = vb[i];
                acc0 += Avx2.MultiplyAddAdjacent(Avx2.ConvertToVector256Int16(x.GetLower().AsSByte()), Avx2.ConvertToVector256Int16(y.GetLower().AsSByte()));
                acc1 += Avx2.MultiplyAddAdjacent(Avx2.ConvertToVector256Int16(x.GetUpper().AsSByte()), Avx2.ConvertToVector256Int16(y.GetUpper().AsSByte()));
            }

            total = Vector256.Sum(acc0 + acc1);
            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && a.Length - i >= Vector128<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector128<byte>>(a.AsSpan(i));
            var vb = MemoryMarshal.Cast<byte, Vector128<byte>>(b.AsSpan(i));
            var acc = Vector128<int>.Zero;
            for (int k = 0; k < va.Length; k++)
            {
                var (xLo, xHi) = Vector128.Widen(va[k].AsSByte());
                var (yLo, yHi) = Vector128.Widen(vb[k].AsSByte());
                if (Sse2.IsSupported)
                {
                    acc += Sse2.MultiplyAddAdjacent(xLo, yLo);
                    acc += Sse2.MultiplyAddAdjacent(xHi, yHi);
                }
                else
                {
                    var (p0, p1) = Vector128.Widen(xLo * yLo);
                    var (p2, p3) = Vector128.Widen(xHi * yHi);
                    acc += (p0 + p1) + (p2 + p3);
                }
            }

            total += Vector128.Sum(acc);
            i += va.Length * Vector128<byte>.Count;
        }

        for (; i < a.Length; i++)
        {
            total += (sbyte)a[i] * (sbyte)b[i];
        }

        return total;
    }

    public int Uint8DotProduct(byte[] a, byte[] b)
    {
        if (a.Length < 16)
        {
            int s = 0;
            for (int k = 0; k < a.Length; k++)
            {
                s += a[k] * b[k];
            }

            return s;
        }

        return Uint8DotProductSimd(a, b);
    }

    private static int Uint8DotProductSimd(byte[] a, byte[] b)
    {
        int total = 0;
        int i = 0;
        if (AvxVnni.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var mask80 = Vector256.Create((byte)0x80);
            var ones = Vector256<sbyte>.One;
            var acc = Vector256<int>.Zero;
            var sumA = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var x = va[i];
                var y = (vb[i] ^ mask80).AsSByte();
                acc = AvxVnni.MultiplyWideningAndAdd(acc, x, y);
                sumA = AvxVnni.MultiplyWideningAndAdd(sumA, x, ones);
            }

            total = Vector256.Sum(acc) + (Vector256.Sum(sumA) << 7);
            i *= Vector256<byte>.Count;
        }
        else if (Avx2.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var acc0 = Vector256<int>.Zero;
            var acc1 = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var x = va[i];
                var y = vb[i];
                acc0 += Avx2.MultiplyAddAdjacent(Avx2.ConvertToVector256Int16(x.GetLower()), Avx2.ConvertToVector256Int16(y.GetLower()));
                acc1 += Avx2.MultiplyAddAdjacent(Avx2.ConvertToVector256Int16(x.GetUpper()), Avx2.ConvertToVector256Int16(y.GetUpper()));
            }

            total = Vector256.Sum(acc0 + acc1);
            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && a.Length - i >= Vector128<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector128<byte>>(a.AsSpan(i));
            var vb = MemoryMarshal.Cast<byte, Vector128<byte>>(b.AsSpan(i));
            var acc = Vector128<int>.Zero;
            for (int k = 0; k < va.Length; k++)
            {
                var (xLo, xHi) = Vector128.Widen(va[k]);
                var (yLo, yHi) = Vector128.Widen(vb[k]);
                if (Sse2.IsSupported)
                {
                    acc += Sse2.MultiplyAddAdjacent(xLo.AsInt16(), yLo.AsInt16());
                    acc += Sse2.MultiplyAddAdjacent(xHi.AsInt16(), yHi.AsInt16());
                }
                else
                {
                    var (p0, p1) = Vector128.Widen(xLo * yLo);
                    var (p2, p3) = Vector128.Widen(xHi * yHi);
                    acc += ((p0 + p1) + (p2 + p3)).AsInt32();
                }
            }

            total += Vector128.Sum(acc);
            i += va.Length * Vector128<byte>.Count;
        }

        for (; i < a.Length; i++)
        {
            total += a[i] * b[i];
        }

        return total;
    }

    public int Int4DotProduct(byte[] a, byte[] b)
    {
        return scalar.Int4DotProduct(a, b);
    }

    public int Int4DotProductSinglePacked(byte[] unpacked, byte[] packed)
    {
        return scalar.Int4DotProductSinglePacked(unpacked, packed);
    }

    public int Int4DotProductBothPacked(byte[] a, byte[] b)
    {
        return scalar.Int4DotProductBothPacked(a, b);
    }

    public int Int4SquareDistance(byte[] a, byte[] b)
    {
        return scalar.Int4SquareDistance(a, b);
    }

    public int Int4SquareDistanceSinglePacked(byte[] unpacked, byte[] packed)
    {
        return scalar.Int4SquareDistanceSinglePacked(unpacked, packed);
    }

    public int Int4SquareDistanceBothPacked(byte[] a, byte[] b)
    {
        return scalar.Int4SquareDistanceBothPacked(a, b);
    }

    public int Uint8SquareDistance(byte[] a, byte[] b)
    {
        if (a.Length < 16)
        {
            int s = 0;
            for (int k = 0; k < a.Length; k++)
            {
                int diff = a[k] - b[k];
                s += diff * diff;
            }

            return s;
        }

        return Uint8SquareDistanceSimd(a, b);
    }

    private static int Uint8SquareDistanceSimd(byte[] a, byte[] b)
    {
        int total = 0;
        int i = 0;
        if (AvxVnni.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var mask80 = Vector256.Create((byte)0x80);
            var ones = Vector256<sbyte>.One;
            var acc = Vector256<int>.Zero;
            var sumD = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var x = va[i];
                var y = vb[i];
                var d = Avx2.Max(x, y) - Avx2.Min(x, y);
                acc = AvxVnni.MultiplyWideningAndAdd(acc, d, (d ^ mask80).AsSByte());
                sumD = AvxVnni.MultiplyWideningAndAdd(sumD, d, ones);
            }

            total = Vector256.Sum(acc) + (Vector256.Sum(sumD) << 7);
            i *= Vector256<byte>.Count;
        }
        else if (Avx2.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var acc0 = Vector256<int>.Zero;
            var acc1 = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var x = va[i];
                var y = vb[i];
                var dLo = Avx2.ConvertToVector256Int16(x.GetLower()) - Avx2.ConvertToVector256Int16(y.GetLower());
                var dHi = Avx2.ConvertToVector256Int16(x.GetUpper()) - Avx2.ConvertToVector256Int16(y.GetUpper());
                acc0 += Avx2.MultiplyAddAdjacent(dLo, dLo);
                acc1 += Avx2.MultiplyAddAdjacent(dHi, dHi);
            }

            total = Vector256.Sum(acc0 + acc1);
            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && a.Length - i >= Vector128<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector128<byte>>(a.AsSpan(i));
            var vb = MemoryMarshal.Cast<byte, Vector128<byte>>(b.AsSpan(i));
            var acc = Vector128<int>.Zero;
            for (int k = 0; k < va.Length; k++)
            {
                var (xLo, xHi) = Vector128.Widen(va[k]);
                var (yLo, yHi) = Vector128.Widen(vb[k]);
                var dLo = (xLo - yLo).AsInt16();
                var dHi = (xHi - yHi).AsInt16();
                if (Sse2.IsSupported)
                {
                    acc += Sse2.MultiplyAddAdjacent(dLo, dLo);
                    acc += Sse2.MultiplyAddAdjacent(dHi, dHi);
                }
                else
                {
                    var (p0, p1) = Vector128.Widen((dLo * dLo).AsUInt16());
                    var (p2, p3) = Vector128.Widen((dHi * dHi).AsUInt16());
                    acc += ((p0 + p1) + (p2 + p3)).AsInt32();
                }
            }

            total += Vector128.Sum(acc);
            i += va.Length * Vector128<byte>.Count;
        }

        for (; i < a.Length; i++)
        {
            int diff = a[i] - b[i];
            total += diff * diff;
        }

        return total;
    }

    public int FindNextGEQ(int[] buffer, int target, int from, int to)
    {
        // This effectively implements the V1 intersection algorithm from
        // D. Lemire, L. Boytsov, N. Kurz SIMD Compression and the Intersection of Sorted Integers
        // with T = Vector<int>.Count, ie. T=8 with AVX2
        // https://arxiv.org/pdf/1401.6399
        for (; from + Vector<int>.Count < to; from += Vector<int>.Count + 1)
        {
            if (buffer[from + Vector<int>.Count] >= target)
            {
                // each lane that is less counts as -1
                return from - Vector.Sum(Vector.LessThan(new Vector<int>(buffer, from), new Vector<int>(target)));
            }
        }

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
        return scalar.Int4BitDotProduct(int4Quantized, binaryQuantized);
    }

    public long Int4DibitDotProduct(byte[] int4Quantized, byte[] dibitQuantized)
    {
        return scalar.Int4DibitDotProduct(int4Quantized, dibitQuantized);
    }

    public float MinMaxScalarQuantize(float[] vector, byte[] dest, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        return scalar.MinMaxScalarQuantize(vector, dest, scale, alpha, minQuantile, maxQuantile);
    }

    public float RecalculateScalarQuantizationOffset(byte[] vector, float oldAlpha, float oldMinQuantile, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        return scalar.RecalculateScalarQuantizationOffset(vector, oldAlpha, oldMinQuantile, scale, alpha, minQuantile, maxQuantile);
    }

    public int FilterByScore(int[] docBuffer, double[] scoreBuffer, double minScoreInclusive, int upTo)
    {
        return scalar.FilterByScore(docBuffer, scoreBuffer, minScoreInclusive, upTo);
    }

    // not the scalar code: its dot product rounds differently, so that a vector at the edge of the
    // tolerance would be left alone here and still fail VectorUtil.isUnitVector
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

        if (VectorUtil.IsUnitVector(squaredNorm))
        {
            return v;
        }

        float invNorm = 1.0F / (float)Math.Sqrt(squaredNorm);
        var vectors = MemoryMarshal.Cast<float, Vector<float>>(v.AsSpan());
        for (int i = 0; i < vectors.Length; i++)
        {
            vectors[i] *= invNorm;
        }

        for (int i = vectors.Length * Vector<float>.Count; i < v.Length; i++)
        {
            v[i] *= invNorm;
        }

        return v;
    }

    public void Expand8(int[] arr)
    {
        // BLOCK_SIZE is 256
        var parts1 = MemoryMarshal.Cast<int, Vector<uint>>(arr.AsSpan(0, 64));
        var parts2 = MemoryMarshal.Cast<int, Vector<uint>>(arr.AsSpan(64, 64))[..parts1.Length];
        var parts3 = MemoryMarshal.Cast<int, Vector<uint>>(arr.AsSpan(128, 64))[..parts1.Length];
        var parts4 = MemoryMarshal.Cast<int, Vector<uint>>(arr.AsSpan(192, 64))[..parts1.Length];
        var mask = new Vector<uint>(0xFF);
        for (int i = 0; i < parts1.Length; i++)
        {
            Vector<uint> v = parts1[i];
            parts1[i] = v >>> 24;
            parts2[i] = (v >>> 16) & mask;
            parts3[i] = (v >>> 8) & mask;
            parts4[i] = v & mask;
        }
    }

    public float Cosine(byte[] a, byte[] b)
    {
        if (a.Length < 16)
        {
            int s = 0;
            int n1 = 0;
            int n2 = 0;
            for (int k = 0; k < a.Length; k++)
            {
                sbyte e1 = (sbyte)a[k];
                sbyte e2 = (sbyte)b[k];
                s += e1 * e2;
                n1 += e1 * e1;
                n2 += e2 * e2;
            }

            return (float)(s / Math.Sqrt((double)n1 * (double)n2));
        }

        return CosineBytesSimd(a, b);
    }

    private static float CosineBytesSimd(byte[] a, byte[] b)
    {
        int sum = 0;
        int norm1 = 0;
        int norm2 = 0;
        int i = 0;
        if (AvxVnni.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var mask80 = Vector256.Create((byte)0x80);
            var ones = Vector256<byte>.One;
            var sAcc = Vector256<int>.Zero;
            var n1Acc = Vector256<int>.Zero;
            var n2Acc = Vector256<int>.Zero;
            var sumAAcc = Vector256<int>.Zero;
            var sumBAcc = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var ua = va[i] ^ mask80;
                var ub = vb[i] ^ mask80;
                var sa = va[i].AsSByte();
                var sb = vb[i].AsSByte();
                sAcc = AvxVnni.MultiplyWideningAndAdd(sAcc, ua, sb);
                n1Acc = AvxVnni.MultiplyWideningAndAdd(n1Acc, ua, sa);
                n2Acc = AvxVnni.MultiplyWideningAndAdd(n2Acc, ub, sb);
                sumAAcc = AvxVnni.MultiplyWideningAndAdd(sumAAcc, ones, sa);
                sumBAcc = AvxVnni.MultiplyWideningAndAdd(sumBAcc, ones, sb);
            }

            int sumA = Vector256.Sum(sumAAcc) << 7;
            int sumB = Vector256.Sum(sumBAcc) << 7;
            sum = Vector256.Sum(sAcc) - sumB;
            norm1 = Vector256.Sum(n1Acc) - sumA;
            norm2 = Vector256.Sum(n2Acc) - sumB;
            i *= Vector256<byte>.Count;
        }
        else if (Avx2.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var sAcc = Vector256<int>.Zero;
            var n1Acc = Vector256<int>.Zero;
            var n2Acc = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var x = va[i];
                var y = vb[i];
                var xLo = Avx2.ConvertToVector256Int16(x.GetLower().AsSByte());
                var yLo = Avx2.ConvertToVector256Int16(y.GetLower().AsSByte());
                sAcc += Avx2.MultiplyAddAdjacent(xLo, yLo);
                n1Acc += Avx2.MultiplyAddAdjacent(xLo, xLo);
                n2Acc += Avx2.MultiplyAddAdjacent(yLo, yLo);
                var xHi = Avx2.ConvertToVector256Int16(x.GetUpper().AsSByte());
                var yHi = Avx2.ConvertToVector256Int16(y.GetUpper().AsSByte());
                sAcc += Avx2.MultiplyAddAdjacent(xHi, yHi);
                n1Acc += Avx2.MultiplyAddAdjacent(xHi, xHi);
                n2Acc += Avx2.MultiplyAddAdjacent(yHi, yHi);
            }

            sum = Vector256.Sum(sAcc);
            norm1 = Vector256.Sum(n1Acc);
            norm2 = Vector256.Sum(n2Acc);
            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && a.Length - i >= Vector128<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector128<byte>>(a.AsSpan(i));
            var vb = MemoryMarshal.Cast<byte, Vector128<byte>>(b.AsSpan(i));
            var sAcc = Vector128<int>.Zero;
            var n1Acc = Vector128<int>.Zero;
            var n2Acc = Vector128<int>.Zero;
            for (int k = 0; k < va.Length; k++)
            {
                var (xLo, xHi) = Vector128.Widen(va[k].AsSByte());
                var (yLo, yHi) = Vector128.Widen(vb[k].AsSByte());
                if (Sse2.IsSupported)
                {
                    sAcc += Sse2.MultiplyAddAdjacent(xLo, yLo) + Sse2.MultiplyAddAdjacent(xHi, yHi);
                    n1Acc += Sse2.MultiplyAddAdjacent(xLo, xLo) + Sse2.MultiplyAddAdjacent(xHi, xHi);
                    n2Acc += Sse2.MultiplyAddAdjacent(yLo, yLo) + Sse2.MultiplyAddAdjacent(yHi, yHi);
                }
                else
                {
                    var (s0, s1) = Vector128.Widen(xLo * yLo);
                    var (s2, s3) = Vector128.Widen(xHi * yHi);
                    sAcc += (s0 + s1) + (s2 + s3);
                    var (a0, a1) = Vector128.Widen(xLo * xLo);
                    var (a2, a3) = Vector128.Widen(xHi * xHi);
                    n1Acc += (a0 + a1) + (a2 + a3);
                    var (b0, b1) = Vector128.Widen(yLo * yLo);
                    var (b2, b3) = Vector128.Widen(yHi * yHi);
                    n2Acc += (b0 + b1) + (b2 + b3);
                }
            }

            sum += Vector128.Sum(sAcc);
            norm1 += Vector128.Sum(n1Acc);
            norm2 += Vector128.Sum(n2Acc);
            i += va.Length * Vector128<byte>.Count;
        }

        for (; i < a.Length; i++)
        {
            sbyte elem1 = (sbyte)a[i];
            sbyte elem2 = (sbyte)b[i];
            sum += elem1 * elem2;
            norm1 += elem1 * elem1;
            norm2 += elem2 * elem2;
        }

        return (float)(sum / Math.Sqrt((double)norm1 * (double)norm2));
    }

    public int SquareDistance(byte[] a, byte[] b)
    {
        if (a.Length < 16)
        {
            int s = 0;
            for (int k = 0; k < a.Length; k++)
            {
                int diff = (sbyte)a[k] - (sbyte)b[k];
                s += diff * diff;
            }

            return s;
        }

        return SquareDistanceBytesSimd(a, b);
    }

    private static int SquareDistanceBytesSimd(byte[] a, byte[] b)
    {
        int total = 0;
        int i = 0;
        if (AvxVnni.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var mask80 = Vector256.Create((byte)0x80);
            var ones = Vector256<sbyte>.One;
            var acc = Vector256<int>.Zero;
            var sumD = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var x = va[i].AsSByte();
                var y = vb[i].AsSByte();
                var d = (Avx2.Max(x, y) - Avx2.Min(x, y)).AsByte();
                acc = AvxVnni.MultiplyWideningAndAdd(acc, d, (d ^ mask80).AsSByte());
                sumD = AvxVnni.MultiplyWideningAndAdd(sumD, d, ones);
            }

            total = Vector256.Sum(acc) + (Vector256.Sum(sumD) << 7);
            i *= Vector256<byte>.Count;
        }
        else if (Avx2.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var acc0 = Vector256<int>.Zero;
            var acc1 = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var x = va[i];
                var y = vb[i];
                var dLo = Avx2.ConvertToVector256Int16(x.GetLower().AsSByte()) - Avx2.ConvertToVector256Int16(y.GetLower().AsSByte());
                var dHi = Avx2.ConvertToVector256Int16(x.GetUpper().AsSByte()) - Avx2.ConvertToVector256Int16(y.GetUpper().AsSByte());
                acc0 += Avx2.MultiplyAddAdjacent(dLo, dLo);
                acc1 += Avx2.MultiplyAddAdjacent(dHi, dHi);
            }

            total = Vector256.Sum(acc0 + acc1);
            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && a.Length - i >= Vector128<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector128<byte>>(a.AsSpan(i));
            var vb = MemoryMarshal.Cast<byte, Vector128<byte>>(b.AsSpan(i));
            var acc = Vector128<int>.Zero;
            for (int k = 0; k < va.Length; k++)
            {
                var (xLo, xHi) = Vector128.Widen(va[k].AsSByte());
                var (yLo, yHi) = Vector128.Widen(vb[k].AsSByte());
                var dLo = xLo - yLo;
                var dHi = xHi - yHi;
                if (Sse2.IsSupported)
                {
                    acc += Sse2.MultiplyAddAdjacent(dLo, dLo);
                    acc += Sse2.MultiplyAddAdjacent(dHi, dHi);
                }
                else
                {
                    var (p0, p1) = Vector128.Widen((dLo * dLo).AsUInt16());
                    var (p2, p3) = Vector128.Widen((dHi * dHi).AsUInt16());
                    acc += ((p0 + p1) + (p2 + p3)).AsInt32();
                }
            }

            total += Vector128.Sum(acc);
            i += va.Length * Vector128<byte>.Count;
        }

        for (; i < a.Length; i++)
        {
            int diff = (sbyte)a[i] - (sbyte)b[i];
            total += diff * diff;
        }

        return total;
    }

    public void Int4Unpack(byte[] packed, byte[] unpacked)
    {
        scalar.Int4Unpack(packed, unpacked);
    }
}
