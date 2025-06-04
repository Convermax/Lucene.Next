using Lucene.Internal.Vectorization;
using Lucene.Store;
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

namespace Lucene.Codecs.Lucene104;
public sealed class ForUtil
{
    /// <summary>
    /// Number of integers per block.
    /// </summary>
    public static readonly int BLOCK_SIZE = 256;
    internal static readonly int BLOCK_SIZE_LOG2 = 8;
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

    private readonly int[] tmp = new int[BLOCK_SIZE];
    /// <summary>
    /// Encode 256 integers from {@code ints} into {@code out}.
    /// </summary>
    internal void Encode(int[] ints, int bitsPerValue, Lucene.Store.DataOutput @out)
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

    internal static void Encode(int[] ints, int bitsPerValue, int primitiveSize, Lucene.Store.DataOutput @out, int[] tmp)
    {
        int numInts = BLOCK_SIZE * primitiveSize / (sizeof(int) * 8);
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
            maskRemainingBitsPerInt = MASKS8[remainingBitsPerInt];
        }
        else if (primitiveSize == 16)
        {
            maskRemainingBitsPerInt = MASKS16[remainingBitsPerInt];
        }
        else
        {
            maskRemainingBitsPerInt = MASKS32[remainingBitsPerInt];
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
                    mask1 = MASKS8[remainingBitsPerValue];
                    mask2 = MASKS8[remainingBitsPerInt - remainingBitsPerValue];
                }
                else if (primitiveSize == 16)
                {
                    mask1 = MASKS16[remainingBitsPerValue];
                    mask2 = MASKS16[remainingBitsPerInt - remainingBitsPerValue];
                }
                else
                {
                    mask1 = MASKS32[remainingBitsPerValue];
                    mask2 = MASKS32[remainingBitsPerInt - remainingBitsPerValue];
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
    /// Number of bytes required to encode 256 integers of {@code bitsPerValue} bits per value.
    /// </summary>
    internal static int NumBytes(int bitsPerValue)
    {
        return bitsPerValue << (BLOCK_SIZE_LOG2 - 3);
    }

    internal static void DecodeSlow(int bitsPerValue, PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        int numInts = bitsPerValue << 3;
        int mask = MASKS32[bitsPerValue];
        pdu.SplitInts(numInts, ints, 32 - bitsPerValue, 32, mask, tmp, 0, -1);
        int remainingBitsPerInt = 32 - bitsPerValue;
        int mask32RemainingBitsPerInt = MASKS32[remainingBitsPerInt];
        int tmpIdx = 0;
        int remainingBits = remainingBitsPerInt;
        for (int intsIdx = numInts; intsIdx < BLOCK_SIZE; ++intsIdx)
        {
            int b = bitsPerValue - remainingBits;
            int l = (tmp[tmpIdx++] & MASKS32[remainingBits]) << b;
            while (b >= remainingBitsPerInt)
            {
                b -= remainingBitsPerInt;
                l |= (tmp[tmpIdx++] & mask32RemainingBitsPerInt) << b;
            }

            if (b > 0)
            {
                l |= (tmp[tmpIdx] >>> (remainingBitsPerInt - b)) & MASKS32[b];
                remainingBits = remainingBitsPerInt - b;
            }
            else
            {
                remainingBits = remainingBitsPerInt;
            }

            ints[intsIdx] = l;
        }
    }

    internal static readonly int[] MASKS8 = new int[8];
    internal static readonly int[] MASKS16 = new int[16];
    internal static readonly int[] MASKS32 = new int[32];
    static ForUtil()
    {
        for (int i = 0; i < 8; ++i)
        {
            MASKS8[i] = Mask8(i);
        }

        for (int i = 0; i < 16; ++i)
        {
            MASKS16[i] = Mask16(i);
        }

        for (int i = 0; i < 32; ++i)
        {
            MASKS32[i] = Mask32(i);
        }
    }

    // mark values in array as final ints to avoid the cost of reading array, arrays should only be
    // used when the idx is a variable
    internal static readonly int MASK8_1 = MASKS8[1];
    internal static readonly int MASK8_2 = MASKS8[2];
    internal static readonly int MASK8_3 = MASKS8[3];
    internal static readonly int MASK8_4 = MASKS8[4];
    internal static readonly int MASK8_5 = MASKS8[5];
    internal static readonly int MASK8_6 = MASKS8[6];
    internal static readonly int MASK8_7 = MASKS8[7];
    internal static readonly int MASK16_1 = MASKS16[1];
    internal static readonly int MASK16_2 = MASKS16[2];
    internal static readonly int MASK16_3 = MASKS16[3];
    internal static readonly int MASK16_4 = MASKS16[4];
    internal static readonly int MASK16_5 = MASKS16[5];
    internal static readonly int MASK16_6 = MASKS16[6];
    internal static readonly int MASK16_7 = MASKS16[7];
    internal static readonly int MASK16_8 = MASKS16[8];
    internal static readonly int MASK16_9 = MASKS16[9];
    internal static readonly int MASK16_10 = MASKS16[10];
    internal static readonly int MASK16_11 = MASKS16[11];
    internal static readonly int MASK16_12 = MASKS16[12];
    internal static readonly int MASK16_13 = MASKS16[13];
    internal static readonly int MASK16_14 = MASKS16[14];
    internal static readonly int MASK16_15 = MASKS16[15];
    internal static readonly int MASK32_1 = MASKS32[1];
    internal static readonly int MASK32_2 = MASKS32[2];
    internal static readonly int MASK32_3 = MASKS32[3];
    internal static readonly int MASK32_4 = MASKS32[4];
    internal static readonly int MASK32_5 = MASKS32[5];
    internal static readonly int MASK32_6 = MASKS32[6];
    internal static readonly int MASK32_7 = MASKS32[7];
    internal static readonly int MASK32_8 = MASKS32[8];
    internal static readonly int MASK32_9 = MASKS32[9];
    internal static readonly int MASK32_10 = MASKS32[10];
    internal static readonly int MASK32_11 = MASKS32[11];
    internal static readonly int MASK32_12 = MASKS32[12];
    internal static readonly int MASK32_13 = MASKS32[13];
    internal static readonly int MASK32_14 = MASKS32[14];
    internal static readonly int MASK32_15 = MASKS32[15];
    internal static readonly int MASK32_16 = MASKS32[16];
    /// <summary>
    /// Decode 256 integers into {@code ints}.
    /// </summary>
    internal void Decode(int bitsPerValue, PostingDecodingUtil pdu, int[] ints)
    {
        switch (bitsPerValue)
        {
            case 1:
                Decode1(pdu, ints);
                Expand8(ints);
                break;
            case 2:
                Decode2(pdu, ints);
                Expand8(ints);
                break;
            case 3:
                Decode3(pdu, tmp, ints);
                Expand8(ints);
                break;
            case 4:
                Decode4(pdu, ints);
                Expand8(ints);
                break;
            case 5:
                Decode5(pdu, tmp, ints);
                Expand8(ints);
                break;
            case 6:
                Decode6(pdu, tmp, ints);
                Expand8(ints);
                break;
            case 7:
                Decode7(pdu, tmp, ints);
                Expand8(ints);
                break;
            case 8:
                Decode8(pdu, ints);
                Expand8(ints);
                break;
            case 9:
                Decode9(pdu, tmp, ints);
                Expand16(ints);
                break;
            case 10:
                Decode10(pdu, tmp, ints);
                Expand16(ints);
                break;
            case 11:
                Decode11(pdu, tmp, ints);
                Expand16(ints);
                break;
            case 12:
                Decode12(pdu, tmp, ints);
                Expand16(ints);
                break;
            case 13:
                Decode13(pdu, tmp, ints);
                Expand16(ints);
                break;
            case 14:
                Decode14(pdu, tmp, ints);
                Expand16(ints);
                break;
            case 15:
                Decode15(pdu, tmp, ints);
                Expand16(ints);
                break;
            case 16:
                Decode16(pdu, ints);
                Expand16(ints);
                break;
            default:
                DecodeSlow(bitsPerValue, pdu, tmp, ints);
                break;
        }
    }

    internal static void Decode1(PostingDecodingUtil pdu, int[] ints)
    {
        pdu.SplitInts(8, ints, 7, 1, MASK8_1, ints, 56, MASK8_1);
    }

    internal static void Decode2(PostingDecodingUtil pdu, int[] ints)
    {
        pdu.SplitInts(16, ints, 6, 2, MASK8_2, ints, 48, MASK8_2);
    }

    internal static void Decode3(PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        pdu.SplitInts(24, ints, 5, 3, MASK8_3, tmp, 0, MASK8_2);
        for (int iter = 0, tmpIdx = 0, intsIdx = 48; iter < 8; ++iter, tmpIdx += 3, intsIdx += 2)
        {
            int l0 = tmp[tmpIdx + 0] << 1;
            l0 |= (tmp[tmpIdx + 1] >>> 1) & MASK8_1;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 1] & MASK8_1) << 2;
            l1 |= tmp[tmpIdx + 2] << 0;
            ints[intsIdx + 1] = l1;
        }
    }

    internal static void Decode4(PostingDecodingUtil pdu, int[] ints)
    {
        pdu.SplitInts(32, ints, 4, 4, MASK8_4, ints, 32, MASK8_4);
    }

    internal static void Decode5(PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        pdu.SplitInts(40, ints, 3, 5, MASK8_5, tmp, 0, MASK8_3);
        for (int iter = 0, tmpIdx = 0, intsIdx = 40; iter < 8; ++iter, tmpIdx += 5, intsIdx += 3)
        {
            int l0 = tmp[tmpIdx + 0] << 2;
            l0 |= (tmp[tmpIdx + 1] >>> 1) & MASK8_2;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 1] & MASK8_1) << 4;
            l1 |= tmp[tmpIdx + 2] << 1;
            l1 |= (tmp[tmpIdx + 3] >>> 2) & MASK8_1;
            ints[intsIdx + 1] = l1;
            int l2 = (tmp[tmpIdx + 3] & MASK8_2) << 3;
            l2 |= tmp[tmpIdx + 4] << 0;
            ints[intsIdx + 2] = l2;
        }
    }

    internal static void Decode6(PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        pdu.SplitInts(48, ints, 2, 6, MASK8_6, tmp, 0, MASK8_2);
        for (int iter = 0, tmpIdx = 0, intsIdx = 48; iter < 16; ++iter, tmpIdx += 3, intsIdx += 1)
        {
            int l0 = tmp[tmpIdx + 0] << 4;
            l0 |= tmp[tmpIdx + 1] << 2;
            l0 |= tmp[tmpIdx + 2] << 0;
            ints[intsIdx + 0] = l0;
        }
    }

    internal static void Decode7(PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        pdu.SplitInts(56, ints, 1, 7, MASK8_7, tmp, 0, MASK8_1);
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

    internal static void Decode8(PostingDecodingUtil pdu, int[] ints)
    {
        pdu.@in.ReadInts(ints, 0, 64);
    }

    internal static void Decode9(PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        pdu.SplitInts(72, ints, 7, 9, MASK16_9, tmp, 0, MASK16_7);
        for (int iter = 0, tmpIdx = 0, intsIdx = 72; iter < 8; ++iter, tmpIdx += 9, intsIdx += 7)
        {
            int l0 = tmp[tmpIdx + 0] << 2;
            l0 |= (tmp[tmpIdx + 1] >>> 5) & MASK16_2;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 1] & MASK16_5) << 4;
            l1 |= (tmp[tmpIdx + 2] >>> 3) & MASK16_4;
            ints[intsIdx + 1] = l1;
            int l2 = (tmp[tmpIdx + 2] & MASK16_3) << 6;
            l2 |= (tmp[tmpIdx + 3] >>> 1) & MASK16_6;
            ints[intsIdx + 2] = l2;
            int l3 = (tmp[tmpIdx + 3] & MASK16_1) << 8;
            l3 |= tmp[tmpIdx + 4] << 1;
            l3 |= (tmp[tmpIdx + 5] >>> 6) & MASK16_1;
            ints[intsIdx + 3] = l3;
            int l4 = (tmp[tmpIdx + 5] & MASK16_6) << 3;
            l4 |= (tmp[tmpIdx + 6] >>> 4) & MASK16_3;
            ints[intsIdx + 4] = l4;
            int l5 = (tmp[tmpIdx + 6] & MASK16_4) << 5;
            l5 |= (tmp[tmpIdx + 7] >>> 2) & MASK16_5;
            ints[intsIdx + 5] = l5;
            int l6 = (tmp[tmpIdx + 7] & MASK16_2) << 7;
            l6 |= tmp[tmpIdx + 8] << 0;
            ints[intsIdx + 6] = l6;
        }
    }

    internal static void Decode10(PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        pdu.SplitInts(80, ints, 6, 10, MASK16_10, tmp, 0, MASK16_6);
        for (int iter = 0, tmpIdx = 0, intsIdx = 80; iter < 16; ++iter, tmpIdx += 5, intsIdx += 3)
        {
            int l0 = tmp[tmpIdx + 0] << 4;
            l0 |= (tmp[tmpIdx + 1] >>> 2) & MASK16_4;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 1] & MASK16_2) << 8;
            l1 |= tmp[tmpIdx + 2] << 2;
            l1 |= (tmp[tmpIdx + 3] >>> 4) & MASK16_2;
            ints[intsIdx + 1] = l1;
            int l2 = (tmp[tmpIdx + 3] & MASK16_4) << 6;
            l2 |= tmp[tmpIdx + 4] << 0;
            ints[intsIdx + 2] = l2;
        }
    }

    internal static void Decode11(PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        pdu.SplitInts(88, ints, 5, 11, MASK16_11, tmp, 0, MASK16_5);
        for (int iter = 0, tmpIdx = 0, intsIdx = 88; iter < 8; ++iter, tmpIdx += 11, intsIdx += 5)
        {
            int l0 = tmp[tmpIdx + 0] << 6;
            l0 |= tmp[tmpIdx + 1] << 1;
            l0 |= (tmp[tmpIdx + 2] >>> 4) & MASK16_1;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 2] & MASK16_4) << 7;
            l1 |= tmp[tmpIdx + 3] << 2;
            l1 |= (tmp[tmpIdx + 4] >>> 3) & MASK16_2;
            ints[intsIdx + 1] = l1;
            int l2 = (tmp[tmpIdx + 4] & MASK16_3) << 8;
            l2 |= tmp[tmpIdx + 5] << 3;
            l2 |= (tmp[tmpIdx + 6] >>> 2) & MASK16_3;
            ints[intsIdx + 2] = l2;
            int l3 = (tmp[tmpIdx + 6] & MASK16_2) << 9;
            l3 |= tmp[tmpIdx + 7] << 4;
            l3 |= (tmp[tmpIdx + 8] >>> 1) & MASK16_4;
            ints[intsIdx + 3] = l3;
            int l4 = (tmp[tmpIdx + 8] & MASK16_1) << 10;
            l4 |= tmp[tmpIdx + 9] << 5;
            l4 |= tmp[tmpIdx + 10] << 0;
            ints[intsIdx + 4] = l4;
        }
    }

    internal static void Decode12(PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        pdu.SplitInts(96, ints, 4, 12, MASK16_12, tmp, 0, MASK16_4);
        for (int iter = 0, tmpIdx = 0, intsIdx = 96; iter < 32; ++iter, tmpIdx += 3, intsIdx += 1)
        {
            int l0 = tmp[tmpIdx + 0] << 8;
            l0 |= tmp[tmpIdx + 1] << 4;
            l0 |= tmp[tmpIdx + 2] << 0;
            ints[intsIdx + 0] = l0;
        }
    }

    internal static void Decode13(PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        pdu.SplitInts(104, ints, 3, 13, MASK16_13, tmp, 0, MASK16_3);
        for (int iter = 0, tmpIdx = 0, intsIdx = 104; iter < 8; ++iter, tmpIdx += 13, intsIdx += 3)
        {
            int l0 = tmp[tmpIdx + 0] << 10;
            l0 |= tmp[tmpIdx + 1] << 7;
            l0 |= tmp[tmpIdx + 2] << 4;
            l0 |= tmp[tmpIdx + 3] << 1;
            l0 |= (tmp[tmpIdx + 4] >>> 2) & MASK16_1;
            ints[intsIdx + 0] = l0;
            int l1 = (tmp[tmpIdx + 4] & MASK16_2) << 11;
            l1 |= tmp[tmpIdx + 5] << 8;
            l1 |= tmp[tmpIdx + 6] << 5;
            l1 |= tmp[tmpIdx + 7] << 2;
            l1 |= (tmp[tmpIdx + 8] >>> 1) & MASK16_2;
            ints[intsIdx + 1] = l1;
            int l2 = (tmp[tmpIdx + 8] & MASK16_1) << 12;
            l2 |= tmp[tmpIdx + 9] << 9;
            l2 |= tmp[tmpIdx + 10] << 6;
            l2 |= tmp[tmpIdx + 11] << 3;
            l2 |= tmp[tmpIdx + 12] << 0;
            ints[intsIdx + 2] = l2;
        }
    }

    internal static void Decode14(PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        pdu.SplitInts(112, ints, 2, 14, MASK16_14, tmp, 0, MASK16_2);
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

    internal static void Decode15(PostingDecodingUtil pdu, int[] tmp, int[] ints)
    {
        pdu.SplitInts(120, ints, 1, 15, MASK16_15, tmp, 0, MASK16_1);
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

    internal static void Decode16(PostingDecodingUtil pdu, int[] ints)
    {
        pdu.@in.ReadInts(ints, 0, 128);
    }
}