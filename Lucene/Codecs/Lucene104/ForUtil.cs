using Lucene.Store;
using Lucene.Internal.Vectorization;
using Lucene.Util;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// Inspired from https://fulmicoton.com/posts/bitpacking/ Encodes multiple integers in one to get
/// SIMD-like speedups. If bitsPerValue &lt;= 8 then we pack 4 ints per Java int else if bitsPerValue
/// &lt;= 16 we pack 2 ints per Java int else we do scalar operations.
/// </summary>
public sealed class ForUtil
{
    /// <summary>
    /// Number of integers per block.
    /// </summary>
    public static readonly int BlockSize = 256;
    internal static readonly int BlockSizeLog2 = 8;
    internal static int ExpandMask16(int mask16)
    {
        return mask16 | (mask16 << 16);
    }

    internal static int ExpandMask8(int mask8)
    {
        return ExpandMask16(mask8 | (mask8 << 8));
    }

    internal static int Mask32(int bitsPerValue)
    {
        return (1 << bitsPerValue) - 1;
    }

    internal static int Mask16(int bitsPerValue)
    {
        return ExpandMask16((1 << bitsPerValue) - 1);
    }

    internal static int Mask8(int bitsPerValue)
    {
        return ExpandMask8((1 << bitsPerValue) - 1);
    }

    internal static void Expand8(int[] arr)
    {
        VectorUtil.Expand8(arr);
    }

    internal static void Collapse8(int[] arr)
    {
        for (int i = 0; i < 64; ++i)
        {
            arr[i] = (arr[i] << 24) | (arr[64 + i] << 16) | (arr[128 + i] << 8) | arr[192 + i];
        }
    }

    internal static void Expand16(int[] arr)
    {
        for (int i = 0; i < 128; ++i)
        {
            int l = arr[i];
            arr[i] = (l >>> 16) & 0xFFFF;
            arr[128 + i] = l & 0xFFFF;
        }
    }

    internal static void Collapse16(int[] arr)
    {
        for (int i = 0; i < 128; ++i)
        {
            arr[i] = (arr[i] << 16) | arr[128 + i];
        }
    }

    private readonly int[] tmp = new int[BlockSize];
    /// <summary>
    /// Encode 256 integers from <c>ints</c> into <c>out</c>.
    /// </summary>
    internal void Encode(int[] ints, int bitsPerValue, DataOutput @out)
    {
        int nextPrimitive;
        if (bitsPerValue <= 8)
        {
            nextPrimitive = 8;
            Collapse8(ints);
        }
        else if (bitsPerValue <= 16)
        {
            nextPrimitive = 16;
            Collapse16(ints);
        }
        else
        {
            nextPrimitive = 32;
        }

        Encode(ints, bitsPerValue, nextPrimitive, @out, tmp);
    }

    internal static void Encode(int[] ints, int bitsPerValue, int primitiveSize, DataOutput @out, int[] tmp)
    {
        int numInts = BlockSize * primitiveSize / (sizeof(int) * 8);
        int numIntsPerShift = bitsPerValue * 8;
        int idx = 0;
        int shift = primitiveSize - bitsPerValue;
        for (int i = 0; i < numIntsPerShift; ++i)
        {
            tmp[i] = ints[idx++] << shift;
        }

        for (shift = shift - bitsPerValue; shift >= 0; shift -= bitsPerValue)
        {
            for (int i = 0; i < numIntsPerShift; ++i)
            {
                tmp[i] |= ints[idx++] << shift;
            }
        }

        int remainingBitsPerInt = shift + bitsPerValue;
        int maskRemainingBitsPerInt;
        if (primitiveSize == 8)
        {
            maskRemainingBitsPerInt = Masks8[remainingBitsPerInt];
        }
        else if (primitiveSize == 16)
        {
            maskRemainingBitsPerInt = Masks16[remainingBitsPerInt];
        }
        else
        {
            maskRemainingBitsPerInt = Masks32[remainingBitsPerInt];
        }

        int tmpIdx = 0;
        int remainingBitsPerValue = bitsPerValue;
        while (idx < numInts)
        {
            if (remainingBitsPerValue >= remainingBitsPerInt)
            {
                remainingBitsPerValue -= remainingBitsPerInt;
                tmp[tmpIdx++] |= (ints[idx] >>> remainingBitsPerValue) & maskRemainingBitsPerInt;
                if (remainingBitsPerValue == 0)
                {
                    idx++;
                    remainingBitsPerValue = bitsPerValue;
                }
            }
            else
            {
                int mask1, mask2;
                if (primitiveSize == 8)
                {
                    mask1 = Masks8[remainingBitsPerValue];
                    mask2 = Masks8[remainingBitsPerInt - remainingBitsPerValue];
                }
                else if (primitiveSize == 16)
                {
                    mask1 = Masks16[remainingBitsPerValue];
                    mask2 = Masks16[remainingBitsPerInt - remainingBitsPerValue];
                }
                else
                {
                    mask1 = Masks32[remainingBitsPerValue];
                    mask2 = Masks32[remainingBitsPerInt - remainingBitsPerValue];
                }

                tmp[tmpIdx] |= (ints[idx++] & mask1) << (remainingBitsPerInt - remainingBitsPerValue);
                remainingBitsPerValue = bitsPerValue - remainingBitsPerInt + remainingBitsPerValue;
                tmp[tmpIdx++] |= (ints[idx] >>> remainingBitsPerValue) & mask2;
            }
        }

        for (int i = 0; i < numIntsPerShift; ++i)
        {
            @out.WriteInt(tmp[i]);
        }
    }

    /// <summary>
    /// Number of bytes required to encode 256 integers of <c>bitsPerValue</c> bits per value.
    /// </summary>
    internal static int NumBytes(int bitsPerValue)
    {
        return bitsPerValue << (BlockSizeLog2 - 3);
    }

    internal static void DecodeSlow<T>(int bitsPerValue, ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        int numInts = bitsPerValue << 3;
        int mask = Masks32[bitsPerValue];
        pdu.SplitInts(numInts, ints, 32 - bitsPerValue, 32, mask, tmp, 0, -1);
        int remainingBitsPerInt = 32 - bitsPerValue;
        int mask32RemainingBitsPerInt = Masks32[remainingBitsPerInt];
        int tmpIdx = 0;
        int remainingBits = remainingBitsPerInt;
        for (int intsIdx = numInts; intsIdx < BlockSize; ++intsIdx)
        {
            int b = bitsPerValue - remainingBits;
            int l = (tmp[tmpIdx++] & Masks32[remainingBits]) << b;
            while (b >= remainingBitsPerInt)
            {
                b -= remainingBitsPerInt;
                l |= (tmp[tmpIdx++] & mask32RemainingBitsPerInt) << b;
            }

            if (b > 0)
            {
                l |= (tmp[tmpIdx] >>> (remainingBitsPerInt - b)) & Masks32[b];
                remainingBits = remainingBitsPerInt - b;
            }
            else
            {
                remainingBits = remainingBitsPerInt;
            }

            ints[intsIdx] = l;
        }
    }

    internal static readonly int[] Masks8 = Enumerable.Range(0, 8).Select(Mask8).ToArray();
    internal static readonly int[] Masks16 = Enumerable.Range(0, 16).Select(Mask16).ToArray();
    internal static readonly int[] Masks32 = Enumerable.Range(0, 32).Select(Mask32).ToArray();

    // mark values in array as final ints to avoid the cost of reading array, arrays should only be
    // used when the idx is a variable
    internal static readonly int Mask8_1 = Masks8[1];
    internal static readonly int Mask8_2 = Masks8[2];
    internal static readonly int Mask8_3 = Masks8[3];
    internal static readonly int Mask8_4 = Masks8[4];
    internal static readonly int Mask8_5 = Masks8[5];
    internal static readonly int Mask8_6 = Masks8[6];
    internal static readonly int Mask8_7 = Masks8[7];
    internal static readonly int Mask16_1 = Masks16[1];
    internal static readonly int Mask16_2 = Masks16[2];
    internal static readonly int Mask16_3 = Masks16[3];
    internal static readonly int Mask16_4 = Masks16[4];
    internal static readonly int Mask16_5 = Masks16[5];
    internal static readonly int Mask16_6 = Masks16[6];
    internal static readonly int Mask16_7 = Masks16[7];
    internal static readonly int Mask16_8 = Masks16[8];
    internal static readonly int Mask16_9 = Masks16[9];
    internal static readonly int Mask16_10 = Masks16[10];
    internal static readonly int Mask16_11 = Masks16[11];
    internal static readonly int Mask16_12 = Masks16[12];
    internal static readonly int Mask16_13 = Masks16[13];
    internal static readonly int Mask16_14 = Masks16[14];
    internal static readonly int Mask16_15 = Masks16[15];
    internal static readonly int Mask32_1 = Masks32[1];
    internal static readonly int Mask32_2 = Masks32[2];
    internal static readonly int Mask32_3 = Masks32[3];
    internal static readonly int Mask32_4 = Masks32[4];
    internal static readonly int Mask32_5 = Masks32[5];
    internal static readonly int Mask32_6 = Masks32[6];
    internal static readonly int Mask32_7 = Masks32[7];
    internal static readonly int Mask32_8 = Masks32[8];
    internal static readonly int Mask32_9 = Masks32[9];
    internal static readonly int Mask32_10 = Masks32[10];
    internal static readonly int Mask32_11 = Masks32[11];
    internal static readonly int Mask32_12 = Masks32[12];
    internal static readonly int Mask32_13 = Masks32[13];
    internal static readonly int Mask32_14 = Masks32[14];
    internal static readonly int Mask32_15 = Masks32[15];
    internal static readonly int Mask32_16 = Masks32[16];
    /// <summary>
    /// Decode 256 integers into <c>ints</c>.
    /// </summary>
    internal void Decode(int bitsPerValue, PostingDecodingUtil pdu, int[] ints)
    {
        var bytes = new StreamedPostings(pdu);
        Decode(bitsPerValue, ref bytes, ints);
    }

    internal void Decode<T>(int bitsPerValue, ref T pdu, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        switch (bitsPerValue)
        {
            case 1:
                Decode1(ref pdu, ints);
                Expand8(ints);
                break;
            case 2:
                Decode2(ref pdu, ints);
                Expand8(ints);
                break;
            case 3:
                Decode3(ref pdu, tmp, ints);
                Expand8(ints);
                break;
            case 4:
                Decode4(ref pdu, ints);
                Expand8(ints);
                break;
            case 5:
                Decode5(ref pdu, tmp, ints);
                Expand8(ints);
                break;
            case 6:
                Decode6(ref pdu, tmp, ints);
                Expand8(ints);
                break;
            case 7:
                Decode7(ref pdu, tmp, ints);
                Expand8(ints);
                break;
            case 8:
                Decode8(ref pdu, ints);
                Expand8(ints);
                break;
            case 9:
                Decode9(ref pdu, tmp, ints);
                Expand16(ints);
                break;
            case 10:
                Decode10(ref pdu, tmp, ints);
                Expand16(ints);
                break;
            case 11:
                Decode11(ref pdu, tmp, ints);
                Expand16(ints);
                break;
            case 12:
                Decode12(ref pdu, tmp, ints);
                Expand16(ints);
                break;
            case 13:
                Decode13(ref pdu, tmp, ints);
                Expand16(ints);
                break;
            case 14:
                Decode14(ref pdu, tmp, ints);
                Expand16(ints);
                break;
            case 15:
                Decode15(ref pdu, tmp, ints);
                Expand16(ints);
                break;
            case 16:
                Decode16(ref pdu, ints);
                Expand16(ints);
                break;
            default:
                DecodeSlow(bitsPerValue, ref pdu, tmp, ints);
                break;
        }
    }

    internal static void Decode1<T>(ref T pdu, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(8, ints, 7, 1, Mask8_1, ints, 56, Mask8_1);
    }

    internal static void Decode2<T>(ref T pdu, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(16, ints, 6, 2, Mask8_2, ints, 48, Mask8_2);
    }

    internal static void Decode3<T>(ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(24, ints, 5, 3, Mask8_3, tmp, 0, Mask8_2);
        for (int iter = 0, tmpIdx = 0, intsIdx = 48; iter < 8; ++iter, tmpIdx += 3, intsIdx += 2)
        {
            int l0 = tmp[tmpIdx + 0] << 1;
            l0 |= (tmp[tmpIdx + 1] >>> 1) & Mask8_1;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 1] & Mask8_1) << 2;
            l1 |= tmp[tmpIdx + 2] << 0;
            ints[intsIdx + 1] = l1;
        }
    }

    internal static void Decode4<T>(ref T pdu, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(32, ints, 4, 4, Mask8_4, ints, 32, Mask8_4);
    }

    internal static void Decode5<T>(ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(40, ints, 3, 5, Mask8_5, tmp, 0, Mask8_3);
        for (int iter = 0, tmpIdx = 0, intsIdx = 40; iter < 8; ++iter, tmpIdx += 5, intsIdx += 3)
        {
            int l0 = tmp[tmpIdx + 0] << 2;
            l0 |= (tmp[tmpIdx + 1] >>> 1) & Mask8_2;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 1] & Mask8_1) << 4;
            l1 |= tmp[tmpIdx + 2] << 1;
            l1 |= (tmp[tmpIdx + 3] >>> 2) & Mask8_1;
            ints[intsIdx + 1] = l1;
            int l2 = (tmp[tmpIdx + 3] & Mask8_2) << 3;
            l2 |= tmp[tmpIdx + 4] << 0;
            ints[intsIdx + 2] = l2;
        }
    }

    internal static void Decode6<T>(ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(48, ints, 2, 6, Mask8_6, tmp, 0, Mask8_2);
        for (int iter = 0, tmpIdx = 0, intsIdx = 48; iter < 16; ++iter, tmpIdx += 3, intsIdx += 1)
        {
            int l0 = tmp[tmpIdx + 0] << 4;
            l0 |= tmp[tmpIdx + 1] << 2;
            l0 |= tmp[tmpIdx + 2] << 0;
            ints[intsIdx + 0] = l0;
        }
    }

    internal static void Decode7<T>(ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(56, ints, 1, 7, Mask8_7, tmp, 0, Mask8_1);
        for (int iter = 0, tmpIdx = 0, intsIdx = 56; iter < 8; ++iter, tmpIdx += 7, intsIdx += 1)
        {
            int l0 = tmp[tmpIdx + 0] << 6;
            l0 |= tmp[tmpIdx + 1] << 5;
            l0 |= tmp[tmpIdx + 2] << 4;
            l0 |= tmp[tmpIdx + 3] << 3;
            l0 |= tmp[tmpIdx + 4] << 2;
            l0 |= tmp[tmpIdx + 5] << 1;
            l0 |= tmp[tmpIdx + 6] << 0;
            ints[intsIdx + 0] = l0;
        }
    }

    internal static void Decode8<T>(ref T pdu, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.ReadInts(ints, 64);
    }

    internal static void Decode9<T>(ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(72, ints, 7, 9, Mask16_9, tmp, 0, Mask16_7);
        for (int iter = 0, tmpIdx = 0, intsIdx = 72; iter < 8; ++iter, tmpIdx += 9, intsIdx += 7)
        {
            int l0 = tmp[tmpIdx + 0] << 2;
            l0 |= (tmp[tmpIdx + 1] >>> 5) & Mask16_2;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 1] & Mask16_5) << 4;
            l1 |= (tmp[tmpIdx + 2] >>> 3) & Mask16_4;
            ints[intsIdx + 1] = l1;
            int l2 = (tmp[tmpIdx + 2] & Mask16_3) << 6;
            l2 |= (tmp[tmpIdx + 3] >>> 1) & Mask16_6;
            ints[intsIdx + 2] = l2;
            int l3 = (tmp[tmpIdx + 3] & Mask16_1) << 8;
            l3 |= tmp[tmpIdx + 4] << 1;
            l3 |= (tmp[tmpIdx + 5] >>> 6) & Mask16_1;
            ints[intsIdx + 3] = l3;
            int l4 = (tmp[tmpIdx + 5] & Mask16_6) << 3;
            l4 |= (tmp[tmpIdx + 6] >>> 4) & Mask16_3;
            ints[intsIdx + 4] = l4;
            int l5 = (tmp[tmpIdx + 6] & Mask16_4) << 5;
            l5 |= (tmp[tmpIdx + 7] >>> 2) & Mask16_5;
            ints[intsIdx + 5] = l5;
            int l6 = (tmp[tmpIdx + 7] & Mask16_2) << 7;
            l6 |= tmp[tmpIdx + 8] << 0;
            ints[intsIdx + 6] = l6;
        }
    }

    internal static void Decode10<T>(ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(80, ints, 6, 10, Mask16_10, tmp, 0, Mask16_6);
        for (int iter = 0, tmpIdx = 0, intsIdx = 80; iter < 16; ++iter, tmpIdx += 5, intsIdx += 3)
        {
            int l0 = tmp[tmpIdx + 0] << 4;
            l0 |= (tmp[tmpIdx + 1] >>> 2) & Mask16_4;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 1] & Mask16_2) << 8;
            l1 |= tmp[tmpIdx + 2] << 2;
            l1 |= (tmp[tmpIdx + 3] >>> 4) & Mask16_2;
            ints[intsIdx + 1] = l1;
            int l2 = (tmp[tmpIdx + 3] & Mask16_4) << 6;
            l2 |= tmp[tmpIdx + 4] << 0;
            ints[intsIdx + 2] = l2;
        }
    }

    internal static void Decode11<T>(ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(88, ints, 5, 11, Mask16_11, tmp, 0, Mask16_5);
        for (int iter = 0, tmpIdx = 0, intsIdx = 88; iter < 8; ++iter, tmpIdx += 11, intsIdx += 5)
        {
            int l0 = tmp[tmpIdx + 0] << 6;
            l0 |= tmp[tmpIdx + 1] << 1;
            l0 |= (tmp[tmpIdx + 2] >>> 4) & Mask16_1;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 2] & Mask16_4) << 7;
            l1 |= tmp[tmpIdx + 3] << 2;
            l1 |= (tmp[tmpIdx + 4] >>> 3) & Mask16_2;
            ints[intsIdx + 1] = l1;
            int l2 = (tmp[tmpIdx + 4] & Mask16_3) << 8;
            l2 |= tmp[tmpIdx + 5] << 3;
            l2 |= (tmp[tmpIdx + 6] >>> 2) & Mask16_3;
            ints[intsIdx + 2] = l2;
            int l3 = (tmp[tmpIdx + 6] & Mask16_2) << 9;
            l3 |= tmp[tmpIdx + 7] << 4;
            l3 |= (tmp[tmpIdx + 8] >>> 1) & Mask16_4;
            ints[intsIdx + 3] = l3;
            int l4 = (tmp[tmpIdx + 8] & Mask16_1) << 10;
            l4 |= tmp[tmpIdx + 9] << 5;
            l4 |= tmp[tmpIdx + 10] << 0;
            ints[intsIdx + 4] = l4;
        }
    }

    internal static void Decode12<T>(ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(96, ints, 4, 12, Mask16_12, tmp, 0, Mask16_4);
        for (int iter = 0, tmpIdx = 0, intsIdx = 96; iter < 32; ++iter, tmpIdx += 3, intsIdx += 1)
        {
            int l0 = tmp[tmpIdx + 0] << 8;
            l0 |= tmp[tmpIdx + 1] << 4;
            l0 |= tmp[tmpIdx + 2] << 0;
            ints[intsIdx + 0] = l0;
        }
    }

    internal static void Decode13<T>(ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(104, ints, 3, 13, Mask16_13, tmp, 0, Mask16_3);
        for (int iter = 0, tmpIdx = 0, intsIdx = 104; iter < 8; ++iter, tmpIdx += 13, intsIdx += 3)
        {
            int l0 = tmp[tmpIdx + 0] << 10;
            l0 |= tmp[tmpIdx + 1] << 7;
            l0 |= tmp[tmpIdx + 2] << 4;
            l0 |= tmp[tmpIdx + 3] << 1;
            l0 |= (tmp[tmpIdx + 4] >>> 2) & Mask16_1;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 4] & Mask16_2) << 11;
            l1 |= tmp[tmpIdx + 5] << 8;
            l1 |= tmp[tmpIdx + 6] << 5;
            l1 |= tmp[tmpIdx + 7] << 2;
            l1 |= (tmp[tmpIdx + 8] >>> 1) & Mask16_2;
            ints[intsIdx + 1] = l1;
            int l2 = (tmp[tmpIdx + 8] & Mask16_1) << 12;
            l2 |= tmp[tmpIdx + 9] << 9;
            l2 |= tmp[tmpIdx + 10] << 6;
            l2 |= tmp[tmpIdx + 11] << 3;
            l2 |= tmp[tmpIdx + 12] << 0;
            ints[intsIdx + 2] = l2;
        }
    }

    internal static void Decode14<T>(ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(112, ints, 2, 14, Mask16_14, tmp, 0, Mask16_2);
        for (int iter = 0, tmpIdx = 0, intsIdx = 112; iter < 16; ++iter, tmpIdx += 7, intsIdx += 1)
        {
            int l0 = tmp[tmpIdx + 0] << 12;
            l0 |= tmp[tmpIdx + 1] << 10;
            l0 |= tmp[tmpIdx + 2] << 8;
            l0 |= tmp[tmpIdx + 3] << 6;
            l0 |= tmp[tmpIdx + 4] << 4;
            l0 |= tmp[tmpIdx + 5] << 2;
            l0 |= tmp[tmpIdx + 6] << 0;
            ints[intsIdx + 0] = l0;
        }
    }

    internal static void Decode15<T>(ref T pdu, int[] tmp, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.SplitInts(120, ints, 1, 15, Mask16_15, tmp, 0, Mask16_1);
        for (int iter = 0, tmpIdx = 0, intsIdx = 120; iter < 8; ++iter, tmpIdx += 15, intsIdx += 1)
        {
            int l0 = tmp[tmpIdx + 0] << 14;
            l0 |= tmp[tmpIdx + 1] << 13;
            l0 |= tmp[tmpIdx + 2] << 12;
            l0 |= tmp[tmpIdx + 3] << 11;
            l0 |= tmp[tmpIdx + 4] << 10;
            l0 |= tmp[tmpIdx + 5] << 9;
            l0 |= tmp[tmpIdx + 6] << 8;
            l0 |= tmp[tmpIdx + 7] << 7;
            l0 |= tmp[tmpIdx + 8] << 6;
            l0 |= tmp[tmpIdx + 9] << 5;
            l0 |= tmp[tmpIdx + 10] << 4;
            l0 |= tmp[tmpIdx + 11] << 3;
            l0 |= tmp[tmpIdx + 12] << 2;
            l0 |= tmp[tmpIdx + 13] << 1;
            l0 |= tmp[tmpIdx + 14] << 0;
            ints[intsIdx + 0] = l0;
        }
    }

    internal static void Decode16<T>(ref T pdu, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        pdu.ReadInts(ints, 128);
    }
}
