using static Lucene.Util.VectorUtil;
using Lucene.Util;
using static ValueLayout;
using static VectorOperators;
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

namespace Lucene.Internal.Vectorization;

/// <summary>
/// <para>
/// VectorUtil methods implemented with Panama incubating vector API.
/// </para>
/// <para>
/// Supports two system properties for correctness testing purposes only:
/// </para>
/// <list type="bullet">
/// <item><description>tests.vectorsize (int)</description></item>
/// </list>
/// <para>
/// Setting these properties will make this code run EXTREMELY slow!
/// </para>
/// </summary>
internal sealed class PanamaVectorUtilSupport : IVectorUtilSupport
{
    // preferred vector sizes, which can be altered for testing
    private static readonly VectorSpecies<float> FloatSpecies;
    private static readonly VectorSpecies<double> DoubleSpecies = PanamaVectorConstants.PreferredDoubleSpecies;
    // This create a vector species which we make sure have exact half bits of DoubleSpecies
    private static readonly VectorSpecies<int> IntForDoubleSpecies = VectorSpecies.Of(typeof(int), VectorShape.ForBitSize(DoubleSpecies.VectorBitSize() / 2));
    private static readonly VectorSpecies<int> IntSpecies = PanamaVectorConstants.PrererredIntSpecies;
    private static readonly VectorSpecies<byte> ByteSpecies;
    private static readonly VectorSpecies<short> ShortSpecies;
    private static readonly VectorSpecies<byte> ByteSpecies128 = ByteVector.SPECIES_128;
    private static readonly VectorSpecies<byte> ByteSpecies256 = ByteVector.SPECIES_256;
    internal static readonly int VectorBitsize;
    static PanamaVectorUtilSupport()
    {
        VectorBitsize = PanamaVectorConstants.PreferredVectorBitsize;
        FloatSpecies = IntSpecies.WithLanes<float>(typeof(float));
        // compute BYTE/SHORT sizes relative to preferred integer vector size
        if (VectorBitsize >= 256)
        {
            ByteSpecies = ByteVector.SPECIES_MAX.WithShape(VectorShape.ForBitSize(VectorBitsize >> 2));
            ShortSpecies = ShortVector.SPECIES_MAX.WithShape(VectorShape.ForBitSize(VectorBitsize >> 1));
        }
        else
        {
            ByteSpecies = null;
            ShortSpecies = null;
        }
    }

    // the way FMA should work! if available use it, otherwise fall back to mul/add
    [SuppressForbidden(reason: "Uses FMA only where fast and carefully contained")]
    internal static FloatVector Fma(FloatVector a, FloatVector b, FloatVector c)
    {
        if (Constants.HasFastVectorFma)
        {
            return a.Fma(b, c);
        }
        else
        {
            return a.Mul(b).Add(c);
        }
    }

    [SuppressForbidden(reason: "Uses FMA only where fast and carefully contained")]
    internal static float Fma(float a, float b, float c)
    {
        if (Constants.HasFastScalarFma)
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
        int i = 0;
        float res = 0;
        // if the array size is large (> 2x platform vector size), it's worth the overhead to vectorize
        if (a.Length > 2 * FloatSpecies.Length)
        {
            i += FloatSpecies.LoopBound(a.Length);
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
        FloatVector acc1 = FloatVector.Zero(FloatSpecies);
        FloatVector acc2 = FloatVector.Zero(FloatSpecies);
        FloatVector acc3 = FloatVector.Zero(FloatSpecies);
        FloatVector acc4 = FloatVector.Zero(FloatSpecies);
        int unrolledLimit = limit - 3 * FloatSpecies.Length;
        for (; i < unrolledLimit; i += 4 * FloatSpecies.Length)
        {
            // one
            FloatVector va = FloatVector.FromArray(FloatSpecies, a, i);
            FloatVector vb = FloatVector.FromArray(FloatSpecies, b, i);
            acc1 = Fma(va, vb, acc1);
            // two
            FloatVector vc = FloatVector.FromArray(FloatSpecies, a, i + FloatSpecies.Length);
            FloatVector vd = FloatVector.FromArray(FloatSpecies, b, i + FloatSpecies.Length);
            acc2 = Fma(vc, vd, acc2);
            // three
            FloatVector ve = FloatVector.FromArray(FloatSpecies, a, i + 2 * FloatSpecies.Length);
            FloatVector vf = FloatVector.FromArray(FloatSpecies, b, i + 2 * FloatSpecies.Length);
            acc3 = Fma(ve, vf, acc3);
            // four
            FloatVector vg = FloatVector.FromArray(FloatSpecies, a, i + 3 * FloatSpecies.Length);
            FloatVector vh = FloatVector.FromArray(FloatSpecies, b, i + 3 * FloatSpecies.Length);
            acc4 = Fma(vg, vh, acc4);
        }

        // vector tail: less scalar computations for unaligned sizes, esp with big vector sizes
        for (; i < limit; i += FloatSpecies.Length)
        {
            FloatVector va = FloatVector.FromArray(FloatSpecies, a, i);
            FloatVector vb = FloatVector.FromArray(FloatSpecies, b, i);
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
        // if the array size is large (> 2x platform vector size), it's worth the overhead to vectorize
        if (a.Length > 2 * FloatSpecies.Length)
        {
            i += FloatSpecies.LoopBound(a.Length);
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
        FloatVector sum1 = FloatVector.Zero(FloatSpecies);
        FloatVector sum2 = FloatVector.Zero(FloatSpecies);
        FloatVector norm1_1 = FloatVector.Zero(FloatSpecies);
        FloatVector norm1_2 = FloatVector.Zero(FloatSpecies);
        FloatVector norm2_1 = FloatVector.Zero(FloatSpecies);
        FloatVector norm2_2 = FloatVector.Zero(FloatSpecies);
        int unrolledLimit = limit - FloatSpecies.Length;
        for (; i < unrolledLimit; i += 2 * FloatSpecies.Length)
        {
            // one
            FloatVector va = FloatVector.FromArray(FloatSpecies, a, i);
            FloatVector vb = FloatVector.FromArray(FloatSpecies, b, i);
            sum1 = Fma(va, vb, sum1);
            norm1_1 = Fma(va, va, norm1_1);
            norm2_1 = Fma(vb, vb, norm2_1);
            // two
            FloatVector vc = FloatVector.FromArray(FloatSpecies, a, i + FloatSpecies.Length);
            FloatVector vd = FloatVector.FromArray(FloatSpecies, b, i + FloatSpecies.Length);
            sum2 = Fma(vc, vd, sum2);
            norm1_2 = Fma(vc, vc, norm1_2);
            norm2_2 = Fma(vd, vd, norm2_2);
        }

        // vector tail: less scalar computations for unaligned sizes, esp with big vector sizes
        for (; i < limit; i += FloatSpecies.Length)
        {
            FloatVector va = FloatVector.FromArray(FloatSpecies, a, i);
            FloatVector vb = FloatVector.FromArray(FloatSpecies, b, i);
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
        // if the array size is large (> 2x platform vector size), it's worth the overhead to vectorize
        if (a.Length > 2 * FloatSpecies.Length)
        {
            i += FloatSpecies.LoopBound(a.Length);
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
        FloatVector acc1 = FloatVector.Zero(FloatSpecies);
        FloatVector acc2 = FloatVector.Zero(FloatSpecies);
        FloatVector acc3 = FloatVector.Zero(FloatSpecies);
        FloatVector acc4 = FloatVector.Zero(FloatSpecies);
        int unrolledLimit = limit - 3 * FloatSpecies.Length;
        for (; i < unrolledLimit; i += 4 * FloatSpecies.Length)
        {
            // one
            FloatVector va = FloatVector.FromArray(FloatSpecies, a, i);
            FloatVector vb = FloatVector.FromArray(FloatSpecies, b, i);
            FloatVector diff1 = va.Sub(vb);
            acc1 = Fma(diff1, diff1, acc1);
            // two
            FloatVector vc = FloatVector.FromArray(FloatSpecies, a, i + FloatSpecies.Length);
            FloatVector vd = FloatVector.FromArray(FloatSpecies, b, i + FloatSpecies.Length);
            FloatVector diff2 = vc.Sub(vd);
            acc2 = Fma(diff2, diff2, acc2);
            // three
            FloatVector ve = FloatVector.FromArray(FloatSpecies, a, i + 2 * FloatSpecies.Length);
            FloatVector vf = FloatVector.FromArray(FloatSpecies, b, i + 2 * FloatSpecies.Length);
            FloatVector diff3 = ve.Sub(vf);
            acc3 = Fma(diff3, diff3, acc3);
            // four
            FloatVector vg = FloatVector.FromArray(FloatSpecies, a, i + 3 * FloatSpecies.Length);
            FloatVector vh = FloatVector.FromArray(FloatSpecies, b, i + 3 * FloatSpecies.Length);
            FloatVector diff4 = vg.Sub(vh);
            acc4 = Fma(diff4, diff4, acc4);
        }

        // vector tail: less scalar computations for unaligned sizes, esp with big vector sizes
        for (; i < limit; i += FloatSpecies.Length)
        {
            FloatVector va = FloatVector.FromArray(FloatSpecies, a, i);
            FloatVector vb = FloatVector.FromArray(FloatSpecies, b, i);
            FloatVector diff = va.Sub(vb);
            acc1 = Fma(diff, diff, acc1);
        }

        // reduce
        FloatVector res1 = acc1.Add(acc2);
        FloatVector res2 = acc3.Add(acc4);
        return res1.Add(res2).ReduceLanes(ADD);
    }

    private interface IByteVectorLoader
    {
        int Length();
        ByteVector Load(VectorSpecies<byte> species, int index);
        byte Tail(int index);
    }

    private record ArrayLoader(byte[] arr) : IByteVectorLoader
    {
        public virtual int Length()
        {
            return arr.Length;
        }

        public virtual ByteVector Load(VectorSpecies<byte> species, int index)
        {
            if (!(index + species.Length <= Length()))
                throw new InvalidOperationException("index+species.Length()<=Length()");
            return ByteVector.FromArray(species, arr, index);
        }

        public virtual byte Tail(int index)
        {
            if (!(index <= Length()))
                throw new InvalidOperationException("index<=Length()");
            return arr[index];
        }
    }

    private record MemorySegmentLoader(MemorySegment segment) : IByteVectorLoader
    {
        public virtual int Length()
        {
            return Math.ToIntExact(segment.ByteSize());
        }

        public virtual ByteVector Load(VectorSpecies<byte> species, int index)
        {
            if (!(index + species.Length <= Length()))
                throw new InvalidOperationException("index+species.Length()<=Length()");
            return ByteVector.FromMemorySegment(species, segment, index, LITTLE_ENDIAN);
        }

        public virtual byte Tail(int index)
        {
            if (!(index <= Length()))
                throw new InvalidOperationException("index<=Length()");
            return segment.Get(JAVA_BYTE, index);
        }
    }

    public int DotProduct(byte[] a, byte[] b)
    {
        return DotProductBody(new ArrayLoader(a), new ArrayLoader(b), true);
    }

    public int Uint8DotProduct(byte[] a, byte[] b)
    {
        return DotProductBody(new ArrayLoader(a), new ArrayLoader(b), false);
    }

    public static int DotProduct(byte[] a, MemorySegment b)
    {
        return DotProductBody(new ArrayLoader(a), new MemorySegmentLoader(b), true);
    }

    public static int DotProduct(MemorySegment a, MemorySegment b)
    {
        return DotProductBody(new MemorySegmentLoader(a), new MemorySegmentLoader(b), true);
    }

    public static int Uint8DotProduct(byte[] a, MemorySegment b)
    {
        return DotProductBody(new ArrayLoader(a), new MemorySegmentLoader(b), false);
    }

    public static int Uint8DotProduct(MemorySegment a, MemorySegment b)
    {
        return DotProductBody(new MemorySegmentLoader(a), new MemorySegmentLoader(b), false);
    }

    /// <summary>
    /// vectorized float dot product body
    /// </summary>
    private static int DotProductBody(IByteVectorLoader a, IByteVectorLoader b, bool signed)
    {
        if (!(a.Length() == b.Length()))
            throw new InvalidOperationException("a.Length()==b.Length()");
        int i = 0;
        int res = 0;
        // only vectorize if we'll at least enter the loop a single time
        if (a.Length() >= 16)
        {
            // compute vectorized dot product consistent with VPDPBUSD instruction
            if (VectorBitsize >= 512)
            {
                i += ByteSpecies.LoopBound(a.Length());
                res += DotProductBody512(a, b, i, signed);
            }
            else if (VectorBitsize == 256)
            {
                i += ByteSpecies.LoopBound(a.Length());
                res += DotProductBody256(a, b, i, signed);
            }
            else
            {
                // tricky: we don't have SPECIES_32, so we workaround with "overlapping read"
                i += ByteVector.SPECIES_64.LoopBound(a.Length() - ByteVector.SPECIES_64.Length);
                res += DotProductBody128(a, b, i, signed);
            }
        }

        // scalar tail
        if (signed)
        {
            for (; i < a.Length(); i++)
            {
                res += a.Tail(i) * b.Tail(i);
            }
        }
        else
        {
            for (; i < a.Length(); i++)
            {
                res += (uint)(a.Tail(i)) * (uint)(b.Tail(i));
            }
        }

        return res;
    }

    /// <summary>
    /// vectorized dot product body (512 bit vectors)
    /// </summary>
    private static int DotProductBody512(IByteVectorLoader a, IByteVectorLoader b, int limit, bool signed)
    {
        IntVector acc = IntVector.Zero(IntSpecies);
        var conversion_short = signed ? B2S : ZERO_EXTEND_B2S;
        var conversion_int = signed ? S2I : ZERO_EXTEND_S2I;
        for (int i = 0; i < limit; i += ByteSpecies.Length)
        {
            ByteVector va8 = a.Load(ByteSpecies, i);
            ByteVector vb8 = b.Load(ByteSpecies, i);
            // 16-bit multiply: avoid AVX-512 heavy multiply on zmm
            Vector<short> va16 = va8.ConvertShape(conversion_short, ShortSpecies, 0);
            Vector<short> vb16 = vb8.ConvertShape(conversion_short, ShortSpecies, 0);
            Vector<short> prod16 = va16.Mul(vb16);
            // 32-bit add
            Vector<int> prod32 = prod16.ConvertShape(conversion_int, IntSpecies, 0);
            acc = acc.Add(prod32);
        }

        // reduce
        return acc.ReduceLanes(ADD);
    }

    /// <summary>
    /// vectorized dot product body (256 bit vectors)
    /// </summary>
    private static int DotProductBody256(IByteVectorLoader a, IByteVectorLoader b, int limit, bool signed)
    {
        IntVector acc = IntVector.Zero(IntVector.SPECIES_256);
        var conversion = signed ? B2I : ZERO_EXTEND_B2I;
        for (int i = 0; i < limit; i += ByteVector.SPECIES_64.Length)
        {
            ByteVector va8 = a.Load(ByteVector.SPECIES_64, i);
            ByteVector vb8 = b.Load(ByteVector.SPECIES_64, i);
            // 32-bit multiply and add into accumulator
            Vector<int> va32 = va8.ConvertShape(conversion, IntVector.SPECIES_256, 0);
            Vector<int> vb32 = vb8.ConvertShape(conversion, IntVector.SPECIES_256, 0);
            acc = acc.Add(va32.Mul(vb32));
        }

        // reduce
        return acc.ReduceLanes(ADD);
    }

    /// <summary>
    /// vectorized dot product body (128 bit vectors)
    /// </summary>
    private static int DotProductBody128(IByteVectorLoader a, IByteVectorLoader b, int limit, bool signed)
    {
        IntVector acc = IntVector.Zero(IntVector.SPECIES_128);
        var conversion_short = signed ? B2S : ZERO_EXTEND_B2S;
        var conversion_int = signed ? S2I : ZERO_EXTEND_S2I;
        // 4 bytes at a time (re-loading half the vector each time!)
        for (int i = 0; i < limit; i += ByteVector.SPECIES_64.Length >> 1)
        {
            // load 8 bytes
            ByteVector va8 = a.Load(ByteVector.SPECIES_64, i);
            ByteVector vb8 = b.Load(ByteVector.SPECIES_64, i);
            // process first "half" only: 16-bit multiply
            Vector<short> va16 = va8.Convert(conversion_short, 0);
            Vector<short> vb16 = vb8.Convert(conversion_short, 0);
            Vector<short> prod16 = va16.Mul(vb16);
            // 32-bit add
            acc = acc.Add(prod16.ConvertShape(conversion_int, IntVector.SPECIES_128, 0));
        }

        // reduce
        return acc.ReduceLanes(ADD);
    }

    private class Int4Constants
    {
        internal static readonly VectorSpecies<byte> ByteSpecies;
        internal static readonly VectorSpecies<short> ShortSpecies;
        internal static readonly int Chunk;
        static Int4Constants()
        {
            if (VectorBitsize >= 512)
            {
                ByteSpecies = ByteVector.SPECIES_512;
                ShortSpecies = ShortVector.SPECIES_512;
                Chunk = 8192;
            }
            else if (VectorBitsize == 256)
            {
                ByteSpecies = ByteVector.SPECIES_256;
                ShortSpecies = ShortVector.SPECIES_256;
                Chunk = 4096;
            }
            else
            {
                ByteSpecies = ByteVector.SPECIES_128;
                ShortSpecies = ShortVector.SPECIES_128;
                Chunk = 2048;
            }
        }
    }

    public int Int4DotProduct(byte[] a, byte[] b)
    {
        return Int4DotProductBody(new ArrayLoader(a), new ArrayLoader(b));
    }

    public static int Int4DotProduct(byte[] a, MemorySegment b)
    {
        return Int4DotProductBody(new ArrayLoader(a), new MemorySegmentLoader(b));
    }

    public static int Int4DotProduct(MemorySegment a, MemorySegment b)
    {
        return Int4DotProductBody(new MemorySegmentLoader(a), new MemorySegmentLoader(b));
    }

    private static int Int4DotProductBody(IByteVectorLoader a, IByteVectorLoader b)
    {
        int i = 0;
        int res = 0;
        if (a.Length() >= 32)
        {
            i += Int4Constants.ByteSpecies.LoopBound(a.Length());
            res += Int4DotProductBody(a, b, i);
        }

        // scalar tail
        for (; i < a.Length(); i++)
        {
            res += a.Tail(i) * b.Tail(i);
        }

        return res;
    }

    private static int Int4DotProductBody(IByteVectorLoader a, IByteVectorLoader b, int limit)
    {
        int sum = 0;
        // iterate in chunks to ensure we don't overflow the short accumulator
        for (int i = 0; i < limit; i += Int4Constants.Chunk)
        {
            ShortVector acc0 = ShortVector.Zero(Int4Constants.ShortSpecies);
            ShortVector acc1 = ShortVector.Zero(Int4Constants.ShortSpecies);
            int innerLimit = Math.Min(limit - i, Int4Constants.Chunk);
            for (int j = 0; j < innerLimit; j += Int4Constants.ByteSpecies.Length)
            {
                // unpacked
                ByteVector vb8 = b.Load(Int4Constants.ByteSpecies, i + j);
                // unpacked
                ByteVector va8 = a.Load(Int4Constants.ByteSpecies, i + j);
                ShortVector prod16 = va8.Mul(vb8).ReinterpretAsShorts();
                acc0 = acc0.Add(prod16.Lanewise(LSHR, 8));
                acc1 = acc1.Add(prod16.And((short)(0xFF)));
            }

            IntVector intAcc0 = acc0.ReinterpretAsInts();
            IntVector intAcc1 = acc1.ReinterpretAsInts();
            sum += intAcc0.And(0xFFFF).Add(intAcc0.Lanewise(LSHR, 16)).Add(intAcc1.And(0xFFFF)).Add(intAcc1.Lanewise(LSHR, 16)).ReduceLanes(ADD);
        }

        return sum;
    }

    public int Int4DotProductSinglePacked(byte[] unpacked, byte[] packed)
    {
        return Int4DotProductSinglePackedBody(new ArrayLoader(unpacked), new ArrayLoader(packed));
    }

    public static int Int4DotProductSinglePacked(byte[] unpacked, MemorySegment packed)
    {
        return Int4DotProductSinglePackedBody(new ArrayLoader(unpacked), new MemorySegmentLoader(packed));
    }

    private static int Int4DotProductSinglePackedBody(IByteVectorLoader unpacked, IByteVectorLoader packed)
    {
        int i = 0;
        int res = 0;
        if (packed.Length() >= 32)
        {
            i += Int4Constants.ByteSpecies.LoopBound(packed.Length());
            res += Int4DotProductSinglePackedBody(unpacked, packed, i);
        }

        // scalar tail
        for (; i < packed.Length(); i++)
        {
            byte packedByte = packed.Tail(i);
            byte unpacked1 = unpacked.Tail(i);
            byte unpacked2 = unpacked.Tail(i + packed.Length());
            res += (packedByte & 0x0F) * unpacked2;
            res += ((packedByte & 0xFF) >> 4) * unpacked1;
        }

        return res;
    }

    private static int Int4DotProductSinglePackedBody(IByteVectorLoader unpacked, IByteVectorLoader packed, int limit)
    {
        int sum = 0;
        // iterate in chunks to ensure we don't overflow the short accumulator
        for (int i = 0; i < limit; i += Int4Constants.Chunk)
        {
            ShortVector acc0 = ShortVector.Zero(Int4Constants.ShortSpecies);
            ShortVector acc1 = ShortVector.Zero(Int4Constants.ShortSpecies);
            int innerLimit = Math.Min(limit - i, Int4Constants.Chunk);
            for (int j = 0; j < innerLimit; j += Int4Constants.ByteSpecies.Length)
            {
                // packed
                ByteVector vb8 = packed.Load(Int4Constants.ByteSpecies, i + j);
                // lower
                ByteVector vc8 = unpacked.Load(Int4Constants.ByteSpecies, i + j);
                // upper
                ByteVector va8 = unpacked.Load(Int4Constants.ByteSpecies, i + j + packed.Length());
                ShortVector prod16 = vb8.And((byte)(0x0F)).Mul(va8).ReinterpretAsShorts();
                acc0 = acc0.Add(prod16.Lanewise(LSHR, 8).Add(prod16.And((short)(0xFF))));
                ShortVector prod16a = vb8.Lanewise(LSHR, 4).Mul(vc8).ReinterpretAsShorts();
                acc1 = acc1.Add(prod16a.Lanewise(LSHR, 8).Add(prod16a.And((short)(0xFF))));
            }

            IntVector intAcc0 = acc0.ReinterpretAsInts();
            IntVector intAcc1 = acc1.ReinterpretAsInts();
            sum += intAcc0.And(0xFFFF).Add(intAcc0.Lanewise(LSHR, 16)).Add(intAcc1.And(0xFFFF)).Add(intAcc1.Lanewise(LSHR, 16)).ReduceLanes(ADD);
        }

        return sum;
    }

    public int Int4DotProductBothPacked(byte[] a, byte[] b)
    {
        return Int4DotProductBothPackedBody(new ArrayLoader(a), new ArrayLoader(b));
    }

    public static int Int4DotProductBothPacked(MemorySegment a, MemorySegment b)
    {
        return Int4DotProductBothPackedBody(new MemorySegmentLoader(a), new MemorySegmentLoader(b));
    }

    private static int Int4DotProductBothPackedBody(IByteVectorLoader a, IByteVectorLoader b)
    {
        int i = 0;
        int res = 0;
        if (a.Length() >= 32)
        {
            i += Int4Constants.ByteSpecies.LoopBound(a.Length());
            res += Int4DotProductBothPackedBody(a, b, i);
        }

        // scalar tail
        for (; i < a.Length(); i++)
        {
            byte aByte = a.Tail(i);
            byte bByte = b.Tail(i);
            res += (aByte & 0x0F) * (bByte & 0x0F);
            res += ((aByte & 0xFF) >> 4) * ((bByte & 0xFF) >> 4);
        }

        return res;
    }

    private static int Int4DotProductBothPackedBody(IByteVectorLoader a, IByteVectorLoader b, int limit)
    {
        int sum = 0;
        // iterate in chunks to ensure we don't overflow the short accumulator
        for (int i = 0; i < limit; i += Int4Constants.Chunk)
        {
            ShortVector acc0 = ShortVector.Zero(Int4Constants.ShortSpecies);
            ShortVector acc1 = ShortVector.Zero(Int4Constants.ShortSpecies);
            int innerLimit = Math.Min(limit - i, Int4Constants.Chunk);
            for (int j = 0; j < innerLimit; j += Int4Constants.ByteSpecies.Length)
            {
                // packed
                var vb8 = b.Load(Int4Constants.ByteSpecies, i + j);
                // packed
                var va8 = a.Load(Int4Constants.ByteSpecies, i + j);
                // upper
                ShortVector prod16 = vb8.And((byte)(0x0F)).Mul(va8.And((byte)(0x0F))).ReinterpretAsShorts();
                acc0 = acc0.Add(prod16.Lanewise(LSHR, 8).Add(prod16.And((short)(0xFF))));
                // lower
                ShortVector prod16a = vb8.Lanewise(LSHR, 4).Mul(va8.Lanewise(LSHR, 4)).ReinterpretAsShorts();
                acc1 = acc1.Add(prod16a.Lanewise(LSHR, 8).Add(prod16a.And((short)(0xFF))));
            }

            IntVector intAcc0 = acc0.ReinterpretAsInts();
            IntVector intAcc1 = acc1.ReinterpretAsInts();
            sum += intAcc0.And(0xFFFF).Add(intAcc0.Lanewise(LSHR, 16)).Add(intAcc1.And(0xFFFF)).Add(intAcc1.Lanewise(LSHR, 16)).ReduceLanes(ADD);
        }

        return sum;
    }

    public float Cosine(byte[] a, byte[] b)
    {
        return CosineBody(new ArrayLoader(a), new ArrayLoader(b));
    }

    public static float Cosine(MemorySegment a, MemorySegment b)
    {
        return CosineBody(new MemorySegmentLoader(a), new MemorySegmentLoader(b));
    }

    public static float Cosine(byte[] a, MemorySegment b)
    {
        return CosineBody(new ArrayLoader(a), new MemorySegmentLoader(b));
    }

    private static float CosineBody(IByteVectorLoader a, IByteVectorLoader b)
    {
        int i = 0;
        int sum = 0;
        int norm1 = 0;
        int norm2 = 0;
        // only vectorize if we'll at least enter the loop a single time
        if (a.Length() >= 16)
        {
            int[] ret;
            if (VectorBitsize >= 512)
            {
                i += ByteSpecies.LoopBound(a.Length());
                ret = CosineBody512(a, b, i);
            }
            else if (VectorBitsize == 256)
            {
                i += ByteSpecies.LoopBound(a.Length());
                ret = CosineBody256(a, b, i);
            }
            else
            {
                // tricky: we don't have SPECIES_32, so we workaround with "overlapping read"
                i += ByteVector.SPECIES_64.LoopBound(a.Length() - ByteVector.SPECIES_64.Length);
                ret = CosineBody128(a, b, i);
            }

            sum += (int)ret[0];
            norm1 += (int)ret[1];
            norm2 += (int)ret[2];
        }

        // scalar tail
        for (; i < a.Length(); i++)
        {
            byte elem1 = a.Tail(i);
            byte elem2 = b.Tail(i);
            sum += elem1 * elem2;
            norm1 += elem1 * elem1;
            norm2 += elem2 * elem2;
        }

        return (float)((sum / Math.Sqrt((double)(norm1) * (double)(norm2))));
    }

    /// <summary>
    /// vectorized cosine body (512 bit vectors)
    /// </summary>
    private static int[] CosineBody512(IByteVectorLoader a, IByteVectorLoader b, int limit)
    {
        IntVector accSum = IntVector.Zero(IntSpecies);
        IntVector accNorm1 = IntVector.Zero(IntSpecies);
        IntVector accNorm2 = IntVector.Zero(IntSpecies);
        for (int i = 0; i < limit; i += ByteSpecies.Length)
        {
            ByteVector va8 = a.Load(ByteSpecies, i);
            ByteVector vb8 = b.Load(ByteSpecies, i);
            // 16-bit multiply: avoid AVX-512 heavy multiply on zmm
            Vector<short> va16 = va8.ConvertShape(B2S, ShortSpecies, 0);
            Vector<short> vb16 = vb8.ConvertShape(B2S, ShortSpecies, 0);
            Vector<short> norm1_16 = va16.Mul(va16);
            Vector<short> norm2_16 = vb16.Mul(vb16);
            Vector<short> prod16 = va16.Mul(vb16);
            // sum into accumulators: 32-bit add
            Vector<int> norm1_32 = norm1_16.ConvertShape(S2I, IntSpecies, 0);
            Vector<int> norm2_32 = norm2_16.ConvertShape(S2I, IntSpecies, 0);
            Vector<int> prod32 = prod16.ConvertShape(S2I, IntSpecies, 0);
            accNorm1 = accNorm1.Add(norm1_32);
            accNorm2 = accNorm2.Add(norm2_32);
            accSum = accSum.Add(prod32);
        }

        // reduce
        return new int[]
        {
            accSum.ReduceLanes(ADD),
            accNorm1.ReduceLanes(ADD),
            accNorm2.ReduceLanes(ADD)
        };
    }

    /// <summary>
    /// vectorized cosine body (256 bit vectors)
    /// </summary>
    private static int[] CosineBody256(IByteVectorLoader a, IByteVectorLoader b, int limit)
    {
        IntVector accSum = IntVector.Zero(IntVector.SPECIES_256);
        IntVector accNorm1 = IntVector.Zero(IntVector.SPECIES_256);
        IntVector accNorm2 = IntVector.Zero(IntVector.SPECIES_256);
        for (int i = 0; i < limit; i += ByteVector.SPECIES_64.Length)
        {
            ByteVector va8 = a.Load(ByteVector.SPECIES_64, i);
            ByteVector vb8 = b.Load(ByteVector.SPECIES_64, i);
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
        return new int[]
        {
            accSum.ReduceLanes(ADD),
            accNorm1.ReduceLanes(ADD),
            accNorm2.ReduceLanes(ADD)
        };
    }

    /// <summary>
    /// vectorized cosine body (128 bit vectors)
    /// </summary>
    private static int[] CosineBody128(IByteVectorLoader a, IByteVectorLoader b, int limit)
    {
        IntVector accSum = IntVector.Zero(IntVector.SPECIES_128);
        IntVector accNorm1 = IntVector.Zero(IntVector.SPECIES_128);
        IntVector accNorm2 = IntVector.Zero(IntVector.SPECIES_128);
        for (int i = 0; i < limit; i += ByteVector.SPECIES_64.Length >> 1)
        {
            ByteVector va8 = a.Load(ByteVector.SPECIES_64, i);
            ByteVector vb8 = b.Load(ByteVector.SPECIES_64, i);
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
        return new int[]
        {
            accSum.ReduceLanes(ADD),
            accNorm1.ReduceLanes(ADD),
            accNorm2.ReduceLanes(ADD)
        };
    }

    public int SquareDistance(byte[] a, byte[] b)
    {
        return SquareDistanceBody(new ArrayLoader(a), new ArrayLoader(b), true);
    }

    public int Uint8SquareDistance(byte[] a, byte[] b)
    {
        return SquareDistanceBody(new ArrayLoader(a), new ArrayLoader(b), false);
    }

    public static int SquareDistance(MemorySegment a, MemorySegment b)
    {
        return SquareDistanceBody(new MemorySegmentLoader(a), new MemorySegmentLoader(b), true);
    }

    public static int SquareDistance(byte[] a, MemorySegment b)
    {
        return SquareDistanceBody(new ArrayLoader(a), new MemorySegmentLoader(b), true);
    }

    public static int Uint8SquareDistance(MemorySegment a, MemorySegment b)
    {
        return SquareDistanceBody(new MemorySegmentLoader(a), new MemorySegmentLoader(b), false);
    }

    public static int Uint8SquareDistance(byte[] a, MemorySegment b)
    {
        return SquareDistanceBody(new ArrayLoader(a), new MemorySegmentLoader(b), false);
    }

    /// <summary>
    /// vectorized square distance body
    /// </summary>
    private static int SquareDistanceBody(IByteVectorLoader a, IByteVectorLoader b, bool signed)
    {
        if (!(a.Length() == b.Length()))
            throw new InvalidOperationException("a.Length()==b.Length()");
        int i = 0;
        int res = 0;
        // only vectorize if we'll at least enter the loop a single time
        if (a.Length() >= 16)
        {
            if (VectorBitsize >= 256)
            {
                i += ByteSpecies.LoopBound(a.Length());
                res += SquareDistanceBody256(a, b, i, signed);
            }
            else
            {
                i += ByteVector.SPECIES_64.LoopBound(a.Length());
                res += SquareDistanceBody128(a, b, i, signed);
            }
        }

        // scalar tail
        if (signed)
        {
            for (; i < a.Length(); i++)
            {
                int diff = a.Tail(i) - b.Tail(i);
                res += diff * diff;
            }
        }
        else
        {
            for (; i < a.Length(); i++)
            {
                int diff = (uint)(a.Tail(i)) - (uint)(b.Tail(i));
                res += diff * diff;
            }
        }

        return res;
    }

    /// <summary>
    /// vectorized square distance body (256+ bit vectors)
    /// </summary>
    private static int SquareDistanceBody256(IByteVectorLoader a, IByteVectorLoader b, int limit, bool signed)
    {
        IntVector acc = IntVector.Zero(IntSpecies);
        var conversion = signed ? B2I : ZERO_EXTEND_B2I;
        for (int i = 0; i < limit; i += ByteSpecies.Length)
        {
            ByteVector va8 = a.Load(ByteSpecies, i);
            ByteVector vb8 = b.Load(ByteSpecies, i);
            // 32-bit sub, multiply, and add into accumulators
            // TODO: uses AVX-512 heavy multiply on zmm, should we just use 256-bit vectors on AVX-512?
            Vector<int> va32 = va8.ConvertShape(conversion, IntSpecies, 0);
            Vector<int> vb32 = vb8.ConvertShape(conversion, IntSpecies, 0);
            Vector<int> diff32 = va32.Sub(vb32);
            acc = acc.Add(diff32.Mul(diff32));
        }

        // reduce
        return acc.ReduceLanes(ADD);
    }

    /// <summary>
    /// vectorized square distance body (128 bit vectors)
    /// </summary>
    private static int SquareDistanceBody128(IByteVectorLoader a, IByteVectorLoader b, int limit, bool signed)
    {
        // 128-bit implementation, which must "split up" vectors due to widening conversions
        // it doesn't help to do the overlapping read trick, due to 32-bit multiply in the formula
        IntVector acc1 = IntVector.Zero(IntVector.SPECIES_128);
        IntVector acc2 = IntVector.Zero(IntVector.SPECIES_128);
        var conversion_short = signed ? B2S : ZERO_EXTEND_B2S;
        for (int i = 0; i < limit; i += ByteVector.SPECIES_64.Length)
        {
            ByteVector va8 = a.Load(ByteVector.SPECIES_64, i);
            ByteVector vb8 = b.Load(ByteVector.SPECIES_64, i);
            // 16-bit sub
            Vector<short> va16 = va8.ConvertShape(conversion_short, ShortVector.SPECIES_128, 0);
            Vector<short> vb16 = vb8.ConvertShape(conversion_short, ShortVector.SPECIES_128, 0);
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

    public int Int4SquareDistance(byte[] a, byte[] b)
    {
        return Int4SquareDistanceBody(new ArrayLoader(a), new ArrayLoader(b));
    }

    public static int Int4SquareDistance(byte[] a, MemorySegment b)
    {
        return Int4SquareDistanceBody(new ArrayLoader(a), new MemorySegmentLoader(b));
    }

    public static int Int4SquareDistance(MemorySegment a, MemorySegment b)
    {
        return Int4SquareDistanceBody(new MemorySegmentLoader(a), new MemorySegmentLoader(b));
    }

    private static int Int4SquareDistanceBody(IByteVectorLoader a, IByteVectorLoader b)
    {
        int i = 0;
        int res = 0;
        if (a.Length() >= 32)
        {
            i += Int4Constants.ByteSpecies.LoopBound(a.Length());
            res += Int4SquareDistanceBody(a, b, i);
        }

        // scalar tail
        for (; i < a.Length(); i++)
        {
            int diff = a.Tail(i) - b.Tail(i);
            res += diff * diff;
        }

        return res;
    }

    private static int Int4SquareDistanceBody(IByteVectorLoader a, IByteVectorLoader b, int limit)
    {
        int sum = 0;
        // iterate in chunks to ensure we don't overflow the short accumulator
        for (int i = 0; i < limit; i += Int4Constants.Chunk)
        {
            ShortVector acc0 = ShortVector.Zero(Int4Constants.ShortSpecies);
            ShortVector acc1 = ShortVector.Zero(Int4Constants.ShortSpecies);
            int innerLimit = Math.Min(limit - i, Int4Constants.Chunk);
            for (int j = 0; j < innerLimit; j += Int4Constants.ByteSpecies.Length)
            {
                // unpacked
                var vb8 = b.Load(Int4Constants.ByteSpecies, i + j);
                // unpacked
                var va8 = a.Load(Int4Constants.ByteSpecies, i + j);
                ShortVector diff8 = vb8.Sub(va8).Abs().ReinterpretAsShorts();
                ShortVector diff16 = diff8.And((short)(0xFF));
                acc0 = acc0.Add(diff16.Mul(diff16));
                ShortVector diff16a = diff8.Lanewise(LSHR, 8);
                acc1 = acc1.Add(diff16a.Mul(diff16a));
            }

            IntVector intAcc0 = acc0.ReinterpretAsInts();
            IntVector intAcc1 = acc1.ReinterpretAsInts();
            sum += intAcc0.And(0xFFFF).Add(intAcc0.Lanewise(LSHR, 16)).Add(intAcc1.And(0xFFFF)).Add(intAcc1.Lanewise(LSHR, 16)).ReduceLanes(ADD);
        }

        return sum;
    }

    public int Int4SquareDistanceSinglePacked(byte[] a, byte[] b)
    {
        return Int4SquareDistanceSinglePackedBody(new ArrayLoader(a), new ArrayLoader(b));
    }

    public static int Int4SquareDistanceSinglePacked(byte[] a, MemorySegment b)
    {
        return Int4SquareDistanceSinglePackedBody(new ArrayLoader(a), new MemorySegmentLoader(b));
    }

    private static int Int4SquareDistanceSinglePackedBody(IByteVectorLoader unpacked, IByteVectorLoader packed)
    {
        int i = 0;
        int res = 0;
        if (packed.Length() >= 32)
        {
            i += Int4Constants.ByteSpecies.LoopBound(packed.Length());
            res += Int4SquareDistanceSinglePackedBody(unpacked, packed, i);
        }

        // scalar tail
        for (; i < packed.Length(); i++)
        {
            byte packedByte = packed.Tail(i);
            byte unpacked1 = unpacked.Tail(i);
            byte unpacked2 = unpacked.Tail(i + packed.Length());
            int diff1 = (packedByte & 0x0F) - unpacked2;
            int diff2 = ((packedByte & 0xFF) >> 4) - unpacked1;
            res += diff1 * diff1 + diff2 * diff2;
        }

        return res;
    }

    private static int Int4SquareDistanceSinglePackedBody(IByteVectorLoader unpacked, IByteVectorLoader packed, int limit)
    {
        int sum = 0;
        // iterate in chunks to ensure we don't overflow the short accumulator
        for (int i = 0; i < limit; i += Int4Constants.Chunk)
        {
            ShortVector acc0 = ShortVector.Zero(Int4Constants.ShortSpecies);
            ShortVector acc1 = ShortVector.Zero(Int4Constants.ShortSpecies);
            int innerLimit = Math.Min(limit - i, Int4Constants.Chunk);
            for (int j = 0; j < innerLimit; j += Int4Constants.ByteSpecies.Length)
            {
                // packed
                ByteVector vb8 = packed.Load(Int4Constants.ByteSpecies, i + j);
                // lower
                ByteVector vc8 = unpacked.Load(Int4Constants.ByteSpecies, i + j);
                // upper
                ByteVector va8 = unpacked.Load(Int4Constants.ByteSpecies, i + j + packed.Length());
                ByteVector diff8 = vb8.And((byte)(0x0F)).Sub(va8);
                ShortVector prod16 = diff8.Mul(diff8).ReinterpretAsShorts();
                acc0 = acc0.Add(prod16.And((short)(0xFF)).Add(prod16.Lanewise(LSHR, 8)));
                ByteVector diff8a = vb8.Lanewise(LSHR, 4).Sub(vc8);
                ShortVector prod16a = diff8a.Mul(diff8a).ReinterpretAsShorts();
                acc1 = acc1.Add(prod16a.And((short)(0xFF)).Add(prod16a.Lanewise(LSHR, 8)));
            }

            IntVector intAcc0 = acc0.ReinterpretAsInts();
            IntVector intAcc1 = acc1.ReinterpretAsInts();
            sum += intAcc0.And(0xFFFF).Add(intAcc0.Lanewise(LSHR, 16)).Add(intAcc1.And(0xFFFF)).Add(intAcc1.Lanewise(LSHR, 16)).ReduceLanes(ADD);
        }

        return sum;
    }

    public int Int4SquareDistanceBothPacked(byte[] a, byte[] b)
    {
        return Int4SquareDistanceBothPackedBody(new ArrayLoader(a), new ArrayLoader(b));
    }

    public static int Int4SquareDistanceBothPacked(MemorySegment a, MemorySegment b)
    {
        return Int4SquareDistanceBothPackedBody(new MemorySegmentLoader(a), new MemorySegmentLoader(b));
    }

    private static int Int4SquareDistanceBothPackedBody(IByteVectorLoader a, IByteVectorLoader b)
    {
        int i = 0;
        int res = 0;
        if (a.Length() >= 32)
        {
            i += Int4Constants.ByteSpecies.LoopBound(a.Length());
            res += Int4SquareDistanceBothPackedBody(a, b, i);
        }

        // scalar tail
        for (; i < a.Length(); i++)
        {
            byte aByte = a.Tail(i);
            byte bByte = b.Tail(i);
            int diff1 = (aByte & 0x0F) - (bByte & 0x0F);
            int diff2 = ((aByte & 0xFF) >> 4) - ((bByte & 0xFF) >> 4);
            res += diff1 * diff1 + diff2 * diff2;
        }

        return res;
    }

    private static int Int4SquareDistanceBothPackedBody(IByteVectorLoader a, IByteVectorLoader b, int limit)
    {
        int sum = 0;
        // iterate in chunks to ensure we don't overflow the short accumulator
        for (int i = 0; i < limit; i += Int4Constants.Chunk)
        {
            ShortVector acc0 = ShortVector.Zero(Int4Constants.ShortSpecies);
            ShortVector acc1 = ShortVector.Zero(Int4Constants.ShortSpecies);
            int innerLimit = Math.Min(limit - i, Int4Constants.Chunk);
            for (int j = 0; j < innerLimit; j += Int4Constants.ByteSpecies.Length)
            {
                // packed
                var vb8 = b.Load(Int4Constants.ByteSpecies, i + j);
                // packed
                var va8 = a.Load(Int4Constants.ByteSpecies, i + j);
                // upper
                ByteVector diff8 = vb8.And((byte)(0x0F)).Sub(va8.And((byte)(0x0F)));
                ShortVector prod16 = diff8.Mul(diff8).ReinterpretAsShorts();
                acc0 = acc0.Add(prod16.And((short)(0xFF)).Add(prod16.Lanewise(LSHR, 8)));
                // lower
                ByteVector diff8a = vb8.Lanewise(LSHR, 4).Sub(va8.Lanewise(LSHR, 4));
                ShortVector prod16a = diff8a.Mul(diff8a).ReinterpretAsShorts();
                acc1 = acc1.Add(prod16a.And((short)(0xFF)).Add(prod16a.Lanewise(LSHR, 8)));
            }

            IntVector intAcc0 = acc0.ReinterpretAsInts();
            IntVector intAcc1 = acc1.ReinterpretAsInts();
            sum += intAcc0.And(0xFFFF).Add(intAcc0.Lanewise(LSHR, 16)).Add(intAcc1.And(0xFFFF)).Add(intAcc1.Lanewise(LSHR, 16)).ReduceLanes(ADD);
        }

        return sum;
    }

    // On x86 we need at least 8 lanes so the overhead of the vector approach plus counting trues on
    // vector masks pays off. On aarch64 the vector path also beats the scalar fallback at 4 lanes
    // (Graviton2 on NEON-128 and Graviton4 on 128-bit SVE2), so enable it there too.
    private static readonly bool EnableFindNextGeqVectorOpto = IntSpecies.Length >= 8 || Constants.OsArch.Equals("aarch64");
    public int FindNextGEQ(int[] buffer, int target, int from, int to)
    {
        if (EnableFindNextGeqVectorOpto)
        {
            // This effectively implements the V1 intersection algorithm from
            // D. Lemire, L. Boytsov, N. Kurz SIMD Compression and the Intersection of Sorted Integers
            // with T = IntSpecies.length(), ie. T=8 with AVX2 and T=16 with AVX-512
            // https://arxiv.org/pdf/1401.6399
            for (; from + IntSpecies.Length < to; from += IntSpecies.Length + 1)
            {
                if (buffer[from + IntSpecies.Length] >= target)
                {
                    IntVector vector = IntVector.FromArray(IntSpecies, buffer, from);
                    VectorMask<int> mask = vector.Compare(VectorOperators.LT, target);
                    return from + mask.TrueCount();
                }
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

    public long Int4BitDotProduct(byte[] q, byte[] d)
    {
        if (!(q.Length == d.Length * 4))
            throw new InvalidOperationException("q.length==d.length*4");
        // 128 / 8 == 16
        if (d.Length >= 16)
        {
            if (VectorBitsize >= 256)
            {
                return Int4BitDotProduct256(q, d);
            }
            else if (VectorBitsize == 128)
            {
                return Int4BitDotProduct128(q, d);
            }
        }

        return DefaultVectorUtilSupport.Int4BitDotProductImpl(q, d);
    }

    internal static long Int4BitDotProduct256(byte[] q, byte[] d)
    {
        return Int4BitDotProduct256WithOffset(q, d, 0, d.Length);
    }

    public static long Int4BitDotProduct128(byte[] q, byte[] d)
    {
        return Int4BitDotProduct128WithOffset(q, d, 0, d.Length);
    }

    public long Int4DibitDotProduct(byte[] q, byte[] d)
    {
        if (!(q.Length == d.Length * 2))
            throw new InvalidOperationException("q.length==d.length*2");
        int stripeSize = d.Length / 2;
        if (stripeSize >= 16)
        {
            if (VectorBitsize >= 256)
            {
                return Int4DibitDotProduct256(q, d);
            }
            else if (VectorBitsize == 128)
            {
                return Int4DibitDotProduct128(q, d);
            }
        }

        return DefaultVectorUtilSupport.Int4DibitDotProductImpl(q, d);
    }

    internal static long Int4DibitDotProduct256(byte[] q, byte[] d)
    {
        int stripeSize = d.Length / 2;
        long ret0 = Int4BitDotProduct256WithOffset(q, d, 0, stripeSize);
        long ret1 = Int4BitDotProduct256WithOffset(q, d, stripeSize, stripeSize);
        return ret0 + (ret1 << 1);
    }

    internal static long Int4DibitDotProduct128(byte[] q, byte[] d)
    {
        int stripeSize = d.Length / 2;
        long ret0 = Int4BitDotProduct128WithOffset(q, d, 0, stripeSize);
        long ret1 = Int4BitDotProduct128WithOffset(q, d, stripeSize, stripeSize);
        return ret0 + (ret1 << 1);
    }

    private static long Int4BitDotProduct256WithOffset(byte[] q, byte[] d, int dOffset, int stripeSize)
    {
        long subRet0 = 0;
        long subRet1 = 0;
        long subRet2 = 0;
        long subRet3 = 0;
        int i = 0;
        if (stripeSize >= ByteVector.SPECIES_256.VectorByteSize() * 2)
        {
            int limit = ByteVector.SPECIES_256.LoopBound(stripeSize);
            var sum0 = LongVector.Zero(LongVector.SPECIES_256);
            var sum1 = LongVector.Zero(LongVector.SPECIES_256);
            var sum2 = LongVector.Zero(LongVector.SPECIES_256);
            var sum3 = LongVector.Zero(LongVector.SPECIES_256);
            for (; i < limit; i += ByteVector.SPECIES_256.Length)
            {
                var vq0 = ByteVector.FromArray(ByteSpecies256, q, i).ReinterpretAsLongs();
                var vq1 = ByteVector.FromArray(ByteSpecies256, q, i + stripeSize).ReinterpretAsLongs();
                var vq2 = ByteVector.FromArray(ByteSpecies256, q, i + stripeSize * 2).ReinterpretAsLongs();
                var vq3 = ByteVector.FromArray(ByteSpecies256, q, i + stripeSize * 3).ReinterpretAsLongs();
                var vd = ByteVector.FromArray(ByteSpecies256, d, dOffset + i).ReinterpretAsLongs();
                sum0 = sum0.Add(vq0.And(vd).Lanewise(VectorOperators.BIT_COUNT));
                sum1 = sum1.Add(vq1.And(vd).Lanewise(VectorOperators.BIT_COUNT));
                sum2 = sum2.Add(vq2.And(vd).Lanewise(VectorOperators.BIT_COUNT));
                sum3 = sum3.Add(vq3.And(vd).Lanewise(VectorOperators.BIT_COUNT));
            }

            subRet0 += sum0.ReduceLanes(VectorOperators.ADD);
            subRet1 += sum1.ReduceLanes(VectorOperators.ADD);
            subRet2 += sum2.ReduceLanes(VectorOperators.ADD);
            subRet3 += sum3.ReduceLanes(VectorOperators.ADD);
        }

        if (stripeSize - i >= ByteVector.SPECIES_128.VectorByteSize())
        {
            var sum0 = LongVector.Zero(LongVector.SPECIES_128);
            var sum1 = LongVector.Zero(LongVector.SPECIES_128);
            var sum2 = LongVector.Zero(LongVector.SPECIES_128);
            var sum3 = LongVector.Zero(LongVector.SPECIES_128);
            int limit = ByteVector.SPECIES_128.LoopBound(stripeSize);
            for (; i < limit; i += ByteVector.SPECIES_128.Length)
            {
                var vq0 = ByteVector.FromArray(ByteSpecies128, q, i).ReinterpretAsLongs();
                var vq1 = ByteVector.FromArray(ByteSpecies128, q, i + stripeSize).ReinterpretAsLongs();
                var vq2 = ByteVector.FromArray(ByteSpecies128, q, i + stripeSize * 2).ReinterpretAsLongs();
                var vq3 = ByteVector.FromArray(ByteSpecies128, q, i + stripeSize * 3).ReinterpretAsLongs();
                var vd = ByteVector.FromArray(ByteSpecies128, d, dOffset + i).ReinterpretAsLongs();
                sum0 = sum0.Add(vq0.And(vd).Lanewise(VectorOperators.BIT_COUNT));
                sum1 = sum1.Add(vq1.And(vd).Lanewise(VectorOperators.BIT_COUNT));
                sum2 = sum2.Add(vq2.And(vd).Lanewise(VectorOperators.BIT_COUNT));
                sum3 = sum3.Add(vq3.And(vd).Lanewise(VectorOperators.BIT_COUNT));
            }

            subRet0 += sum0.ReduceLanes(VectorOperators.ADD);
            subRet1 += sum1.ReduceLanes(VectorOperators.ADD);
            subRet2 += sum2.ReduceLanes(VectorOperators.ADD);
            subRet3 += sum3.ReduceLanes(VectorOperators.ADD);
        }

        // tail as bytes
        for (; i < stripeSize; i++)
        {
            subRet0 += Integer.BitCount((q[i] & d[dOffset + i]) & 0xFF);
            subRet1 += Integer.BitCount((q[i + stripeSize] & d[dOffset + i]) & 0xFF);
            subRet2 += Integer.BitCount((q[i + 2 * stripeSize] & d[dOffset + i]) & 0xFF);
            subRet3 += Integer.BitCount((q[i + 3 * stripeSize] & d[dOffset + i]) & 0xFF);
        }

        return subRet0 + (subRet1 << 1) + (subRet2 << 2) + (subRet3 << 3);
    }

    private static long Int4BitDotProduct128WithOffset(byte[] q, byte[] d, int dOffset, int stripeSize)
    {
        long subRet0 = 0;
        long subRet1 = 0;
        long subRet2 = 0;
        long subRet3 = 0;
        int i = 0;
        var sum0 = IntVector.Zero(IntVector.SPECIES_128);
        var sum1 = IntVector.Zero(IntVector.SPECIES_128);
        var sum2 = IntVector.Zero(IntVector.SPECIES_128);
        var sum3 = IntVector.Zero(IntVector.SPECIES_128);
        int limit = ByteVector.SPECIES_128.LoopBound(stripeSize);
        for (; i < limit; i += ByteVector.SPECIES_128.Length)
        {
            var vd = ByteVector.FromArray(ByteSpecies128, d, dOffset + i).ReinterpretAsInts();
            var vq0 = ByteVector.FromArray(ByteSpecies128, q, i).ReinterpretAsInts();
            var vq1 = ByteVector.FromArray(ByteSpecies128, q, i + stripeSize).ReinterpretAsInts();
            var vq2 = ByteVector.FromArray(ByteSpecies128, q, i + stripeSize * 2).ReinterpretAsInts();
            var vq3 = ByteVector.FromArray(ByteSpecies128, q, i + stripeSize * 3).ReinterpretAsInts();
            sum0 = sum0.Add(vd.And(vq0).Lanewise(VectorOperators.BIT_COUNT));
            sum1 = sum1.Add(vd.And(vq1).Lanewise(VectorOperators.BIT_COUNT));
            sum2 = sum2.Add(vd.And(vq2).Lanewise(VectorOperators.BIT_COUNT));
            sum3 = sum3.Add(vd.And(vq3).Lanewise(VectorOperators.BIT_COUNT));
        }

        subRet0 += sum0.ReduceLanes(VectorOperators.ADD);
        subRet1 += sum1.ReduceLanes(VectorOperators.ADD);
        subRet2 += sum2.ReduceLanes(VectorOperators.ADD);
        subRet3 += sum3.ReduceLanes(VectorOperators.ADD);
        // tail as bytes
        for (; i < stripeSize; i++)
        {
            int dValue = d[dOffset + i];
            subRet0 += Integer.BitCount((dValue & q[i]) & 0xFF);
            subRet1 += Integer.BitCount((dValue & q[i + stripeSize]) & 0xFF);
            subRet2 += Integer.BitCount((dValue & q[i + 2 * stripeSize]) & 0xFF);
            subRet3 += Integer.BitCount((dValue & q[i + 3 * stripeSize]) & 0xFF);
        }

        return subRet0 + (subRet1 << 1) + (subRet2 << 2) + (subRet3 << 3);
    }

    public float MinMaxScalarQuantize(float[] vector, byte[] dest, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        if (!(vector.Length == dest.Length))
            throw new InvalidOperationException("vector.length==dest.length");
        float correction = 0;
        int i = 0;
        // only vectorize if we have a viable ByteSpecies we can use for output
        if (VectorBitsize >= 256)
        {
            FloatVector sum = FloatVector.Zero(FloatSpecies);
            for (; i < FloatSpecies.LoopBound(vector.Length); i += FloatSpecies.Length)
            {
                FloatVector v = FloatVector.FromArray(FloatSpecies, vector, i);
                // Make sure the value is within the quantile range, cutting off the tails
                // see first parenthesis in equation: byte = (float - minQuantile) * 127/(maxQuantile -
                // minQuantile)
                FloatVector dxc = v.Min(maxQuantile).Max(minQuantile).Sub(minQuantile);
                // Scale the value to the range [0, 127], this is our quantized value
                // scale = 127/(maxQuantile - minQuantile)
                // Math.round rounds to positive infinity, so do the same by +0.5 then truncating to int
                Vector<int> roundedDxs = Fma(dxc, dxc.Broadcast(scale), dxc.Broadcast(0.5F)).Convert(VectorOperators.F2I, 0);
                // output this to the array
                ((ByteVector)(roundedDxs.CastShape(ByteSpecies, 0))).IntoArray(dest, i);
                // We multiply by `alpha` here to get the quantized value back into the original range
                // to aid in calculating the corrective offset
                FloatVector dxq = ((FloatVector)(roundedDxs.CastShape(FloatSpecies, 0))).Mul(alpha);
                // Calculate the corrective offset that needs to be applied to the score
                // in addition to the `byte * minQuantile * alpha` term in the equation
                // we add the `(dx - dxq) * dxq` term to account for the fact that the quantized value
                // will be rounded to the nearest whole number and lose some accuracy
                // Additionally, we account for the global correction of `minQuantile^2` in the equation
                sum = Fma(v.Sub(minQuantile / 2F), v.Broadcast(minQuantile), Fma(v.Sub(minQuantile).Sub(dxq), dxq, sum));
            }

            correction = sum.ReduceLanes(VectorOperators.ADD);
        }

        // complete the tail normally
        correction += new DefaultVectorUtilSupport.ScalarQuantizer(alpha, scale, minQuantile, maxQuantile).Quantize(vector, dest, i);
        return correction;
    }

    public float RecalculateScalarQuantizationOffset(byte[] vector, float oldAlpha, float oldMinQuantile, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        float correction = 0;
        int i = 0;
        // only vectorize if we have a viable ByteSpecies that we can use
        if (VectorBitsize >= 256)
        {
            FloatVector sum = FloatVector.Zero(FloatSpecies);
            for (; i < ByteSpecies.LoopBound(vector.Length); i += ByteSpecies.Length)
            {
                FloatVector fv = (FloatVector)(ByteVector.FromArray(ByteSpecies, vector, i).ConvertShape(ZERO_EXTEND_B2S, ShortSpecies, 0).CastShape(FloatSpecies, 0));
                // undo the old quantization
                FloatVector v = Fma(fv, fv.Broadcast(oldAlpha), fv.Broadcast(oldMinQuantile));
                // same operations as in quantize above
                FloatVector dxc = v.Min(maxQuantile).Max(minQuantile).Sub(minQuantile);
                Vector<int> roundedDxs = Fma(dxc, dxc.Broadcast(scale), dxc.Broadcast(0.5F)).Convert(VectorOperators.F2I, 0);
                FloatVector dxq = ((FloatVector)(roundedDxs.CastShape(FloatSpecies, 0))).Mul(alpha);
                sum = Fma(v.Sub(minQuantile / 2F), v.Broadcast(minQuantile), Fma(v.Sub(minQuantile).Sub(dxq), dxq, sum));
            }

            correction = sum.ReduceLanes(VectorOperators.ADD);
        }

        // complete the tail normally
        correction += new DefaultVectorUtilSupport.ScalarQuantizer(alpha, scale, minQuantile, maxQuantile).RecalculateOffset(vector, i, oldAlpha, oldMinQuantile);
        return correction;
    }

    [SuppressForbidden(reason: "Uses compress and cast only where fast and carefully contained")]
    public int FilterByScore(int[] docBuffer, double[] scoreBuffer, double minScoreInclusive, int upTo)
    {
        int newUpto = 0;
        int i = 0;
        if (Constants.HasFastCompressMaskCast)
        {
            for (int bound = DoubleSpecies.LoopBound(upTo); i < bound; i += DoubleSpecies.Length)
            {
                DoubleVector scoreVector = DoubleVector.FromArray(DoubleSpecies, scoreBuffer, i);
                IntVector docVector = IntVector.FromArray(IntForDoubleSpecies, docBuffer, i);
                VectorMask<double> mask = scoreVector.Compare(VectorOperators.GE, minScoreInclusive);
                scoreVector.Compress(mask).IntoArray(scoreBuffer, newUpto);
                docVector.Compress(mask.Cast(IntForDoubleSpecies)).IntoArray(docBuffer, newUpto);
                newUpto += mask.TrueCount();
            }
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

        float invNorm = 1.0F / (float)(Math.Sqrt(squaredNorm));
        int i = 0;
        // if the array size is large (> 2x platform vector size), it's worth the overhead to vectorize
        if (v.Length > 2 * FloatSpecies.Length)
        {
            i += FloatSpecies.LoopBound(v.Length);
            L2normalizeBody(v, invNorm, i);
        }

        for (; i < v.Length; i++)
        {
            v[i] *= invNorm;
        }

        return v;
    }

    private void L2normalizeBody(float[] v, float invNorm, int limit)
    {
        FloatVector invNormVector = FloatVector.Broadcast(FloatSpecies, invNorm);
        int i = 0;
        int unrolledLimit = limit - 3 * FloatSpecies.Length;
        for (; i < unrolledLimit; i += 4 * FloatSpecies.Length)
        {
            FloatVector.FromArray(FloatSpecies, v, i).Mul(invNormVector).IntoArray(v, i);
            FloatVector.FromArray(FloatSpecies, v, i + FloatSpecies.Length).Mul(invNormVector).IntoArray(v, i + FloatSpecies.Length);
            FloatVector.FromArray(FloatSpecies, v, i + 2 * FloatSpecies.Length).Mul(invNormVector).IntoArray(v, i + 2 * FloatSpecies.Length);
            FloatVector.FromArray(FloatSpecies, v, i + 3 * FloatSpecies.Length).Mul(invNormVector).IntoArray(v, i + 3 * FloatSpecies.Length);
        }

        for (; i < limit; i += FloatSpecies.Length)
        {
            FloatVector.FromArray(FloatSpecies, v, i).Mul(invNormVector).IntoArray(v, i);
        }
    }

    private static readonly bool Expand8VectorOptimization = IntSpecies.Length >= 4;
    public void Expand8(int[] arr)
    {
        // BlockSize is 256
        if (Expand8VectorOptimization)
        {
            for (int i = 0; i < 64; i += IntSpecies.Length)
            {
                IntVector v = IntVector.FromArray(IntSpecies, arr, i);
                v.Lanewise(LSHR, 24).IntoArray(arr, i);
                v.Lanewise(LSHR, 16).And(0xFF).IntoArray(arr, 64 + i);
                v.Lanewise(LSHR, 8).And(0xFF).IntoArray(arr, 128 + i);
                v.And(0xFF).IntoArray(arr, 192 + i);
            }
        }
        else
        {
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
}
