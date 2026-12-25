using System.Runtime.Intrinsics.Arm;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Lucene.Util;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// The .NET counterpart of the Panama implementation: float vectors use <see cref="Vector{T}"/>,
/// byte vectors use the scalar code.
/// </summary>
internal sealed class SimdVectorUtilSupport : IVectorUtilSupport
{
    private readonly DefaultVectorUtilSupport scalar = new DefaultVectorUtilSupport();

    public float DotProduct(float[] a, float[] b)
    {
        return DotProduct(a.AsSpan(), b.AsSpan());
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static float DotProduct(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        var va = MemoryMarshal.Cast<float, Vector<float>>(a);
        var vb = MemoryMarshal.Cast<float, Vector<float>>(b);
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
        return Cosine(a.AsSpan(), b.AsSpan());
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static float Cosine(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        var va = MemoryMarshal.Cast<float, Vector<float>>(a);
        var vb = MemoryMarshal.Cast<float, Vector<float>>(b);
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
        return SquareDistance(a.AsSpan(), b.AsSpan());
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static float SquareDistance(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        var va = MemoryMarshal.Cast<float, Vector<float>>(a);
        var vb = MemoryMarshal.Cast<float, Vector<float>>(b);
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
        if (a.Length < 16)
        {
            int s = 0;
            for (int k = 0; k < a.Length; k++)
            {
                s += (sbyte)a[k] * (sbyte)b[k];
            }

            return s;
        }

        return Int4DotProductSimd(a, b);
    }

    private static int Int4DotProductSimd(byte[] a, byte[] b)
    {
        int total = 0;
        int i = 0;
        if (AvxVnni.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var acc = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                acc = AvxVnni.MultiplyWideningAndAdd(acc, va[i], vb[i].AsSByte());
            }

            total = Vector256.Sum(acc);
            i *= Vector256<byte>.Count;
        }
        else if (Avx2.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var ones = Vector256<short>.One;
            var acc32 = Vector256<int>.Zero;
            while (i < va.Length)
            {
                int end = Math.Min(i + 64, va.Length);
                var acc16 = Vector256<short>.Zero;
                for (; i < end; i++)
                {
                    acc16 += Avx2.MultiplyAddAdjacent(va[i], vb[i].AsSByte());
                }

                acc32 += Avx2.MultiplyAddAdjacent(acc16, ones);
            }

            total = Vector256.Sum(acc32);
            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && a.Length - i >= Vector128<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector128<byte>>(a.AsSpan(i));
            var vb = MemoryMarshal.Cast<byte, Vector128<byte>>(b.AsSpan(i));
            int k = 0;
            if (Ssse3.IsSupported)
            {
                var ones = Vector128<short>.One;
                var acc32 = Vector128<int>.Zero;
                while (k < va.Length)
                {
                    int end = Math.Min(k + 64, va.Length);
                    var acc16 = Vector128<short>.Zero;
                    for (; k < end; k++)
                    {
                        acc16 += Ssse3.MultiplyAddAdjacent(va[k], vb[k].AsSByte());
                    }

                    acc32 += Sse2.MultiplyAddAdjacent(acc16, ones);
                }

                total += Vector128.Sum(acc32);
            }
            else
            {
                var acc32 = Vector128<uint>.Zero;
                while (k < va.Length)
                {
                    int end = Math.Min(k + 128, va.Length);
                    var acc16 = Vector128<ushort>.Zero;
                    for (; k < end; k++)
                    {
                        var (lo, hi) = Vector128.Widen(va[k] * vb[k]);
                        acc16 += lo + hi;
                    }

                    var (wLo, wHi) = Vector128.Widen(acc16);
                    acc32 += wLo + wHi;
                }

                total += (int)Vector128.Sum(acc32);
            }

            i += va.Length * Vector128<byte>.Count;
        }

        for (; i < a.Length; i++)
        {
            total += (sbyte)a[i] * (sbyte)b[i];
        }

        return total;
    }

    public int Int4DotProductSinglePacked(byte[] unpacked, byte[] packed)
    {
        if (packed.Length < 16)
        {
            int s = 0;
            for (int k = 0; k < packed.Length; k++)
            {
                byte p = packed[k];
                s += (p & 0x0F) * unpacked[k + packed.Length];
                s += (p >> 4) * unpacked[k];
            }

            return s;
        }

        return Int4DotProductSinglePackedSimd(unpacked, packed);
    }

    private static int Int4DotProductSinglePackedSimd(byte[] unpacked, byte[] packed)
    {
        int len = packed.Length;
        var uHiSpan = unpacked.AsSpan(0, len);
        var uLoSpan = unpacked.AsSpan(len, len);
        var pSpan = packed.AsSpan();
        int total = 0;
        int i = 0;
        if (AvxVnni.IsSupported && len >= Vector256<byte>.Count)
        {
            var vp = MemoryMarshal.Cast<byte, Vector256<byte>>(pSpan);
            var vuHi = MemoryMarshal.Cast<byte, Vector256<byte>>(uHiSpan);
            var vuLo = MemoryMarshal.Cast<byte, Vector256<byte>>(uLoSpan);
            var mask0F = Vector256.Create((byte)0x0F);
            var acc = Vector256<int>.Zero;
            for (; i < vp.Length; i++)
            {
                var p = vp[i];
                var pLo = p & mask0F;
                var pHi = (p.AsUInt16() >>> 4).AsByte() & mask0F;
                acc = AvxVnni.MultiplyWideningAndAdd(acc, vuHi[i], pHi.AsSByte());
                acc = AvxVnni.MultiplyWideningAndAdd(acc, vuLo[i], pLo.AsSByte());
            }

            total = Vector256.Sum(acc);
            i *= Vector256<byte>.Count;
        }
        else if (Avx2.IsSupported && len >= Vector256<byte>.Count)
        {
            var vp = MemoryMarshal.Cast<byte, Vector256<byte>>(pSpan);
            var vuHi = MemoryMarshal.Cast<byte, Vector256<byte>>(uHiSpan);
            var vuLo = MemoryMarshal.Cast<byte, Vector256<byte>>(uLoSpan);
            var mask0F = Vector256.Create((byte)0x0F);
            var ones = Vector256<short>.One;
            var acc32 = Vector256<int>.Zero;
            while (i < vp.Length)
            {
                int end = Math.Min(i + 32, vp.Length);
                var acc16 = Vector256<short>.Zero;
                for (; i < end; i++)
                {
                    var p = vp[i];
                    var pLo = p & mask0F;
                    var pHi = (p.AsUInt16() >>> 4).AsByte() & mask0F;
                    acc16 += Avx2.MultiplyAddAdjacent(vuHi[i], pHi.AsSByte());
                    acc16 += Avx2.MultiplyAddAdjacent(vuLo[i], pLo.AsSByte());
                }

                acc32 += Avx2.MultiplyAddAdjacent(acc16, ones);
            }

            total = Vector256.Sum(acc32);
            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && len - i >= Vector128<byte>.Count)
        {
            var vp = MemoryMarshal.Cast<byte, Vector128<byte>>(pSpan.Slice(i));
            var vuHi = MemoryMarshal.Cast<byte, Vector128<byte>>(uHiSpan.Slice(i));
            var vuLo = MemoryMarshal.Cast<byte, Vector128<byte>>(uLoSpan.Slice(i));
            var mask0F = Vector128.Create((byte)0x0F);
            int k = 0;
            if (Ssse3.IsSupported)
            {
                var ones = Vector128<short>.One;
                var acc32 = Vector128<int>.Zero;
                while (k < vp.Length)
                {
                    int end = Math.Min(k + 32, vp.Length);
                    var acc16 = Vector128<short>.Zero;
                    for (; k < end; k++)
                    {
                        var p = vp[k];
                        var pLo = p & mask0F;
                        var pHi = (p.AsUInt16() >>> 4).AsByte() & mask0F;
                        acc16 += Ssse3.MultiplyAddAdjacent(vuHi[k], pHi.AsSByte());
                        acc16 += Ssse3.MultiplyAddAdjacent(vuLo[k], pLo.AsSByte());
                    }

                    acc32 += Sse2.MultiplyAddAdjacent(acc16, ones);
                }

                total += Vector128.Sum(acc32);
            }
            else
            {
                var acc32 = Vector128<uint>.Zero;
                while (k < vp.Length)
                {
                    int end = Math.Min(k + 64, vp.Length);
                    var acc16 = Vector128<ushort>.Zero;
                    for (; k < end; k++)
                    {
                        var p = vp[k];
                        var pLo = p & mask0F;
                        var pHi = (p.AsUInt16() >>> 4).AsByte() & mask0F;
                        var (h0, h1) = Vector128.Widen(vuHi[k] * pHi);
                        var (l0, l1) = Vector128.Widen(vuLo[k] * pLo);
                        acc16 += (h0 + h1) + (l0 + l1);
                    }

                    var (wLo, wHi) = Vector128.Widen(acc16);
                    acc32 += wLo + wHi;
                }

                total += (int)Vector128.Sum(acc32);
            }

            i += vp.Length * Vector128<byte>.Count;
        }

        for (; i < len; i++)
        {
            byte p = packed[i];
            total += (p & 0x0F) * unpacked[i + len];
            total += (p >> 4) * unpacked[i];
        }

        return total;
    }

    public int Int4DotProductBothPacked(byte[] a, byte[] b)
    {
        if (a.Length < 16)
        {
            int s = 0;
            for (int k = 0; k < a.Length; k++)
            {
                byte ab = a[k];
                byte bb = b[k];
                s += (ab & 0x0F) * (bb & 0x0F);
                s += (ab >> 4) * (bb >> 4);
            }

            return s;
        }

        return Int4DotProductBothPackedSimd(a, b);
    }

    private static int Int4DotProductBothPackedSimd(byte[] a, byte[] b)
    {
        int total = 0;
        int i = 0;
        if (AvxVnni.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var mask0F = Vector256.Create((byte)0x0F);
            var acc = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var xa = va[i];
                var xb = vb[i];
                var aLo = xa & mask0F;
                var aHi = (xa.AsUInt16() >>> 4).AsByte() & mask0F;
                var bLo = xb & mask0F;
                var bHi = (xb.AsUInt16() >>> 4).AsByte() & mask0F;
                acc = AvxVnni.MultiplyWideningAndAdd(acc, aHi, bHi.AsSByte());
                acc = AvxVnni.MultiplyWideningAndAdd(acc, aLo, bLo.AsSByte());
            }

            total = Vector256.Sum(acc);
            i *= Vector256<byte>.Count;
        }
        else if (Avx2.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var mask0F = Vector256.Create((byte)0x0F);
            var ones = Vector256<short>.One;
            var acc32 = Vector256<int>.Zero;
            while (i < va.Length)
            {
                int end = Math.Min(i + 32, va.Length);
                var acc16 = Vector256<short>.Zero;
                for (; i < end; i++)
                {
                    var xa = va[i];
                    var xb = vb[i];
                    var aLo = xa & mask0F;
                    var aHi = (xa.AsUInt16() >>> 4).AsByte() & mask0F;
                    var bLo = xb & mask0F;
                    var bHi = (xb.AsUInt16() >>> 4).AsByte() & mask0F;
                    acc16 += Avx2.MultiplyAddAdjacent(aHi, bHi.AsSByte());
                    acc16 += Avx2.MultiplyAddAdjacent(aLo, bLo.AsSByte());
                }

                acc32 += Avx2.MultiplyAddAdjacent(acc16, ones);
            }

            total = Vector256.Sum(acc32);
            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && a.Length - i >= Vector128<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector128<byte>>(a.AsSpan(i));
            var vb = MemoryMarshal.Cast<byte, Vector128<byte>>(b.AsSpan(i));
            var mask0F = Vector128.Create((byte)0x0F);
            int k = 0;
            if (Ssse3.IsSupported)
            {
                var ones = Vector128<short>.One;
                var acc32 = Vector128<int>.Zero;
                while (k < va.Length)
                {
                    int end = Math.Min(k + 32, va.Length);
                    var acc16 = Vector128<short>.Zero;
                    for (; k < end; k++)
                    {
                        var xa = va[k];
                        var xb = vb[k];
                        var aLo = xa & mask0F;
                        var aHi = (xa.AsUInt16() >>> 4).AsByte() & mask0F;
                        var bLo = xb & mask0F;
                        var bHi = (xb.AsUInt16() >>> 4).AsByte() & mask0F;
                        acc16 += Ssse3.MultiplyAddAdjacent(aHi, bHi.AsSByte());
                        acc16 += Ssse3.MultiplyAddAdjacent(aLo, bLo.AsSByte());
                    }

                    acc32 += Sse2.MultiplyAddAdjacent(acc16, ones);
                }

                total += Vector128.Sum(acc32);
            }
            else
            {
                var acc32 = Vector128<uint>.Zero;
                while (k < va.Length)
                {
                    int end = Math.Min(k + 64, va.Length);
                    var acc16 = Vector128<ushort>.Zero;
                    for (; k < end; k++)
                    {
                        var xa = va[k];
                        var xb = vb[k];
                        var aLo = xa & mask0F;
                        var aHi = (xa.AsUInt16() >>> 4).AsByte() & mask0F;
                        var bLo = xb & mask0F;
                        var bHi = (xb.AsUInt16() >>> 4).AsByte() & mask0F;
                        var (h0, h1) = Vector128.Widen(aHi * bHi);
                        var (l0, l1) = Vector128.Widen(aLo * bLo);
                        acc16 += (h0 + h1) + (l0 + l1);
                    }

                    var (wLo, wHi) = Vector128.Widen(acc16);
                    acc32 += wLo + wHi;
                }

                total += (int)Vector128.Sum(acc32);
            }

            i += va.Length * Vector128<byte>.Count;
        }

        for (; i < a.Length; i++)
        {
            byte ab = a[i];
            byte bb = b[i];
            total += (ab & 0x0F) * (bb & 0x0F);
            total += (ab >> 4) * (bb >> 4);
        }

        return total;
    }

    public int Int4SquareDistance(byte[] a, byte[] b)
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

        return Int4SquareDistanceSimd(a, b);
    }

    private static int Int4SquareDistanceSimd(byte[] a, byte[] b)
    {
        int total = 0;
        int i = 0;
        if (AvxVnni.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var acc = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var d = Avx2.Abs((va[i] - vb[i]).AsSByte());
                acc = AvxVnni.MultiplyWideningAndAdd(acc, d, d.AsSByte());
            }

            total = Vector256.Sum(acc);
            i *= Vector256<byte>.Count;
        }
        else if (Avx2.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var ones = Vector256<short>.One;
            var acc32 = Vector256<int>.Zero;
            while (i < va.Length)
            {
                int end = Math.Min(i + 64, va.Length);
                var acc16 = Vector256<short>.Zero;
                for (; i < end; i++)
                {
                    var d = Avx2.Abs((va[i] - vb[i]).AsSByte());
                    acc16 += Avx2.MultiplyAddAdjacent(d, d.AsSByte());
                }

                acc32 += Avx2.MultiplyAddAdjacent(acc16, ones);
            }

            total = Vector256.Sum(acc32);
            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && a.Length - i >= Vector128<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector128<byte>>(a.AsSpan(i));
            var vb = MemoryMarshal.Cast<byte, Vector128<byte>>(b.AsSpan(i));
            int k = 0;
            if (Ssse3.IsSupported)
            {
                var ones = Vector128<short>.One;
                var acc32 = Vector128<int>.Zero;
                while (k < va.Length)
                {
                    int end = Math.Min(k + 64, va.Length);
                    var acc16 = Vector128<short>.Zero;
                    for (; k < end; k++)
                    {
                        var d = Ssse3.Abs((va[k] - vb[k]).AsSByte());
                        acc16 += Ssse3.MultiplyAddAdjacent(d, d.AsSByte());
                    }

                    acc32 += Sse2.MultiplyAddAdjacent(acc16, ones);
                }

                total += Vector128.Sum(acc32);
            }
            else
            {
                var acc32 = Vector128<uint>.Zero;
                while (k < va.Length)
                {
                    int end = Math.Min(k + 128, va.Length);
                    var acc16 = Vector128<ushort>.Zero;
                    for (; k < end; k++)
                    {
                        var d = Vector128.Max(va[k], vb[k]) - Vector128.Min(va[k], vb[k]);
                        var (lo, hi) = Vector128.Widen(d * d);
                        acc16 += lo + hi;
                    }

                    var (wLo, wHi) = Vector128.Widen(acc16);
                    acc32 += wLo + wHi;
                }

                total += (int)Vector128.Sum(acc32);
            }

            i += va.Length * Vector128<byte>.Count;
        }

        for (; i < a.Length; i++)
        {
            int diff = (sbyte)a[i] - (sbyte)b[i];
            total += diff * diff;
        }

        return total;
    }

    public int Int4SquareDistanceSinglePacked(byte[] unpacked, byte[] packed)
    {
        if (packed.Length < 16)
        {
            int s = 0;
            for (int k = 0; k < packed.Length; k++)
            {
                byte p = packed[k];
                int d1 = (p & 0x0F) - unpacked[k + packed.Length];
                int d2 = (p >> 4) - unpacked[k];
                s += d1 * d1 + d2 * d2;
            }

            return s;
        }

        return Int4SquareDistanceSinglePackedSimd(unpacked, packed);
    }

    private static int Int4SquareDistanceSinglePackedSimd(byte[] unpacked, byte[] packed)
    {
        int len = packed.Length;
        var uHiSpan = unpacked.AsSpan(0, len);
        var uLoSpan = unpacked.AsSpan(len, len);
        var pSpan = packed.AsSpan();
        int total = 0;
        int i = 0;
        if (AvxVnni.IsSupported && len >= Vector256<byte>.Count)
        {
            var vp = MemoryMarshal.Cast<byte, Vector256<byte>>(pSpan);
            var vuHi = MemoryMarshal.Cast<byte, Vector256<byte>>(uHiSpan);
            var vuLo = MemoryMarshal.Cast<byte, Vector256<byte>>(uLoSpan);
            var mask0F = Vector256.Create((byte)0x0F);
            var acc = Vector256<int>.Zero;
            for (; i < vp.Length; i++)
            {
                var p = vp[i];
                var pLo = p & mask0F;
                var pHi = (p.AsUInt16() >>> 4).AsByte() & mask0F;
                var dHi = Avx2.Abs((pHi - vuHi[i]).AsSByte());
                var dLo = Avx2.Abs((pLo - vuLo[i]).AsSByte());
                acc = AvxVnni.MultiplyWideningAndAdd(acc, dHi, dHi.AsSByte());
                acc = AvxVnni.MultiplyWideningAndAdd(acc, dLo, dLo.AsSByte());
            }

            total = Vector256.Sum(acc);
            i *= Vector256<byte>.Count;
        }
        else if (Avx2.IsSupported && len >= Vector256<byte>.Count)
        {
            var vp = MemoryMarshal.Cast<byte, Vector256<byte>>(pSpan);
            var vuHi = MemoryMarshal.Cast<byte, Vector256<byte>>(uHiSpan);
            var vuLo = MemoryMarshal.Cast<byte, Vector256<byte>>(uLoSpan);
            var mask0F = Vector256.Create((byte)0x0F);
            var ones = Vector256<short>.One;
            var acc32 = Vector256<int>.Zero;
            while (i < vp.Length)
            {
                int end = Math.Min(i + 32, vp.Length);
                var acc16 = Vector256<short>.Zero;
                for (; i < end; i++)
                {
                    var p = vp[i];
                    var pLo = p & mask0F;
                    var pHi = (p.AsUInt16() >>> 4).AsByte() & mask0F;
                    var dHi = Avx2.Abs((pHi - vuHi[i]).AsSByte());
                    var dLo = Avx2.Abs((pLo - vuLo[i]).AsSByte());
                    acc16 += Avx2.MultiplyAddAdjacent(dHi, dHi.AsSByte());
                    acc16 += Avx2.MultiplyAddAdjacent(dLo, dLo.AsSByte());
                }

                acc32 += Avx2.MultiplyAddAdjacent(acc16, ones);
            }

            total = Vector256.Sum(acc32);
            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && len - i >= Vector128<byte>.Count)
        {
            var vp = MemoryMarshal.Cast<byte, Vector128<byte>>(pSpan.Slice(i));
            var vuHi = MemoryMarshal.Cast<byte, Vector128<byte>>(uHiSpan.Slice(i));
            var vuLo = MemoryMarshal.Cast<byte, Vector128<byte>>(uLoSpan.Slice(i));
            var mask0F = Vector128.Create((byte)0x0F);
            int k = 0;
            if (Ssse3.IsSupported)
            {
                var ones = Vector128<short>.One;
                var acc32 = Vector128<int>.Zero;
                while (k < vp.Length)
                {
                    int end = Math.Min(k + 32, vp.Length);
                    var acc16 = Vector128<short>.Zero;
                    for (; k < end; k++)
                    {
                        var p = vp[k];
                        var pLo = p & mask0F;
                        var pHi = (p.AsUInt16() >>> 4).AsByte() & mask0F;
                        var dHi = Ssse3.Abs((pHi - vuHi[k]).AsSByte());
                        var dLo = Ssse3.Abs((pLo - vuLo[k]).AsSByte());
                        acc16 += Ssse3.MultiplyAddAdjacent(dHi, dHi.AsSByte());
                        acc16 += Ssse3.MultiplyAddAdjacent(dLo, dLo.AsSByte());
                    }

                    acc32 += Sse2.MultiplyAddAdjacent(acc16, ones);
                }

                total += Vector128.Sum(acc32);
            }
            else
            {
                var acc32 = Vector128<uint>.Zero;
                while (k < vp.Length)
                {
                    int end = Math.Min(k + 64, vp.Length);
                    var acc16 = Vector128<ushort>.Zero;
                    for (; k < end; k++)
                    {
                        var p = vp[k];
                        var pLo = p & mask0F;
                        var pHi = (p.AsUInt16() >>> 4).AsByte() & mask0F;
                        var dHi = Vector128.Max(pHi, vuHi[k]) - Vector128.Min(pHi, vuHi[k]);
                        var dLo = Vector128.Max(pLo, vuLo[k]) - Vector128.Min(pLo, vuLo[k]);
                        var (h0, h1) = Vector128.Widen(dHi * dHi);
                        var (l0, l1) = Vector128.Widen(dLo * dLo);
                        acc16 += (h0 + h1) + (l0 + l1);
                    }

                    var (wLo, wHi) = Vector128.Widen(acc16);
                    acc32 += wLo + wHi;
                }

                total += (int)Vector128.Sum(acc32);
            }

            i += vp.Length * Vector128<byte>.Count;
        }

        for (; i < len; i++)
        {
            byte p = packed[i];
            int d1 = (p & 0x0F) - unpacked[i + len];
            int d2 = (p >> 4) - unpacked[i];
            total += d1 * d1 + d2 * d2;
        }

        return total;
    }

    public int Int4SquareDistanceBothPacked(byte[] a, byte[] b)
    {
        if (a.Length < 16)
        {
            int s = 0;
            for (int k = 0; k < a.Length; k++)
            {
                byte ab = a[k];
                byte bb = b[k];
                int d1 = (ab & 0x0F) - (bb & 0x0F);
                int d2 = (ab >> 4) - (bb >> 4);
                s += d1 * d1 + d2 * d2;
            }

            return s;
        }

        return Int4SquareDistanceBothPackedSimd(a, b);
    }

    private static int Int4SquareDistanceBothPackedSimd(byte[] a, byte[] b)
    {
        int total = 0;
        int i = 0;
        if (AvxVnni.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var mask0F = Vector256.Create((byte)0x0F);
            var acc = Vector256<int>.Zero;
            for (; i < va.Length; i++)
            {
                var xa = va[i];
                var xb = vb[i];
                var dLo = Avx2.Abs(((xa & mask0F) - (xb & mask0F)).AsSByte());
                var dHi = Avx2.Abs((((xa.AsUInt16() >>> 4).AsByte() & mask0F) - ((xb.AsUInt16() >>> 4).AsByte() & mask0F)).AsSByte());
                acc = AvxVnni.MultiplyWideningAndAdd(acc, dHi, dHi.AsSByte());
                acc = AvxVnni.MultiplyWideningAndAdd(acc, dLo, dLo.AsSByte());
            }

            total = Vector256.Sum(acc);
            i *= Vector256<byte>.Count;
        }
        else if (Avx2.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var mask0F = Vector256.Create((byte)0x0F);
            var ones = Vector256<short>.One;
            var acc32 = Vector256<int>.Zero;
            while (i < va.Length)
            {
                int end = Math.Min(i + 32, va.Length);
                var acc16 = Vector256<short>.Zero;
                for (; i < end; i++)
                {
                    var xa = va[i];
                    var xb = vb[i];
                    var dLo = Avx2.Abs(((xa & mask0F) - (xb & mask0F)).AsSByte());
                    var dHi = Avx2.Abs((((xa.AsUInt16() >>> 4).AsByte() & mask0F) - ((xb.AsUInt16() >>> 4).AsByte() & mask0F)).AsSByte());
                    acc16 += Avx2.MultiplyAddAdjacent(dHi, dHi.AsSByte());
                    acc16 += Avx2.MultiplyAddAdjacent(dLo, dLo.AsSByte());
                }

                acc32 += Avx2.MultiplyAddAdjacent(acc16, ones);
            }

            total = Vector256.Sum(acc32);
            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && a.Length - i >= Vector128<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector128<byte>>(a.AsSpan(i));
            var vb = MemoryMarshal.Cast<byte, Vector128<byte>>(b.AsSpan(i));
            var mask0F = Vector128.Create((byte)0x0F);
            int k = 0;
            if (Ssse3.IsSupported)
            {
                var ones = Vector128<short>.One;
                var acc32 = Vector128<int>.Zero;
                while (k < va.Length)
                {
                    int end = Math.Min(k + 32, va.Length);
                    var acc16 = Vector128<short>.Zero;
                    for (; k < end; k++)
                    {
                        var xa = va[k];
                        var xb = vb[k];
                        var dLo = Ssse3.Abs(((xa & mask0F) - (xb & mask0F)).AsSByte());
                        var dHi = Ssse3.Abs((((xa.AsUInt16() >>> 4).AsByte() & mask0F) - ((xb.AsUInt16() >>> 4).AsByte() & mask0F)).AsSByte());
                        acc16 += Ssse3.MultiplyAddAdjacent(dHi, dHi.AsSByte());
                        acc16 += Ssse3.MultiplyAddAdjacent(dLo, dLo.AsSByte());
                    }

                    acc32 += Sse2.MultiplyAddAdjacent(acc16, ones);
                }

                total += Vector128.Sum(acc32);
            }
            else
            {
                var acc32 = Vector128<uint>.Zero;
                while (k < va.Length)
                {
                    int end = Math.Min(k + 64, va.Length);
                    var acc16 = Vector128<ushort>.Zero;
                    for (; k < end; k++)
                    {
                        var xa = va[k];
                        var xb = vb[k];
                        var aLo = xa & mask0F;
                        var bLo = xb & mask0F;
                        var aHi = (xa.AsUInt16() >>> 4).AsByte() & mask0F;
                        var bHi = (xb.AsUInt16() >>> 4).AsByte() & mask0F;
                        var dLo = Vector128.Max(aLo, bLo) - Vector128.Min(aLo, bLo);
                        var dHi = Vector128.Max(aHi, bHi) - Vector128.Min(aHi, bHi);
                        var (h0, h1) = Vector128.Widen(dHi * dHi);
                        var (l0, l1) = Vector128.Widen(dLo * dLo);
                        acc16 += (h0 + h1) + (l0 + l1);
                    }

                    var (wLo, wHi) = Vector128.Widen(acc16);
                    acc32 += wLo + wHi;
                }

                total += (int)Vector128.Sum(acc32);
            }

            i += va.Length * Vector128<byte>.Count;
        }

        for (; i < a.Length; i++)
        {
            byte ab = a[i];
            byte bb = b[i];
            int d1 = (ab & 0x0F) - (bb & 0x0F);
            int d2 = (ab >> 4) - (bb >> 4);
            total += d1 * d1 + d2 * d2;
        }

        return total;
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
        for (; from + Vector256<int>.Count < to; from += Vector256<int>.Count + 1)
        {
            if (buffer[from + Vector256<int>.Count] >= target)
            {
                Vector256<int> less = Vector256.LessThan(Vector256.Create(buffer, from), Vector256.Create(target));
                return from + BitOperations.PopCount(less.ExtractMostSignificantBits());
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
        return Int4BitDotProductWithOffset(int4Quantized, binaryQuantized, 0, binaryQuantized.Length);
    }

    public long Int4DibitDotProduct(byte[] int4Quantized, byte[] dibitQuantized)
    {
        int stripeSize = dibitQuantized.Length / 2;
        long ret0 = Int4BitDotProductWithOffset(int4Quantized, dibitQuantized, 0, stripeSize);
        long ret1 = Int4BitDotProductWithOffset(int4Quantized, dibitQuantized, stripeSize, stripeSize);
        return ret0 + (ret1 << 1);
    }

    private static long Int4BitDotProductWithOffset(byte[] q, byte[] d, int dOffset, int stripeSize)
    {
        if (stripeSize >= Vector256<byte>.Count && Avx2.IsSupported)
        {
            return Int4BitDotProductAvx2(q, d, dOffset, stripeSize);
        }

        if (stripeSize >= Vector128<byte>.Count && AdvSimd.IsSupported)
        {
            return Int4BitDotProductAdvSimd(q, d, dOffset, stripeSize);
        }

        var q0 = q.AsSpan(0, stripeSize);
        var q1 = q.AsSpan(stripeSize, stripeSize);
        var q2 = q.AsSpan(stripeSize * 2, stripeSize);
        var q3 = q.AsSpan(stripeSize * 3, stripeSize);
        var ds = d.AsSpan(dOffset, stripeSize);
        return Int4BitDotProductScalarTail(q0, q1, q2, q3, ds, 0, stripeSize, 0, 0, 0, 0);
    }

    private static long Int4BitDotProductAvx2(byte[] q, byte[] d, int dOffset, int stripeSize)
    {
        var q0 = q.AsSpan(0, stripeSize);
        var q1 = q.AsSpan(stripeSize, stripeSize);
        var q2 = q.AsSpan(stripeSize * 2, stripeSize);
        var q3 = q.AsSpan(stripeSize * 3, stripeSize);
        var ds = d.AsSpan(dOffset, stripeSize);
        var vq0 = MemoryMarshal.Cast<byte, Vector256<byte>>(q0);
        var vq1 = MemoryMarshal.Cast<byte, Vector256<byte>>(q1);
        var vq2 = MemoryMarshal.Cast<byte, Vector256<byte>>(q2);
        var vq3 = MemoryMarshal.Cast<byte, Vector256<byte>>(q3);
        var vd = MemoryMarshal.Cast<byte, Vector256<byte>>(ds);
        var lut = Vector256.Create(
            (byte)0, 1, 1, 2, 1, 2, 2, 3, 1, 2, 2, 3, 2, 3, 3, 4,
            0, 1, 1, 2, 1, 2, 2, 3, 1, 2, 2, 3, 2, 3, 3, 4);
        var mask0F = Vector256.Create((byte)0x0F);
        var zero = Vector256<byte>.Zero;
        var s0 = Vector256<ulong>.Zero;
        var s1 = Vector256<ulong>.Zero;
        var s2 = Vector256<ulong>.Zero;
        var s3 = Vector256<ulong>.Zero;
        int i = 0;
        while (i < vd.Length)
        {
            int end = Math.Min(i + 31, vd.Length);
            var a0 = zero;
            var a1 = zero;
            var a2 = zero;
            var a3 = zero;
            for (; i < end; i++)
            {
                var dv = vd[i];
                var t0 = vq0[i] & dv;
                var t1 = vq1[i] & dv;
                var t2 = vq2[i] & dv;
                var t3 = vq3[i] & dv;
                a0 += Avx2.Shuffle(lut, t0 & mask0F) + Avx2.Shuffle(lut, (t0.AsUInt16() >>> 4).AsByte() & mask0F);
                a1 += Avx2.Shuffle(lut, t1 & mask0F) + Avx2.Shuffle(lut, (t1.AsUInt16() >>> 4).AsByte() & mask0F);
                a2 += Avx2.Shuffle(lut, t2 & mask0F) + Avx2.Shuffle(lut, (t2.AsUInt16() >>> 4).AsByte() & mask0F);
                a3 += Avx2.Shuffle(lut, t3 & mask0F) + Avx2.Shuffle(lut, (t3.AsUInt16() >>> 4).AsByte() & mask0F);
            }

            s0 += Avx2.SumAbsoluteDifferences(a0, zero).AsUInt64();
            s1 += Avx2.SumAbsoluteDifferences(a1, zero).AsUInt64();
            s2 += Avx2.SumAbsoluteDifferences(a2, zero).AsUInt64();
            s3 += Avx2.SumAbsoluteDifferences(a3, zero).AsUInt64();
        }

        return Int4BitDotProductScalarTail(
            q0, q1, q2, q3, ds, i * Vector256<byte>.Count, stripeSize,
            (long)Vector256.Sum(s0), (long)Vector256.Sum(s1), (long)Vector256.Sum(s2), (long)Vector256.Sum(s3));
    }

    private static long Int4BitDotProductAdvSimd(byte[] q, byte[] d, int dOffset, int stripeSize)
    {
        var q0 = q.AsSpan(0, stripeSize);
        var q1 = q.AsSpan(stripeSize, stripeSize);
        var q2 = q.AsSpan(stripeSize * 2, stripeSize);
        var q3 = q.AsSpan(stripeSize * 3, stripeSize);
        var ds = d.AsSpan(dOffset, stripeSize);
        var vq0 = MemoryMarshal.Cast<byte, Vector128<byte>>(q0);
        var vq1 = MemoryMarshal.Cast<byte, Vector128<byte>>(q1);
        var vq2 = MemoryMarshal.Cast<byte, Vector128<byte>>(q2);
        var vq3 = MemoryMarshal.Cast<byte, Vector128<byte>>(q3);
        var vd = MemoryMarshal.Cast<byte, Vector128<byte>>(ds);
        var s0 = Vector128<ulong>.Zero;
        var s1 = Vector128<ulong>.Zero;
        var s2 = Vector128<ulong>.Zero;
        var s3 = Vector128<ulong>.Zero;
        int i = 0;
        while (i < vd.Length)
        {
            int end = Math.Min(i + 31, vd.Length);
            var a0 = Vector128<byte>.Zero;
            var a1 = Vector128<byte>.Zero;
            var a2 = Vector128<byte>.Zero;
            var a3 = Vector128<byte>.Zero;
            for (; i < end; i++)
            {
                var dv = vd[i];
                a0 += AdvSimd.PopCount(vq0[i] & dv);
                a1 += AdvSimd.PopCount(vq1[i] & dv);
                a2 += AdvSimd.PopCount(vq2[i] & dv);
                a3 += AdvSimd.PopCount(vq3[i] & dv);
            }

            s0 += AdvSimd.AddPairwiseWidening(AdvSimd.AddPairwiseWidening(AdvSimd.AddPairwiseWidening(a0)));
            s1 += AdvSimd.AddPairwiseWidening(AdvSimd.AddPairwiseWidening(AdvSimd.AddPairwiseWidening(a1)));
            s2 += AdvSimd.AddPairwiseWidening(AdvSimd.AddPairwiseWidening(AdvSimd.AddPairwiseWidening(a2)));
            s3 += AdvSimd.AddPairwiseWidening(AdvSimd.AddPairwiseWidening(AdvSimd.AddPairwiseWidening(a3)));
        }

        return Int4BitDotProductScalarTail(
            q0, q1, q2, q3, ds, i * Vector128<byte>.Count, stripeSize,
            (long)Vector128.Sum(s0), (long)Vector128.Sum(s1), (long)Vector128.Sum(s2), (long)Vector128.Sum(s3));
    }

    private static long Int4BitDotProductScalarTail(
        ReadOnlySpan<byte> q0, ReadOnlySpan<byte> q1, ReadOnlySpan<byte> q2, ReadOnlySpan<byte> q3,
        ReadOnlySpan<byte> ds, int i, int stripeSize, long subRet0, long subRet1, long subRet2, long subRet3)
    {
        if (stripeSize - i >= sizeof(ulong))
        {
            var uq0 = MemoryMarshal.Cast<byte, ulong>(q0.Slice(i));
            var uq1 = MemoryMarshal.Cast<byte, ulong>(q1.Slice(i));
            var uq2 = MemoryMarshal.Cast<byte, ulong>(q2.Slice(i));
            var uq3 = MemoryMarshal.Cast<byte, ulong>(q3.Slice(i));
            var ud = MemoryMarshal.Cast<byte, ulong>(ds.Slice(i));
            for (int k = 0; k < ud.Length; k++)
            {
                ulong dv = ud[k];
                subRet0 += BitOperations.PopCount(uq0[k] & dv);
                subRet1 += BitOperations.PopCount(uq1[k] & dv);
                subRet2 += BitOperations.PopCount(uq2[k] & dv);
                subRet3 += BitOperations.PopCount(uq3[k] & dv);
            }

            i += ud.Length * sizeof(ulong);
        }

        if (stripeSize - i >= sizeof(uint))
        {
            uint dv = MemoryMarshal.Read<uint>(ds.Slice(i));
            subRet0 += BitOperations.PopCount(MemoryMarshal.Read<uint>(q0.Slice(i)) & dv);
            subRet1 += BitOperations.PopCount(MemoryMarshal.Read<uint>(q1.Slice(i)) & dv);
            subRet2 += BitOperations.PopCount(MemoryMarshal.Read<uint>(q2.Slice(i)) & dv);
            subRet3 += BitOperations.PopCount(MemoryMarshal.Read<uint>(q3.Slice(i)) & dv);
            i += sizeof(uint);
        }

        for (; i < stripeSize; i++)
        {
            uint dv = ds[i];
            subRet0 += BitOperations.PopCount(q0[i] & dv);
            subRet1 += BitOperations.PopCount(q1[i] & dv);
            subRet2 += BitOperations.PopCount(q2[i] & dv);
            subRet3 += BitOperations.PopCount(q3[i] & dv);
        }

        return subRet0 + (subRet1 << 1) + (subRet2 << 2) + (subRet3 << 3);
    }

    public float MinMaxScalarQuantize(float[] vector, byte[] dest, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        if (!float.IsFinite(scale) || vector.Length < 4)
        {
            return MinMaxScalarQuantizeScalar(vector, dest, 0, scale, alpha, minQuantile, maxQuantile);
        }

        return MinMaxScalarQuantizeSimd(vector, dest, scale, alpha, minQuantile, maxQuantile);
    }

    private static float MinMaxScalarQuantizeSimd(float[] vector, byte[] dest, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        float halfMin = minQuantile / 2.0F;
        float correction = 0;
        int i = 0;

        if (Avx2.IsSupported && vector.Length >= Vector256<float>.Count)
        {
            var minVec = Vector256.Create(minQuantile);
            var maxVec = Vector256.Create(maxQuantile);
            var scaleVec = Vector256.Create(scale);
            var alphaVec = Vector256.Create(alpha);
            var halfMinVec = Vector256.Create(halfMin);
            var halfVec = Vector256.Create(0.5F);
            var oneVec = Vector256<float>.One;
            var sum = Vector256<float>.Zero;
            var vf = MemoryMarshal.Cast<float, Vector256<float>>(vector.AsSpan());
            for (int vIdx = 0; vIdx < vf.Length; vIdx++)
            {
                var r = QuantizeStep256(vf[vIdx], minVec, maxVec, scaleVec, alphaVec, halfMinVec, halfVec, oneVec, ref sum);
                var s = Avx2.PackUnsignedSaturate(r, r);
                var p = Avx2.Permute4x64(s.AsUInt64(), 0b10_00_10_00).AsInt16();
                var b = Avx2.PackUnsignedSaturate(p, p);
                MemoryMarshal.Write(dest.AsSpan(vIdx * Vector256<float>.Count), b.AsUInt64().GetElement(0));
            }

            correction = Vector256.Sum(sum);
            i = vf.Length * Vector256<float>.Count;
        }
        else if (Vector128.IsHardwareAccelerated && vector.Length >= Vector128<float>.Count)
        {
            var minVec = Vector128.Create(minQuantile);
            var maxVec = Vector128.Create(maxQuantile);
            var scaleVec = Vector128.Create(scale);
            var alphaVec = Vector128.Create(alpha);
            var halfMinVec = Vector128.Create(halfMin);
            var halfVec = Vector128.Create(0.5F);
            var oneVec = Vector128<float>.One;
            var sum = Vector128<float>.Zero;
            var vf = MemoryMarshal.Cast<float, Vector128<float>>(vector.AsSpan());
            for (int vIdx = 0; vIdx < vf.Length; vIdx++)
            {
                var v = vf[vIdx];
                var dx = v - minVec;
                var dxc = Vector128.Max(minVec, Vector128.Min(maxVec, v)) - minVec;
                var scaled = dxc * scaleVec;
                var floor = Vector128.Floor(scaled);
                var roundedF = Vector128.ConditionalSelect(Vector128.GreaterThanOrEqual(scaled - floor, halfVec), floor + oneVec, floor);
                var roundedI = Vector128.ConvertToInt32(roundedF);
                var u = Vector128.Narrow(roundedI.AsUInt32(), Vector128<uint>.Zero);
                var b = Vector128.Narrow(u, Vector128<ushort>.Zero);
                MemoryMarshal.Write(dest.AsSpan(vIdx * Vector128<float>.Count), b.AsUInt32().GetElement(0));
                var dxq = roundedF * alphaVec;
                sum += minVec * (v - halfMinVec) + (dx - dxq) * dxq;
            }

            correction = Vector128.Sum(sum);
            i = vf.Length * Vector128<float>.Count;
        }

        return correction + MinMaxScalarQuantizeScalar(vector, dest, i, scale, alpha, minQuantile, maxQuantile);
    }

    private static Vector256<int> QuantizeStep256(
        Vector256<float> v,
        Vector256<float> minVec,
        Vector256<float> maxVec,
        Vector256<float> scaleVec,
        Vector256<float> alphaVec,
        Vector256<float> halfMinVec,
        Vector256<float> halfVec,
        Vector256<float> oneVec,
        ref Vector256<float> sum)
    {
        var dx = v - minVec;
        var dxc = Vector256.Max(minVec, Vector256.Min(maxVec, v)) - minVec;
        var scaled = dxc * scaleVec;
        var floor = Vector256.Floor(scaled);
        var roundedF = Vector256.ConditionalSelect(Vector256.GreaterThanOrEqual(scaled - floor, halfVec), floor + oneVec, floor);
        var dxq = roundedF * alphaVec;
        sum += minVec * (v - halfMinVec) + (dx - dxq) * dxq;
        return Vector256.ConvertToInt32(roundedF);
    }

    private static float MinMaxScalarQuantizeScalar(float[] vector, byte[] dest, int start, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        float halfMin = minQuantile / 2.0F;
        float correction = 0;
        for (int i = start; i < vector.Length; i++)
        {
            float v = vector[i];
            float dx = v - minQuantile;
            float dxc = Math.Max(minQuantile, Math.Min(maxQuantile, v)) - minQuantile;
            int roundedDxs = (int)MathUtils.Round(scale * dxc);
            float dxq = roundedDxs * alpha;
            dest[i] = (byte)roundedDxs;
            correction += minQuantile * (v - halfMin) + (dx - dxq) * dxq;
        }

        return correction;
    }

    public float RecalculateScalarQuantizationOffset(byte[] vector, float oldAlpha, float oldMinQuantile, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        if (!float.IsFinite(scale) || vector.Length < 4)
        {
            return RecalculateScalarQuantizationOffsetScalar(vector, 0, oldAlpha, oldMinQuantile, scale, alpha, minQuantile, maxQuantile);
        }

        return RecalculateScalarQuantizationOffsetSimd(vector, oldAlpha, oldMinQuantile, scale, alpha, minQuantile, maxQuantile);
    }

    private static float RecalculateScalarQuantizationOffsetSimd(byte[] vector, float oldAlpha, float oldMinQuantile, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        float halfMin = minQuantile / 2.0F;
        float correction = 0;
        int i = 0;

        if (Avx2.IsSupported && vector.Length >= Vector256<float>.Count)
        {
            var oldAlphaVec = Vector256.Create(oldAlpha);
            var oldMinVec = Vector256.Create(oldMinQuantile);
            var minVec = Vector256.Create(minQuantile);
            var maxVec = Vector256.Create(maxQuantile);
            var scaleVec = Vector256.Create(scale);
            var alphaVec = Vector256.Create(alpha);
            var halfMinVec = Vector256.Create(halfMin);
            var halfVec = Vector256.Create(0.5F);
            var oneVec = Vector256<float>.One;
            var sum = Vector256<float>.Zero;
            var src = vector.AsSpan();
            for (; i + Vector256<float>.Count <= vector.Length; i += Vector256<float>.Count)
            {
                var bytes = Vector128.CreateScalarUnsafe(MemoryMarshal.Read<ulong>(src.Slice(i))).AsByte();
                var fv = Avx.ConvertToVector256Single(Avx2.ConvertToVector256Int32(bytes));
                var v = fv * oldAlphaVec + oldMinVec;
                QuantizeStep256(v, minVec, maxVec, scaleVec, alphaVec, halfMinVec, halfVec, oneVec, ref sum);
            }

            correction = Vector256.Sum(sum);
        }
        else if (Vector128.IsHardwareAccelerated && vector.Length >= Vector128<float>.Count)
        {
            var oldAlphaVec = Vector128.Create(oldAlpha);
            var oldMinVec = Vector128.Create(oldMinQuantile);
            var minVec = Vector128.Create(minQuantile);
            var maxVec = Vector128.Create(maxQuantile);
            var scaleVec = Vector128.Create(scale);
            var alphaVec = Vector128.Create(alpha);
            var halfMinVec = Vector128.Create(halfMin);
            var halfVec = Vector128.Create(0.5F);
            var oneVec = Vector128<float>.One;
            var sum = Vector128<float>.Zero;
            var src = vector.AsSpan();
            for (; i + Vector128<float>.Count <= vector.Length; i += Vector128<float>.Count)
            {
                var bytes = Vector128.CreateScalarUnsafe(MemoryMarshal.Read<uint>(src.Slice(i))).AsByte();
                var us = Vector128.WidenLower(bytes);
                var ui = Vector128.WidenLower(us);
                var fv = Vector128.ConvertToSingle(ui.AsInt32());
                var v = fv * oldAlphaVec + oldMinVec;
                var dx = v - minVec;
                var dxc = Vector128.Max(minVec, Vector128.Min(maxVec, v)) - minVec;
                var scaled = dxc * scaleVec;
                var floor = Vector128.Floor(scaled);
                var roundedF = Vector128.ConditionalSelect(Vector128.GreaterThanOrEqual(scaled - floor, halfVec), floor + oneVec, floor);
                var dxq = roundedF * alphaVec;
                sum += minVec * (v - halfMinVec) + (dx - dxq) * dxq;
            }

            correction = Vector128.Sum(sum);
        }

        return correction + RecalculateScalarQuantizationOffsetScalar(vector, i, oldAlpha, oldMinQuantile, scale, alpha, minQuantile, maxQuantile);
    }

    private static float RecalculateScalarQuantizationOffsetScalar(byte[] vector, int start, float oldAlpha, float oldMinQuantile, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        float halfMin = minQuantile / 2.0F;
        float correction = 0;
        for (int i = start; i < vector.Length; i++)
        {
            float v = (oldAlpha * (uint)vector[i]) + oldMinQuantile;
            float dx = v - minQuantile;
            float dxc = Math.Max(minQuantile, Math.Min(maxQuantile, v)) - minQuantile;
            int roundedDxs = (int)MathUtils.Round(scale * dxc);
            float dxq = roundedDxs * alpha;
            correction += minQuantile * (v - halfMin) + (dx - dxq) * dxq;
        }

        return correction;
    }

    private static readonly int[] ScoreCompressLut = BuildScoreCompressLut();
    private static readonly byte[] DocCompressLut = BuildDocCompressLut();

    private static int[] BuildScoreCompressLut()
    {
        var table = new int[16 * 8];
        for (int mask = 0; mask < 16; mask++)
        {
            int dst = 0;
            for (int lane = 0; lane < 4; lane++)
            {
                if (((mask >> lane) & 1) != 0)
                {
                    table[mask * 8 + dst++] = lane * 2;
                    table[mask * 8 + dst++] = lane * 2 + 1;
                }
            }
        }

        return table;
    }

    private static byte[] BuildDocCompressLut()
    {
        var table = new byte[16 * 16];
        for (int mask = 0; mask < 16; mask++)
        {
            int dst = 0;
            for (int lane = 0; lane < 4; lane++)
            {
                if (((mask >> lane) & 1) != 0)
                {
                    int b = lane * 4;
                    table[mask * 16 + dst++] = (byte)b;
                    table[mask * 16 + dst++] = (byte)(b + 1);
                    table[mask * 16 + dst++] = (byte)(b + 2);
                    table[mask * 16 + dst++] = (byte)(b + 3);
                }
            }
        }

        return table;
    }

    public int FilterByScore(int[] docBuffer, double[] scoreBuffer, double minScoreInclusive, int upTo)
    {
        if (Avx2.IsSupported && upTo >= 16)
        {
            return FilterByScoreAvx2(docBuffer, scoreBuffer, minScoreInclusive, upTo);
        }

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

    private static int FilterByScoreAvx2(int[] docBuffer, double[] scoreBuffer, double minScoreInclusive, int upTo)
    {
        var docs = docBuffer.AsSpan(0, upTo);
        var scores = scoreBuffer.AsSpan(0, upTo);
        var scoreLut = ScoreCompressLut.AsSpan();
        var docLut = DocCompressLut.AsSpan();
        var minVec = Vector256.Create(minScoreInclusive);
        int newUpto = 0;
        int i = 0;
        for (; i + 4 <= upTo; i += 4)
        {
            var sv = Vector256.Create<double>(scores.Slice(i));
            int mask = Avx.MoveMask(Avx.CompareGreaterThanOrEqual(sv, minVec));
            if (mask == 0)
            {
                continue;
            }

            var dv = Vector128.Create<int>(docs.Slice(i));
            if (mask == 15)
            {
                if (newUpto != i)
                {
                    sv.CopyTo(scores.Slice(newUpto));
                    dv.CopyTo(docs.Slice(newUpto));
                }

                newUpto += 4;
                continue;
            }

            var sIdx = Vector256.Create<int>(scoreLut.Slice(mask * 8));
            var dIdx = Vector128.Create<byte>(docLut.Slice(mask * 16));
            var sComp = Avx2.PermuteVar8x32(sv.AsInt32(), sIdx).AsDouble();
            var dComp = Ssse3.Shuffle(dv.AsByte(), dIdx).AsInt32();
            sComp.CopyTo(scores.Slice(newUpto));
            dComp.CopyTo(docs.Slice(newUpto));
            newUpto += BitOperations.PopCount((uint)mask);
        }

        for (; i < upTo; ++i)
        {
            int doc = docBuffer[i];
            double score = scoreBuffer[i];
            docBuffer[newUpto] = doc;
            scoreBuffer[newUpto] = score;
            if (score >= minScoreInclusive)
            {
                newUpto++;
            }
        }

        return newUpto;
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
        // BlockSize is 256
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
        if (packed.Length < 16)
        {
            int len = packed.Length;
            for (int k = 0; k < len; k++)
            {
                byte b = packed[k];
                unpacked[k] = (byte)(b >> 4);
                unpacked[len + k] = (byte)(b & 0x0F);
            }

            return;
        }

        Int4UnpackSimd(packed, unpacked);
    }

    private static void Int4UnpackSimd(byte[] packed, byte[] unpacked)
    {
        int len = packed.Length;
        var pSpan = packed.AsSpan();
        var hiSpan = unpacked.AsSpan(0, len);
        var loSpan = unpacked.AsSpan(len, len);
        int i = 0;
        if (Vector256.IsHardwareAccelerated && len >= Vector256<byte>.Count)
        {
            var vp = MemoryMarshal.Cast<byte, Vector256<byte>>(pSpan);
            var vHi = MemoryMarshal.Cast<byte, Vector256<byte>>(hiSpan);
            var vLo = MemoryMarshal.Cast<byte, Vector256<byte>>(loSpan);
            var mask0F = Vector256.Create((byte)0x0F);
            for (; i < vp.Length; i++)
            {
                var p = vp[i];
                vHi[i] = (p.AsUInt16() >>> 4).AsByte() & mask0F;
                vLo[i] = p & mask0F;
            }

            i *= Vector256<byte>.Count;
        }

        if (Vector128.IsHardwareAccelerated && len - i >= Vector128<byte>.Count)
        {
            var vp = MemoryMarshal.Cast<byte, Vector128<byte>>(pSpan.Slice(i));
            var vHi = MemoryMarshal.Cast<byte, Vector128<byte>>(hiSpan.Slice(i));
            var vLo = MemoryMarshal.Cast<byte, Vector128<byte>>(loSpan.Slice(i));
            var mask0F = Vector128.Create((byte)0x0F);
            for (int k = 0; k < vp.Length; k++)
            {
                var p = vp[k];
                vHi[k] = (p.AsUInt16() >>> 4).AsByte() & mask0F;
                vLo[k] = p & mask0F;
            }

            i += vp.Length * Vector128<byte>.Count;
        }

        for (; i < len; i++)
        {
            byte b = packed[i];
            unpacked[i] = (byte)(b >> 4);
            unpacked[len + i] = (byte)(b & 0x0F);
        }
    }
}
