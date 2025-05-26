using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Internal.Vectorization;
internal sealed class PanamaVectorUtilSupport : VectorUtilSupport
{
    // preferred vector sizes, which can be altered for testing
    private static readonly VectorSpecies<float> FLOAT_SPECIES;
    private static readonly VectorSpecies<int> INT_SPECIES = PanamaVectorConstants.PRERERRED_INT_SPECIES;
    private static readonly VectorSpecies<byte> BYTE_SPECIES;
    private static readonly VectorSpecies<short> SHORT_SPECIES;
    internal static readonly int VECTOR_BITSIZE;
    static PanamaVectorUtilSupport()
    {
        VECTOR_BITSIZE = PanamaVectorConstants.PREFERRED_VECTOR_BITSIZE;
        FLOAT_SPECIES = INT_SPECIES.WithLanes(typeof(float));
        // compute BYTE/SHORT sizes relative to preferred integer vector size
        if (VECTOR_BITSIZE >= 256)
        {
            BYTE_SPECIES = ByteVector.SPECIES_MAX.WithShape(VectorShape.ForBitSize(VECTOR_BITSIZE >> 2));
            SHORT_SPECIES = ShortVector.SPECIES_MAX.WithShape(VectorShape.ForBitSize(VECTOR_BITSIZE >> 1));
        }
        else
        {
            BYTE_SPECIES = null;
            SHORT_SPECIES = null;
        }
    }

    // the way FMA should work! if available use it, otherwise fall back to mul/add
    private static FloatVector Fma(FloatVector a, FloatVector b, FloatVector c)
    {
        if (Constants.HAS_FAST_VECTOR_FMA)
        {
            return a.Fma(b, c);
        }
        else
        {
            return a.Mul(b).Add(c);
        }
    }

    [SuppressForbidden(reason: "Uses FMA only where fast and carefully contained")]
    private static float Fma(float a, float b, float c)
    {
        if (Constants.HAS_FAST_SCALAR_FMA)
        {
            return Math.Fma(a, b, c);
        }
        else
        {
            return a * b + c;
        }
    }

    public float DotProduct(float[] a, float[] b)
    {
        int i = 0;
        float res = 0;
        // if the array size is large (> 2x platform vector size), its worth the overhead to vectorize
        if (a.Length > 2 * FLOAT_SPECIES.length())
        {
            i += FLOAT_SPECIES.LoopBound(a.Length);
            res += DotProductBody(a, b, i);
        }

        // scalar tail
        for (; i < a.Length; i++)
        {
            res = Fma(a[i], b[i], res);
        }

        return res;
    }

    /// <summary>
    /// vectorized float dot product body
    /// </summary>
    private float DotProductBody(float[] a, float[] b, int limit)
    {
        int i = 0;
        // vector loop is unrolled 4x (4 accumulators in parallel)
        // we don't know how many the cpu can do at once, some can do 2, some 4
        FloatVector acc1 = FloatVector.Zero(FLOAT_SPECIES);
        FloatVector acc2 = FloatVector.Zero(FLOAT_SPECIES);
        FloatVector acc3 = FloatVector.Zero(FLOAT_SPECIES);
        FloatVector acc4 = FloatVector.Zero(FLOAT_SPECIES);
        int unrolledLimit = limit - 3 * FLOAT_SPECIES.length();
        for (; i < unrolledLimit; i += 4 * FLOAT_SPECIES.length())
        {
            // one
            FloatVector va = FloatVector.FromArray(FLOAT_SPECIES, a, i);
            FloatVector vb = FloatVector.FromArray(FLOAT_SPECIES, b, i);
            acc1 = Fma(va, vb, acc1);
            // two
            FloatVector vc = FloatVector.FromArray(FLOAT_SPECIES, a, i + FLOAT_SPECIES.length());
            FloatVector vd = FloatVector.FromArray(FLOAT_SPECIES, b, i + FLOAT_SPECIES.length());
            acc2 = Fma(vc, vd, acc2);
            // three
            FloatVector ve = FloatVector.FromArray(FLOAT_SPECIES, a, i + 2 * FLOAT_SPECIES.length());
            FloatVector vf = FloatVector.FromArray(FLOAT_SPECIES, b, i + 2 * FLOAT_SPECIES.length());
            acc3 = Fma(ve, vf, acc3);
            // four
            FloatVector vg = FloatVector.FromArray(FLOAT_SPECIES, a, i + 3 * FLOAT_SPECIES.length());
            FloatVector vh = FloatVector.FromArray(FLOAT_SPECIES, b, i + 3 * FLOAT_SPECIES.length());
            acc4 = Fma(vg, vh, acc4);
        }

        // vector tail: less scalar computations for unaligned sizes, esp with big vector sizes
        for (; i < limit; i += FLOAT_SPECIES.length())
        {
            FloatVector va = FloatVector.FromArray(FLOAT_SPECIES, a, i);
            FloatVector vb = FloatVector.FromArray(FLOAT_SPECIES, b, i);
            acc1 = Fma(va, vb, acc1);
        }

        // reduce
        FloatVector res1 = acc1.Add(acc2);
        FloatVector res2 = acc3.Add(acc4);
        return res1.Add(res2).ReduceLanes(ADD);
    }

    public float Cosine(float[] a, float[] b)
    {
        int i = 0;
        float sum = 0;
        float norm1 = 0;
        float norm2 = 0;
        // if the array size is large (> 2x platform vector size), its worth the overhead to vectorize
        if (a.Length > 2 * FLOAT_SPECIES.length())
        {
            i += FLOAT_SPECIES.LoopBound(a.Length);
            float[] ret = CosineBody(a, b, i);
            sum += ret[0];
            norm1 += ret[1];
            norm2 += ret[2];
        }

        // scalar tail
        for (; i < a.Length; i++)
        {
            sum = Fma(a[i], b[i], sum);
            norm1 = Fma(a[i], a[i], norm1);
            norm2 = Fma(b[i], b[i], norm2);
        }

        return (float)((sum / Math.Sqrt((double)(norm1) * (double)(norm2))));
    }

    /// <summary>
    /// vectorized cosine body
    /// </summary>
    private float[] CosineBody(float[] a, float[] b, int limit)
    {
        int i = 0;
        // vector loop is unrolled 2x (2 accumulators in parallel)
        // each iteration has 3 FMAs, so its a lot already, no need to unroll more
        FloatVector sum1 = FloatVector.Zero(FLOAT_SPECIES);
        FloatVector sum2 = FloatVector.Zero(FLOAT_SPECIES);
        FloatVector norm1_1 = FloatVector.Zero(FLOAT_SPECIES);
        FloatVector norm1_2 = FloatVector.Zero(FLOAT_SPECIES);
        FloatVector norm2_1 = FloatVector.Zero(FLOAT_SPECIES);
        FloatVector norm2_2 = FloatVector.Zero(FLOAT_SPECIES);
        int unrolledLimit = limit - FLOAT_SPECIES.length();
        for (; i < unrolledLimit; i += 2 * FLOAT_SPECIES.length())
        {
            // one
            FloatVector va = FloatVector.FromArray(FLOAT_SPECIES, a, i);
            FloatVector vb = FloatVector.FromArray(FLOAT_SPECIES, b, i);
            sum1 = Fma(va, vb, sum1);
            norm1_1 = Fma(va, va, norm1_1);
            norm2_1 = Fma(vb, vb, norm2_1);
            // two
            FloatVector vc = FloatVector.FromArray(FLOAT_SPECIES, a, i + FLOAT_SPECIES.length());
            FloatVector vd = FloatVector.FromArray(FLOAT_SPECIES, b, i + FLOAT_SPECIES.length());
            sum2 = Fma(vc, vd, sum2);
            norm1_2 = Fma(vc, vc, norm1_2);
            norm2_2 = Fma(vd, vd, norm2_2);
        }

        // vector tail: less scalar computations for unaligned sizes, esp with big vector sizes
        for (; i < limit; i += FLOAT_SPECIES.length())
        {
            FloatVector va = FloatVector.FromArray(FLOAT_SPECIES, a, i);
            FloatVector vb = FloatVector.FromArray(FLOAT_SPECIES, b, i);
            sum1 = Fma(va, vb, sum1);
            norm1_1 = Fma(va, va, norm1_1);
            norm2_1 = Fma(vb, vb, norm2_1);
        }

        return new float[]
        {
            sum1.Add(sum2).ReduceLanes(ADD),
            norm1_1.Add(norm1_2).ReduceLanes(ADD),
            norm2_1.Add(norm2_2).ReduceLanes(ADD)
        };
    }

    public float SquareDistance(float[] a, float[] b)
    {
        int i = 0;
        float res = 0;
        // if the array size is large (> 2x platform vector size), its worth the overhead to vectorize
        if (a.Length > 2 * FLOAT_SPECIES.length())
        {
            i += FLOAT_SPECIES.LoopBound(a.Length);
            res += SquareDistanceBody(a, b, i);
        }

        // scalar tail
        for (; i < a.Length; i++)
        {
            float diff = a[i] - b[i];
            res = Fma(diff, diff, res);
        }

        return res;
    }

    /// <summary>
    /// vectorized square distance body
    /// </summary>
    private float SquareDistanceBody(float[] a, float[] b, int limit)
    {
        int i = 0;
        // vector loop is unrolled 4x (4 accumulators in parallel)
        // we don't know how many the cpu can do at once, some can do 2, some 4
        FloatVector acc1 = FloatVector.Zero(FLOAT_SPECIES);
        FloatVector acc2 = FloatVector.Zero(FLOAT_SPECIES);
        FloatVector acc3 = FloatVector.Zero(FLOAT_SPECIES);
        FloatVector acc4 = FloatVector.Zero(FLOAT_SPECIES);
        int unrolledLimit = limit - 3 * FLOAT_SPECIES.length();
        for (; i < unrolledLimit; i += 4 * FLOAT_SPECIES.length())
        {
            // one
            FloatVector va = FloatVector.FromArray(FLOAT_SPECIES, a, i);
            FloatVector vb = FloatVector.FromArray(FLOAT_SPECIES, b, i);
            FloatVector diff1 = va.Sub(vb);
            acc1 = Fma(diff1, diff1, acc1);
            // two
            FloatVector vc = FloatVector.FromArray(FLOAT_SPECIES, a, i + FLOAT_SPECIES.length());
            FloatVector vd = FloatVector.FromArray(FLOAT_SPECIES, b, i + FLOAT_SPECIES.length());
            FloatVector diff2 = vc.Sub(vd);
            acc2 = Fma(diff2, diff2, acc2);
            // three
            FloatVector ve = FloatVector.FromArray(FLOAT_SPECIES, a, i + 2 * FLOAT_SPECIES.length());
            FloatVector vf = FloatVector.FromArray(FLOAT_SPECIES, b, i + 2 * FLOAT_SPECIES.length());
            FloatVector diff3 = ve.Sub(vf);
            acc3 = Fma(diff3, diff3, acc3);
            // four
            FloatVector vg = FloatVector.FromArray(FLOAT_SPECIES, a, i + 3 * FLOAT_SPECIES.length());
            FloatVector vh = FloatVector.FromArray(FLOAT_SPECIES, b, i + 3 * FLOAT_SPECIES.length());
            FloatVector diff4 = vg.Sub(vh);
            acc4 = Fma(diff4, diff4, acc4);
        }

        // vector tail: less scalar computations for unaligned sizes, esp with big vector sizes
        for (; i < limit; i += FLOAT_SPECIES.length())
        {
            FloatVector va = FloatVector.FromArray(FLOAT_SPECIES, a, i);
            FloatVector vb = FloatVector.FromArray(FLOAT_SPECIES, b, i);
            FloatVector diff = va.Sub(vb);
            acc1 = Fma(diff, diff, acc1);
        }

        // reduce
        FloatVector res1 = acc1.Add(acc2);
        FloatVector res2 = acc3.Add(acc4);
        return res1.Add(res2).ReduceLanes(ADD);
    }

    public int DotProduct(byte[] a, byte[] b)
    {
        return DotProduct(MemorySegment.OfArray(a), MemorySegment.OfArray(b));
    }

    public static int DotProduct(MemorySegment a, MemorySegment b)
    {
        if (!(a.ByteSize() == b.ByteSize()))
            Debug.Fail("a.ByteSize()==b.ByteSize()");
        int i = 0;
        int res = 0;
        // only vectorize if we'll at least enter the loop a single time, and we have at least 128-bit
        // vectors (256-bit on intel to dodge performance landmines)
        if (a.ByteSize() >= 16 && PanamaVectorConstants.HAS_FAST_INTEGER_VECTORS)
        {
            // compute vectorized dot product consistent with VPDPBUSD instruction
            if (VECTOR_BITSIZE >= 512)
            {
                i += BYTE_SPECIES.LoopBound(a.ByteSize());
                res += DotProductBody512(a, b, i);
            }
            else if (VECTOR_BITSIZE == 256)
            {
                i += BYTE_SPECIES.LoopBound(a.ByteSize());
                res += DotProductBody256(a, b, i);
            }
            else
            {
                // tricky: we don't have SPECIES_32, so we workaround with "overlapping read"
                i += ByteVector.SPECIES_64.LoopBound(a.ByteSize() - ByteVector.SPECIES_64.Length());
                res += DotProductBody128(a, b, i);
            }
        }

        // scalar tail
        for (; i < a.ByteSize(); i++)
        {
            res += b.Get(JAVA_BYTE, i) * a.Get(JAVA_BYTE, i);
        }

        return res;
    }

    /// <summary>
    /// vectorized dot product body (512 bit vectors)
    /// </summary>
    private static int DotProductBody512(MemorySegment a, MemorySegment b, int limit)
    {
        IntVector acc = IntVector.Zero(INT_SPECIES);
        for (int i = 0; i < limit; i += BYTE_SPECIES.length())
        {
            ByteVector va8 = ByteVector.FromMemorySegment(BYTE_SPECIES, a, i, LITTLE_ENDIAN);
            ByteVector vb8 = ByteVector.FromMemorySegment(BYTE_SPECIES, b, i, LITTLE_ENDIAN);
            // 16-bit multiply: avoid AVX-512 heavy multiply on zmm
            Vector<short> va16 = va8.ConvertShape(B2S, SHORT_SPECIES, 0);
            Vector<short> vb16 = vb8.ConvertShape(B2S, SHORT_SPECIES, 0);
            Vector<short> prod16 = va16.Mul(vb16);
            // 32-bit add
            Vector<int> prod32 = prod16.ConvertShape(S2I, INT_SPECIES, 0);
            acc = acc.Add(prod32);
        }

        // reduce
        return acc.ReduceLanes(ADD);
    }

    /// <summary>
    /// vectorized dot product body (256 bit vectors)
    /// </summary>
    private static int DotProductBody256(MemorySegment a, MemorySegment b, int limit)
    {
        IntVector acc = IntVector.Zero(IntVector.SPECIES_256);
        for (int i = 0; i < limit; i += ByteVector.SPECIES_64.Length())
        {
            ByteVector va8 = ByteVector.FromMemorySegment(ByteVector.SPECIES_64, a, i, LITTLE_ENDIAN);
            ByteVector vb8 = ByteVector.FromMemorySegment(ByteVector.SPECIES_64, b, i, LITTLE_ENDIAN);
            // 32-bit multiply and add into accumulator
            Vector<int> va32 = va8.ConvertShape(B2I, IntVector.SPECIES_256, 0);
            Vector<int> vb32 = vb8.ConvertShape(B2I, IntVector.SPECIES_256, 0);
            acc = acc.Add(va32.Mul(vb32));
        }

        // reduce
        return acc.ReduceLanes(ADD);
    }

    /// <summary>
    /// vectorized dot product body (128 bit vectors)
    /// </summary>
    private static int DotProductBody128(MemorySegment a, MemorySegment b, int limit)
    {
        IntVector acc = IntVector.Zero(IntVector.SPECIES_128);
        // 4 bytes at a time (re-loading half the vector each time!)
        for (int i = 0; i < limit; i += ByteVector.SPECIES_64.Length() >> 1)
        {
            // load 8 bytes
            ByteVector va8 = ByteVector.FromMemorySegment(ByteVector.SPECIES_64, a, i, LITTLE_ENDIAN);
            ByteVector vb8 = ByteVector.FromMemorySegment(ByteVector.SPECIES_64, b, i, LITTLE_ENDIAN);
            // process first "half" only: 16-bit multiply
            Vector<short> va16 = va8.Convert(B2S, 0);
            Vector<short> vb16 = vb8.Convert(B2S, 0);
            Vector<short> prod16 = va16.Mul(vb16);
            // 32-bit add
            acc = acc.Add(prod16.ConvertShape(S2I, IntVector.SPECIES_128, 0));
        }

        // reduce
        return acc.ReduceLanes(ADD);
    }

    public int Int4DotProduct(byte[] a, bool apacked, byte[] b, bool bpacked)
    {
        if (!((apacked && bpacked) == false))
            Debug.Fail("(apacked&&bpacked)==false");
        int i = 0;
        int res = 0;
        if (apacked || bpacked)
        {
            byte[] packed = apacked ? a : b;
            byte[] unpacked = apacked ? b : a;
            if (packed.Length >= 32)
            {
                if (VECTOR_BITSIZE >= 512)
                {
                    i += ByteVector.SPECIES_256.LoopBound(packed.Length);
                    res += DotProductBody512Int4Packed(unpacked, packed, i);
                }
                else if (VECTOR_BITSIZE == 256)
                {
                    i += ByteVector.SPECIES_128.LoopBound(packed.Length);
                    res += DotProductBody256Int4Packed(unpacked, packed, i);
                }
                else if (PanamaVectorConstants.HAS_FAST_INTEGER_VECTORS)
                {
                    i += ByteVector.SPECIES_64.LoopBound(packed.Length);
                    res += DotProductBody128Int4Packed(unpacked, packed, i);
                }
            }

            // scalar tail
            for (; i < packed.Length; i++)
            {
                byte packedByte = packed[i];
                byte unpacked1 = unpacked[i];
                byte unpacked2 = unpacked[i + packed.Length];
                res += (packedByte & 0x0F) * unpacked2;
                res += ((packedByte & 0xFF) >> 4) * unpacked1;
            }
        }
        else
        {
            if (VECTOR_BITSIZE >= 512 || VECTOR_BITSIZE == 256)
            {
                return DotProduct(a, b);
            }
            else if (a.Length >= 32 && PanamaVectorConstants.HAS_FAST_INTEGER_VECTORS)
            {
                i += ByteVector.SPECIES_128.LoopBound(a.Length);
                res += Int4DotProductBody128(a, b, i);
            }

            // scalar tail
            for (; i < a.Length; i++)
            {
                res += b[i] * a[i];
            }
        }

        return res;
    }

    private int DotProductBody512Int4Packed(byte[] unpacked, byte[] packed, int limit)
    {
        int sum = 0;
        // iterate in chunks of 1024 items to ensure we don't overflow the short accumulator
        for (int i = 0; i < limit; i += 4096)
        {
            ShortVector acc0 = ShortVector.Zero(ShortVector.SPECIES_512);
            ShortVector acc1 = ShortVector.Zero(ShortVector.SPECIES_512);
            int innerLimit = Math.Min(limit - i, 4096);
            for (int j = 0; j < innerLimit; j += ByteVector.SPECIES_256.Length())
            {
                // packed
                var vb8 = ByteVector.FromArray(ByteVector.SPECIES_256, packed, i + j);
                // unpacked
                var va8 = ByteVector.FromArray(ByteVector.SPECIES_256, unpacked, i + j + packed.Length);
                // upper
                ByteVector prod8 = vb8.And((byte)(0x0F)).Mul(va8);
                Vector<short> prod16 = prod8.ConvertShape(ZERO_EXTEND_B2S, ShortVector.SPECIES_512, 0);
                acc0 = acc0.Add(prod16);
                // lower
                ByteVector vc8 = ByteVector.FromArray(ByteVector.SPECIES_256, unpacked, i + j);
                ByteVector prod8a = vb8.Lanewise(LSHR, 4).Mul(vc8);
                Vector<short> prod16a = prod8a.ConvertShape(ZERO_EXTEND_B2S, ShortVector.SPECIES_512, 0);
                acc1 = acc1.Add(prod16a);
            }

            IntVector intAcc0 = acc0.ConvertShape(S2I, IntVector.SPECIES_512, 0).ReinterpretAsInts();
            IntVector intAcc1 = acc0.ConvertShape(S2I, IntVector.SPECIES_512, 1).ReinterpretAsInts();
            IntVector intAcc2 = acc1.ConvertShape(S2I, IntVector.SPECIES_512, 0).ReinterpretAsInts();
            IntVector intAcc3 = acc1.ConvertShape(S2I, IntVector.SPECIES_512, 1).ReinterpretAsInts();
            sum += intAcc0.Add(intAcc1).Add(intAcc2).Add(intAcc3).ReduceLanes(ADD);
        }

        return sum;
    }

    private int DotProductBody256Int4Packed(byte[] unpacked, byte[] packed, int limit)
    {
        int sum = 0;
        // iterate in chunks of 1024 items to ensure we don't overflow the short accumulator
        for (int i = 0; i < limit; i += 2048)
        {
            ShortVector acc0 = ShortVector.Zero(ShortVector.SPECIES_256);
            ShortVector acc1 = ShortVector.Zero(ShortVector.SPECIES_256);
            int innerLimit = Math.Min(limit - i, 2048);
            for (int j = 0; j < innerLimit; j += ByteVector.SPECIES_128.Length())
            {
                // packed
                var vb8 = ByteVector.FromArray(ByteVector.SPECIES_128, packed, i + j);
                // unpacked
                var va8 = ByteVector.FromArray(ByteVector.SPECIES_128, unpacked, i + j + packed.Length);
                // upper
                ByteVector prod8 = vb8.And((byte)(0x0F)).Mul(va8);
                Vector<short> prod16 = prod8.ConvertShape(ZERO_EXTEND_B2S, ShortVector.SPECIES_256, 0);
                acc0 = acc0.Add(prod16);
                // lower
                ByteVector vc8 = ByteVector.FromArray(ByteVector.SPECIES_128, unpacked, i + j);
                ByteVector prod8a = vb8.Lanewise(LSHR, 4).Mul(vc8);
                Vector<short> prod16a = prod8a.ConvertShape(ZERO_EXTEND_B2S, ShortVector.SPECIES_256, 0);
                acc1 = acc1.Add(prod16a);
            }

            IntVector intAcc0 = acc0.ConvertShape(S2I, IntVector.SPECIES_256, 0).ReinterpretAsInts();
            IntVector intAcc1 = acc0.ConvertShape(S2I, IntVector.SPECIES_256, 1).ReinterpretAsInts();
            IntVector intAcc2 = acc1.ConvertShape(S2I, IntVector.SPECIES_256, 0).ReinterpretAsInts();
            IntVector intAcc3 = acc1.ConvertShape(S2I, IntVector.SPECIES_256, 1).ReinterpretAsInts();
            sum += intAcc0.Add(intAcc1).Add(intAcc2).Add(intAcc3).ReduceLanes(ADD);
        }

        return sum;
    }

    /// <summary>
    /// vectorized dot product body (128 bit vectors)
    /// </summary>
    private int DotProductBody128Int4Packed(byte[] unpacked, byte[] packed, int limit)
    {
        int sum = 0;
        // iterate in chunks of 1024 items to ensure we don't overflow the short accumulator
        for (int i = 0; i < limit; i += 1024)
        {
            ShortVector acc0 = ShortVector.Zero(ShortVector.SPECIES_128);
            ShortVector acc1 = ShortVector.Zero(ShortVector.SPECIES_128);
            int innerLimit = Math.Min(limit - i, 1024);
            for (int j = 0; j < innerLimit; j += ByteVector.SPECIES_64.Length())
            {
                // packed
                ByteVector vb8 = ByteVector.FromArray(ByteVector.SPECIES_64, packed, i + j);
                // unpacked
                ByteVector va8 = ByteVector.FromArray(ByteVector.SPECIES_64, unpacked, i + j + packed.Length);
                // upper
                ByteVector prod8 = vb8.And((byte)(0x0F)).Mul(va8);
                ShortVector prod16 = prod8.ConvertShape(B2S, ShortVector.SPECIES_128, 0).ReinterpretAsShorts();
                acc0 = acc0.Add(prod16.And((short)(0xFF)));
                // lower
                va8 = ByteVector.FromArray(ByteVector.SPECIES_64, unpacked, i + j);
                prod8 = vb8.Lanewise(LSHR, 4).Mul(va8);
                prod16 = prod8.ConvertShape(B2S, ShortVector.SPECIES_128, 0).ReinterpretAsShorts();
                acc1 = acc1.Add(prod16.And((short)(0xFF)));
            }

            IntVector intAcc0 = acc0.ConvertShape(S2I, IntVector.SPECIES_128, 0).ReinterpretAsInts();
            IntVector intAcc1 = acc0.ConvertShape(S2I, IntVector.SPECIES_128, 1).ReinterpretAsInts();
            IntVector intAcc2 = acc1.ConvertShape(S2I, IntVector.SPECIES_128, 0).ReinterpretAsInts();
            IntVector intAcc3 = acc1.ConvertShape(S2I, IntVector.SPECIES_128, 1).ReinterpretAsInts();
            sum += intAcc0.Add(intAcc1).Add(intAcc2).Add(intAcc3).ReduceLanes(ADD);
        }

        return sum;
    }

    private int Int4DotProductBody128(byte[] a, byte[] b, int limit)
    {
        int sum = 0;
        // iterate in chunks of 1024 items to ensure we don't overflow the short accumulator
        for (int i = 0; i < limit; i += 1024)
        {
            ShortVector acc0 = ShortVector.Zero(ShortVector.SPECIES_128);
            ShortVector acc1 = ShortVector.Zero(ShortVector.SPECIES_128);
            int innerLimit = Math.Min(limit - i, 1024);
            for (int j = 0; j < innerLimit; j += ByteVector.SPECIES_128.Length())
            {
                ByteVector va8 = ByteVector.FromArray(ByteVector.SPECIES_64, a, i + j);
                ByteVector vb8 = ByteVector.FromArray(ByteVector.SPECIES_64, b, i + j);
                ByteVector prod8 = va8.Mul(vb8);
                ShortVector prod16 = prod8.ConvertShape(B2S, ShortVector.SPECIES_128, 0).ReinterpretAsShorts();
                acc0 = acc0.Add(prod16.And((short)(0xFF)));
                va8 = ByteVector.FromArray(ByteVector.SPECIES_64, a, i + j + 8);
                vb8 = ByteVector.FromArray(ByteVector.SPECIES_64, b, i + j + 8);
                prod8 = va8.Mul(vb8);
                prod16 = prod8.ConvertShape(B2S, ShortVector.SPECIES_128, 0).ReinterpretAsShorts();
                acc1 = acc1.Add(prod16.And((short)(0xFF)));
            }

            IntVector intAcc0 = acc0.ConvertShape(S2I, IntVector.SPECIES_128, 0).ReinterpretAsInts();
            IntVector intAcc1 = acc0.ConvertShape(S2I, IntVector.SPECIES_128, 1).ReinterpretAsInts();
            IntVector intAcc2 = acc1.ConvertShape(S2I, IntVector.SPECIES_128, 0).ReinterpretAsInts();
            IntVector intAcc3 = acc1.ConvertShape(S2I, IntVector.SPECIES_128, 1).ReinterpretAsInts();
            sum += intAcc0.Add(intAcc1).Add(intAcc2).Add(intAcc3).ReduceLanes(ADD);
        }

        return sum;
    }

    public float Cosine(byte[] a, byte[] b)
    {
        return Cosine(MemorySegment.OfArray(a), MemorySegment.OfArray(b));
    }

    public static float Cosine(MemorySegment a, MemorySegment b)
    {
        int i = 0;
        int sum = 0;
        int norm1 = 0;
        int norm2 = 0;
        // only vectorize if we'll at least enter the loop a single time, and we have at least 128-bit
        // vectors (256-bit on intel to dodge performance landmines)
        if (a.ByteSize() >= 16 && PanamaVectorConstants.HAS_FAST_INTEGER_VECTORS)
        {
            float[] ret;
            if (VECTOR_BITSIZE >= 512)
            {
                i += BYTE_SPECIES.LoopBound((int)(a.ByteSize()));
                ret = CosineBody512(a, b, i);
            }
            else if (VECTOR_BITSIZE == 256)
            {
                i += BYTE_SPECIES.LoopBound((int)(a.ByteSize()));
                ret = CosineBody256(a, b, i);
            }
            else
            {
                // tricky: we don't have SPECIES_32, so we workaround with "overlapping read"
                i += ByteVector.SPECIES_64.LoopBound(a.ByteSize() - ByteVector.SPECIES_64.Length());
                ret = CosineBody128(a, b, i);
            }

            sum += ret[0];
            norm1 += ret[1];
            norm2 += ret[2];
        }

        // scalar tail
        for (; i < a.ByteSize(); i++)
        {
            byte elem1 = a.Get(JAVA_BYTE, i);
            byte elem2 = b.Get(JAVA_BYTE, i);
            sum += elem1 * elem2;
            norm1 += elem1 * elem1;
            norm2 += elem2 * elem2;
        }

        return (float)((sum / Math.Sqrt((double)(norm1) * (double)(norm2))));
    }

    /// <summary>
    /// vectorized cosine body (512 bit vectors)
    /// </summary>
    private static float[] CosineBody512(MemorySegment a, MemorySegment b, int limit)
    {
        IntVector accSum = IntVector.Zero(INT_SPECIES);
        IntVector accNorm1 = IntVector.Zero(INT_SPECIES);
        IntVector accNorm2 = IntVector.Zero(INT_SPECIES);
        for (int i = 0; i < limit; i += BYTE_SPECIES.length())
        {
            ByteVector va8 = ByteVector.FromMemorySegment(BYTE_SPECIES, a, i, LITTLE_ENDIAN);
            ByteVector vb8 = ByteVector.FromMemorySegment(BYTE_SPECIES, b, i, LITTLE_ENDIAN);
            // 16-bit multiply: avoid AVX-512 heavy multiply on zmm
            Vector<short> va16 = va8.ConvertShape(B2S, SHORT_SPECIES, 0);
            Vector<short> vb16 = vb8.ConvertShape(B2S, SHORT_SPECIES, 0);
            Vector<short> norm1_16 = va16.Mul(va16);
            Vector<short> norm2_16 = vb16.Mul(vb16);
            Vector<short> prod16 = va16.Mul(vb16);
            // sum into accumulators: 32-bit add
            Vector<int> norm1_32 = norm1_16.ConvertShape(S2I, INT_SPECIES, 0);
            Vector<int> norm2_32 = norm2_16.ConvertShape(S2I, INT_SPECIES, 0);
            Vector<int> prod32 = prod16.ConvertShape(S2I, INT_SPECIES, 0);
            accNorm1 = accNorm1.Add(norm1_32);
            accNorm2 = accNorm2.Add(norm2_32);
            accSum = accSum.Add(prod32);
        }

        // reduce
        return new float[]
        {
            accSum.ReduceLanes(ADD),
            accNorm1.ReduceLanes(ADD),
            accNorm2.ReduceLanes(ADD)
        };
    }

    /// <summary>
    /// vectorized cosine body (256 bit vectors)
    /// </summary>
    private static float[] CosineBody256(MemorySegment a, MemorySegment b, int limit)
    {
        IntVector accSum = IntVector.Zero(IntVector.SPECIES_256);
        IntVector accNorm1 = IntVector.Zero(IntVector.SPECIES_256);
        IntVector accNorm2 = IntVector.Zero(IntVector.SPECIES_256);
        for (int i = 0; i < limit; i += ByteVector.SPECIES_64.Length())
        {
            ByteVector va8 = ByteVector.FromMemorySegment(ByteVector.SPECIES_64, a, i, LITTLE_ENDIAN);
            ByteVector vb8 = ByteVector.FromMemorySegment(ByteVector.SPECIES_64, b, i, LITTLE_ENDIAN);
            // 16-bit multiply, and add into accumulators
            Vector<int> va32 = va8.ConvertShape(B2I, IntVector.SPECIES_256, 0);
            Vector<int> vb32 = vb8.ConvertShape(B2I, IntVector.SPECIES_256, 0);
            Vector<int> norm1_32 = va32.Mul(va32);
            Vector<int> norm2_32 = vb32.Mul(vb32);
            Vector<int> prod32 = va32.Mul(vb32);
            accNorm1 = accNorm1.Add(norm1_32);
            accNorm2 = accNorm2.Add(norm2_32);
            accSum = accSum.Add(prod32);
        }

        // reduce
        return new float[]
        {
            accSum.ReduceLanes(ADD),
            accNorm1.ReduceLanes(ADD),
            accNorm2.ReduceLanes(ADD)
        };
    }

    /// <summary>
    /// vectorized cosine body (128 bit vectors)
    /// </summary>
    private static float[] CosineBody128(MemorySegment a, MemorySegment b, int limit)
    {
        IntVector accSum = IntVector.Zero(IntVector.SPECIES_128);
        IntVector accNorm1 = IntVector.Zero(IntVector.SPECIES_128);
        IntVector accNorm2 = IntVector.Zero(IntVector.SPECIES_128);
        for (int i = 0; i < limit; i += ByteVector.SPECIES_64.Length() >> 1)
        {
            ByteVector va8 = ByteVector.FromMemorySegment(ByteVector.SPECIES_64, a, i, LITTLE_ENDIAN);
            ByteVector vb8 = ByteVector.FromMemorySegment(ByteVector.SPECIES_64, b, i, LITTLE_ENDIAN);
            // process first half only: 16-bit multiply
            Vector<short> va16 = va8.Convert(B2S, 0);
            Vector<short> vb16 = vb8.Convert(B2S, 0);
            Vector<short> norm1_16 = va16.Mul(va16);
            Vector<short> norm2_16 = vb16.Mul(vb16);
            Vector<short> prod16 = va16.Mul(vb16);
            // sum into accumulators: 32-bit add
            accNorm1 = accNorm1.Add(norm1_16.ConvertShape(S2I, IntVector.SPECIES_128, 0));
            accNorm2 = accNorm2.Add(norm2_16.ConvertShape(S2I, IntVector.SPECIES_128, 0));
            accSum = accSum.Add(prod16.ConvertShape(S2I, IntVector.SPECIES_128, 0));
        }

        // reduce
        return new float[]
        {
            accSum.ReduceLanes(ADD),
            accNorm1.ReduceLanes(ADD),
            accNorm2.ReduceLanes(ADD)
        };
    }

    public int SquareDistance(byte[] a, byte[] b)
    {
        return SquareDistance(MemorySegment.OfArray(a), MemorySegment.OfArray(b));
    }

    public static int SquareDistance(MemorySegment a, MemorySegment b)
    {
        if (!(a.ByteSize() == b.ByteSize()))
            Debug.Fail("a.ByteSize()==b.ByteSize()");
        int i = 0;
        int res = 0;
        // only vectorize if we'll at least enter the loop a single time, and we have at least 128-bit
        // vectors (256-bit on intel to dodge performance landmines)
        if (a.ByteSize() >= 16 && PanamaVectorConstants.HAS_FAST_INTEGER_VECTORS)
        {
            if (VECTOR_BITSIZE >= 256)
            {
                i += BYTE_SPECIES.LoopBound((int)(a.ByteSize()));
                res += SquareDistanceBody256(a, b, i);
            }
            else
            {
                i += ByteVector.SPECIES_64.LoopBound((int)(a.ByteSize()));
                res += SquareDistanceBody128(a, b, i);
            }
        }

        // scalar tail
        for (; i < a.ByteSize(); i++)
        {
            int diff = a.Get(JAVA_BYTE, i) - b.Get(JAVA_BYTE, i);
            res += diff * diff;
        }

        return res;
    }

    /// <summary>
    /// vectorized square distance body (256+ bit vectors)
    /// </summary>
    private static int SquareDistanceBody256(MemorySegment a, MemorySegment b, int limit)
    {
        IntVector acc = IntVector.Zero(INT_SPECIES);
        for (int i = 0; i < limit; i += BYTE_SPECIES.length())
        {
            ByteVector va8 = ByteVector.FromMemorySegment(BYTE_SPECIES, a, i, LITTLE_ENDIAN);
            ByteVector vb8 = ByteVector.FromMemorySegment(BYTE_SPECIES, b, i, LITTLE_ENDIAN);
            // 32-bit sub, multiply, and add into accumulators
            // TODO: uses AVX-512 heavy multiply on zmm, should we just use 256-bit vectors on AVX-512?
            Vector<int> va32 = va8.ConvertShape(B2I, INT_SPECIES, 0);
            Vector<int> vb32 = vb8.ConvertShape(B2I, INT_SPECIES, 0);
            Vector<int> diff32 = va32.Sub(vb32);
            acc = acc.Add(diff32.Mul(diff32));
        }

        // reduce
        return acc.ReduceLanes(ADD);
    }

    /// <summary>
    /// vectorized square distance body (128 bit vectors)
    /// </summary>
    private static int SquareDistanceBody128(MemorySegment a, MemorySegment b, int limit)
    {
        // 128-bit implementation, which must "split up" vectors due to widening conversions
        // it doesn't help to do the overlapping read trick, due to 32-bit multiply in the formula
        IntVector acc1 = IntVector.Zero(IntVector.SPECIES_128);
        IntVector acc2 = IntVector.Zero(IntVector.SPECIES_128);
        for (int i = 0; i < limit; i += ByteVector.SPECIES_64.Length())
        {
            ByteVector va8 = ByteVector.FromMemorySegment(ByteVector.SPECIES_64, a, i, LITTLE_ENDIAN);
            ByteVector vb8 = ByteVector.FromMemorySegment(ByteVector.SPECIES_64, b, i, LITTLE_ENDIAN);
            // 16-bit sub
            Vector<short> va16 = va8.ConvertShape(B2S, ShortVector.SPECIES_128, 0);
            Vector<short> vb16 = vb8.ConvertShape(B2S, ShortVector.SPECIES_128, 0);
            Vector<short> diff16 = va16.Sub(vb16);
            // 32-bit multiply and add into accumulators
            Vector<int> diff32_1 = diff16.ConvertShape(S2I, IntVector.SPECIES_128, 0);
            Vector<int> diff32_2 = diff16.ConvertShape(S2I, IntVector.SPECIES_128, 1);
            acc1 = acc1.Add(diff32_1.Mul(diff32_1));
            acc2 = acc2.Add(diff32_2.Mul(diff32_2));
        }

        // reduce
        return acc1.Add(acc2).ReduceLanes(ADD);
    }
}