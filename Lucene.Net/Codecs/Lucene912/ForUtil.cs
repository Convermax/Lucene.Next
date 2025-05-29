using Org.Apache.Lucene.Internal.Vectorization;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Codecs.Lucene912;
public sealed class ForUtil
{
    public static readonly int BLOCK_SIZE = 128;
    internal static readonly int BLOCK_SIZE_LOG2 = 7;
    internal static long ExpandMask32(long mask32)
    {
        return mask32 | (mask32 << 32);
    }

    internal static long ExpandMask16(long mask16)
    {
        return ExpandMask32(mask16 | (mask16 << 16));
    }

    internal static long ExpandMask8(long mask8)
    {
        return ExpandMask16(mask8 | (mask8 << 8));
    }

    internal static long Mask32(int bitsPerValue)
    {
        return ExpandMask32((1L << bitsPerValue) - 1);
    }

    internal static long Mask16(int bitsPerValue)
    {
        return ExpandMask16((1L << bitsPerValue) - 1);
    }

    internal static long Mask8(int bitsPerValue)
    {
        return ExpandMask8((1L << bitsPerValue) - 1);
    }

    internal static void Expand8(long[] arr)
    {
        for (int i = 0; i < 16; ++i)
        {
            long l = arr[i];
            arr[i] = (l >>> 56) & 0xFFL;
            arr[16 + i] = (l >>> 48) & 0xFFL;
            arr[32 + i] = (l >>> 40) & 0xFFL;
            arr[48 + i] = (l >>> 32) & 0xFFL;
            arr[64 + i] = (l >>> 24) & 0xFFL;
            arr[80 + i] = (l >>> 16) & 0xFFL;
            arr[96 + i] = (l >>> 8) & 0xFFL;
            arr[112 + i] = l & 0xFFL;
        }
    }

    internal static void Collapse8(long[] arr)
    {
        for (int i = 0; i < 16; ++i)
        {
            arr[i] = (arr[i] << 56) | (arr[16 + i] << 48) | (arr[32 + i] << 40) | (arr[48 + i] << 32) | (arr[64 + i] << 24) | (arr[80 + i] << 16) | (arr[96 + i] << 8) | arr[112 + i];
        }
    }

    internal static void Expand16(long[] arr)
    {
        for (int i = 0; i < 32; ++i)
        {
            long l = arr[i];
            arr[i] = (l >>> 48) & 0xFFFFL;
            arr[32 + i] = (l >>> 32) & 0xFFFFL;
            arr[64 + i] = (l >>> 16) & 0xFFFFL;
            arr[96 + i] = l & 0xFFFFL;
        }
    }

    internal static void Collapse16(long[] arr)
    {
        for (int i = 0; i < 32; ++i)
        {
            arr[i] = (arr[i] << 48) | (arr[32 + i] << 32) | (arr[64 + i] << 16) | arr[96 + i];
        }
    }

    internal static void Expand32(long[] arr)
    {
        for (int i = 0; i < 64; ++i)
        {
            long l = arr[i];
            arr[i] = l >>> 32;
            arr[64 + i] = l & 0xFFFFFFFFL;
        }
    }

    internal static void Collapse32(long[] arr)
    {
        for (int i = 0; i < 64; ++i)
        {
            arr[i] = (arr[i] << 32) | arr[64 + i];
        }
    }

    private readonly long[] tmp = new long[BLOCK_SIZE / 2];
    /// <summary>
    /// Encode 128 integers from {@code longs} into {@code out}.
    /// </summary>
    internal void Encode(long[] longs, int bitsPerValue, Org.Apache.Lucene.Store.DataOutput @out)
    {
        int nextPrimitive;
        if (bitsPerValue <= 8)
        {
            nextPrimitive = 8;
            Collapse8(longs);
        }
        else if (bitsPerValue <= 16)
        {
            nextPrimitive = 16;
            Collapse16(longs);
        }
        else
        {
            nextPrimitive = 32;
            Collapse32(longs);
        }

        Encode(longs, bitsPerValue, nextPrimitive, @out, tmp);
    }

    internal static void Encode(long[] longs, int bitsPerValue, int primitiveSize, Org.Apache.Lucene.Store.DataOutput @out, long[] tmp)
    {
        int numLongs = BLOCK_SIZE * primitiveSize / (sizeof(long) * 8);
        int numLongsPerShift = bitsPerValue * 2;
        int idx = 0;
        int shift = primitiveSize - bitsPerValue;
        for (int i = 0; i < numLongsPerShift; ++i)
        {
            tmp[i] = longs[idx++] << shift;
        }

        for (shift = shift - bitsPerValue; shift >= 0; shift -= bitsPerValue)
        {
            for (int i = 0; i < numLongsPerShift; ++i)
            {
                tmp[i] |= longs[idx++] << shift;
            }
        }

        int remainingBitsPerLong = shift + bitsPerValue;
        long maskRemainingBitsPerLong;
        if (primitiveSize == 8)
        {
            maskRemainingBitsPerLong = MASKS8[remainingBitsPerLong];
        }
        else if (primitiveSize == 16)
        {
            maskRemainingBitsPerLong = MASKS16[remainingBitsPerLong];
        }
        else
        {
            maskRemainingBitsPerLong = MASKS32[remainingBitsPerLong];
        }

        int tmpIdx = 0;
        int remainingBitsPerValue = bitsPerValue;
        while (idx < numLongs)
        {
            if (remainingBitsPerValue >= remainingBitsPerLong)
            {
                remainingBitsPerValue -= remainingBitsPerLong;
                tmp[tmpIdx++] |= (longs[idx] >>> remainingBitsPerValue) & maskRemainingBitsPerLong;
                if (remainingBitsPerValue == 0)
                {
                    idx++;
                    remainingBitsPerValue = bitsPerValue;
                }
            }
            else
            {
                long mask1, mask2;
                if (primitiveSize == 8)
                {
                    mask1 = MASKS8[remainingBitsPerValue];
                    mask2 = MASKS8[remainingBitsPerLong - remainingBitsPerValue];
                }
                else if (primitiveSize == 16)
                {
                    mask1 = MASKS16[remainingBitsPerValue];
                    mask2 = MASKS16[remainingBitsPerLong - remainingBitsPerValue];
                }
                else
                {
                    mask1 = MASKS32[remainingBitsPerValue];
                    mask2 = MASKS32[remainingBitsPerLong - remainingBitsPerValue];
                }

                tmp[tmpIdx] |= (longs[idx++] & mask1) << (remainingBitsPerLong - remainingBitsPerValue);
                remainingBitsPerValue = bitsPerValue - remainingBitsPerLong + remainingBitsPerValue;
                tmp[tmpIdx++] |= (longs[idx] >>> remainingBitsPerValue) & mask2;
            }
        }

        for (int i = 0; i < numLongsPerShift; ++i)
        {
            @out.WriteLong(tmp[i]);
        }
    }

    /// <summary>
    /// Number of bytes required to encode 128 integers of {@code bitsPerValue} bits per value.
    /// </summary>
    internal static int NumBytes(int bitsPerValue)
    {
        return bitsPerValue << (BLOCK_SIZE_LOG2 - 3);
    }

    internal static void DecodeSlow(int bitsPerValue, PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        int numLongs = bitsPerValue << 1;
        long mask = MASKS32[bitsPerValue];
        pdu.SplitLongs(numLongs, longs, 32 - bitsPerValue, 32, mask, tmp, 0, -1L);
        int remainingBitsPerLong = 32 - bitsPerValue;
        long mask32RemainingBitsPerLong = MASKS32[remainingBitsPerLong];
        int tmpIdx = 0;
        int remainingBits = remainingBitsPerLong;
        for (int longsIdx = numLongs; longsIdx < BLOCK_SIZE / 2; ++longsIdx)
        {
            int b = bitsPerValue - remainingBits;
            long l = (tmp[tmpIdx++] & MASKS32[remainingBits]) << b;
            while (b >= remainingBitsPerLong)
            {
                b -= remainingBitsPerLong;
                l |= (tmp[tmpIdx++] & mask32RemainingBitsPerLong) << b;
            }

            if (b > 0)
            {
                l |= (tmp[tmpIdx] >>> (remainingBitsPerLong - b)) & MASKS32[b];
                remainingBits = remainingBitsPerLong - b;
            }
            else
            {
                remainingBits = remainingBitsPerLong;
            }

            longs[longsIdx] = l;
        }
    }

    internal static readonly long[] MASKS8 = new long[8];
    internal static readonly long[] MASKS16 = new long[16];
    internal static readonly long[] MASKS32 = new long[32];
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

    // mark values in array as final longs to avoid the cost of reading array, arrays should only be
    // used when the idx is a variable
    internal static readonly long MASK8_1 = MASKS8[1];
    internal static readonly long MASK8_2 = MASKS8[2];
    internal static readonly long MASK8_3 = MASKS8[3];
    internal static readonly long MASK8_4 = MASKS8[4];
    internal static readonly long MASK8_5 = MASKS8[5];
    internal static readonly long MASK8_6 = MASKS8[6];
    internal static readonly long MASK8_7 = MASKS8[7];
    internal static readonly long MASK16_1 = MASKS16[1];
    internal static readonly long MASK16_2 = MASKS16[2];
    internal static readonly long MASK16_3 = MASKS16[3];
    internal static readonly long MASK16_4 = MASKS16[4];
    internal static readonly long MASK16_5 = MASKS16[5];
    internal static readonly long MASK16_6 = MASKS16[6];
    internal static readonly long MASK16_7 = MASKS16[7];
    internal static readonly long MASK16_8 = MASKS16[8];
    internal static readonly long MASK16_9 = MASKS16[9];
    internal static readonly long MASK16_10 = MASKS16[10];
    internal static readonly long MASK16_11 = MASKS16[11];
    internal static readonly long MASK16_12 = MASKS16[12];
    internal static readonly long MASK16_13 = MASKS16[13];
    internal static readonly long MASK16_14 = MASKS16[14];
    internal static readonly long MASK16_15 = MASKS16[15];
    internal static readonly long MASK32_1 = MASKS32[1];
    internal static readonly long MASK32_2 = MASKS32[2];
    internal static readonly long MASK32_3 = MASKS32[3];
    internal static readonly long MASK32_4 = MASKS32[4];
    internal static readonly long MASK32_5 = MASKS32[5];
    internal static readonly long MASK32_6 = MASKS32[6];
    internal static readonly long MASK32_7 = MASKS32[7];
    internal static readonly long MASK32_8 = MASKS32[8];
    internal static readonly long MASK32_9 = MASKS32[9];
    internal static readonly long MASK32_10 = MASKS32[10];
    internal static readonly long MASK32_11 = MASKS32[11];
    internal static readonly long MASK32_12 = MASKS32[12];
    internal static readonly long MASK32_13 = MASKS32[13];
    internal static readonly long MASK32_14 = MASKS32[14];
    internal static readonly long MASK32_15 = MASKS32[15];
    internal static readonly long MASK32_16 = MASKS32[16];
    internal static readonly long MASK32_17 = MASKS32[17];
    internal static readonly long MASK32_18 = MASKS32[18];
    internal static readonly long MASK32_19 = MASKS32[19];
    internal static readonly long MASK32_20 = MASKS32[20];
    internal static readonly long MASK32_21 = MASKS32[21];
    internal static readonly long MASK32_22 = MASKS32[22];
    internal static readonly long MASK32_23 = MASKS32[23];
    internal static readonly long MASK32_24 = MASKS32[24];
    /// <summary>
    /// Decode 128 integers into {@code longs}.
    /// </summary>
    internal void Decode(int bitsPerValue, PostingDecodingUtil pdu, long[] longs)
    {
        switch (bitsPerValue)
        {
            case 1:
                Decode1(pdu, tmp, longs);
                Expand8(longs);
                break;
            case 2:
                Decode2(pdu, tmp, longs);
                Expand8(longs);
                break;
            case 3:
                Decode3(pdu, tmp, longs);
                Expand8(longs);
                break;
            case 4:
                Decode4(pdu, tmp, longs);
                Expand8(longs);
                break;
            case 5:
                Decode5(pdu, tmp, longs);
                Expand8(longs);
                break;
            case 6:
                Decode6(pdu, tmp, longs);
                Expand8(longs);
                break;
            case 7:
                Decode7(pdu, tmp, longs);
                Expand8(longs);
                break;
            case 8:
                Decode8(pdu, tmp, longs);
                Expand8(longs);
                break;
            case 9:
                Decode9(pdu, tmp, longs);
                Expand16(longs);
                break;
            case 10:
                Decode10(pdu, tmp, longs);
                Expand16(longs);
                break;
            case 11:
                Decode11(pdu, tmp, longs);
                Expand16(longs);
                break;
            case 12:
                Decode12(pdu, tmp, longs);
                Expand16(longs);
                break;
            case 13:
                Decode13(pdu, tmp, longs);
                Expand16(longs);
                break;
            case 14:
                Decode14(pdu, tmp, longs);
                Expand16(longs);
                break;
            case 15:
                Decode15(pdu, tmp, longs);
                Expand16(longs);
                break;
            case 16:
                Decode16(pdu, tmp, longs);
                Expand16(longs);
                break;
            case 17:
                Decode17(pdu, tmp, longs);
                Expand32(longs);
                break;
            case 18:
                Decode18(pdu, tmp, longs);
                Expand32(longs);
                break;
            case 19:
                Decode19(pdu, tmp, longs);
                Expand32(longs);
                break;
            case 20:
                Decode20(pdu, tmp, longs);
                Expand32(longs);
                break;
            case 21:
                Decode21(pdu, tmp, longs);
                Expand32(longs);
                break;
            case 22:
                Decode22(pdu, tmp, longs);
                Expand32(longs);
                break;
            case 23:
                Decode23(pdu, tmp, longs);
                Expand32(longs);
                break;
            case 24:
                Decode24(pdu, tmp, longs);
                Expand32(longs);
                break;
            default:
                DecodeSlow(bitsPerValue, pdu, tmp, longs);
                Expand32(longs);
                break;
        }
    }

    internal static void Decode1(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(2, longs, 7, 1, MASK8_1, longs, 14, MASK8_1);
    }

    internal static void Decode2(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(4, longs, 6, 2, MASK8_2, longs, 12, MASK8_2);
    }

    internal static void Decode3(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(6, longs, 5, 3, MASK8_3, tmp, 0, MASK8_2);
        for (int iter = 0, tmpIdx = 0, longsIdx = 12; iter < 2; ++iter, tmpIdx += 3, longsIdx += 2)
        {
            long l0 = tmp[tmpIdx + 0] << 1;
            l0 |= (tmp[tmpIdx + 1] >>> 1) & MASK8_1;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 1] & MASK8_1) << 2;
            l1 |= tmp[tmpIdx + 2] << 0;
            longs[longsIdx + 1] = l1;
        }
    }

    internal static void Decode4(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(8, longs, 4, 4, MASK8_4, longs, 8, MASK8_4);
    }

    internal static void Decode5(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(10, longs, 3, 5, MASK8_5, tmp, 0, MASK8_3);
        for (int iter = 0, tmpIdx = 0, longsIdx = 10; iter < 2; ++iter, tmpIdx += 5, longsIdx += 3)
        {
            long l0 = tmp[tmpIdx + 0] << 2;
            l0 |= (tmp[tmpIdx + 1] >>> 1) & MASK8_2;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 1] & MASK8_1) << 4;
            l1 |= tmp[tmpIdx + 2] << 1;
            l1 |= (tmp[tmpIdx + 3] >>> 2) & MASK8_1;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 3] & MASK8_2) << 3;
            l2 |= tmp[tmpIdx + 4] << 0;
            longs[longsIdx + 2] = l2;
        }
    }

    internal static void Decode6(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(12, longs, 2, 6, MASK8_6, tmp, 0, MASK8_2);
        for (int iter = 0, tmpIdx = 0, longsIdx = 12; iter < 4; ++iter, tmpIdx += 3, longsIdx += 1)
        {
            long l0 = tmp[tmpIdx + 0] << 4;
            l0 |= tmp[tmpIdx + 1] << 2;
            l0 |= tmp[tmpIdx + 2] << 0;
            longs[longsIdx + 0] = l0;
        }
    }

    internal static void Decode7(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(14, longs, 1, 7, MASK8_7, tmp, 0, MASK8_1);
        for (int iter = 0, tmpIdx = 0, longsIdx = 14; iter < 2; ++iter, tmpIdx += 7, longsIdx += 1)
        {
            long l0 = tmp[tmpIdx + 0] << 6;
            l0 |= tmp[tmpIdx + 1] << 5;
            l0 |= tmp[tmpIdx + 2] << 4;
            l0 |= tmp[tmpIdx + 3] << 3;
            l0 |= tmp[tmpIdx + 4] << 2;
            l0 |= tmp[tmpIdx + 5] << 1;
            l0 |= tmp[tmpIdx + 6] << 0;
            longs[longsIdx + 0] = l0;
        }
    }

    internal static void Decode8(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.@in.ReadLongs(longs, 0, 16);
    }

    internal static void Decode9(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(18, longs, 7, 9, MASK16_9, tmp, 0, MASK16_7);
        for (int iter = 0, tmpIdx = 0, longsIdx = 18; iter < 2; ++iter, tmpIdx += 9, longsIdx += 7)
        {
            long l0 = tmp[tmpIdx + 0] << 2;
            l0 |= (tmp[tmpIdx + 1] >>> 5) & MASK16_2;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 1] & MASK16_5) << 4;
            l1 |= (tmp[tmpIdx + 2] >>> 3) & MASK16_4;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 2] & MASK16_3) << 6;
            l2 |= (tmp[tmpIdx + 3] >>> 1) & MASK16_6;
            longs[longsIdx + 2] = l2;
            long l3 = (tmp[tmpIdx + 3] & MASK16_1) << 8;
            l3 |= tmp[tmpIdx + 4] << 1;
            l3 |= (tmp[tmpIdx + 5] >>> 6) & MASK16_1;
            longs[longsIdx + 3] = l3;
            long l4 = (tmp[tmpIdx + 5] & MASK16_6) << 3;
            l4 |= (tmp[tmpIdx + 6] >>> 4) & MASK16_3;
            longs[longsIdx + 4] = l4;
            long l5 = (tmp[tmpIdx + 6] & MASK16_4) << 5;
            l5 |= (tmp[tmpIdx + 7] >>> 2) & MASK16_5;
            longs[longsIdx + 5] = l5;
            long l6 = (tmp[tmpIdx + 7] & MASK16_2) << 7;
            l6 |= tmp[tmpIdx + 8] << 0;
            longs[longsIdx + 6] = l6;
        }
    }

    internal static void Decode10(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(20, longs, 6, 10, MASK16_10, tmp, 0, MASK16_6);
        for (int iter = 0, tmpIdx = 0, longsIdx = 20; iter < 4; ++iter, tmpIdx += 5, longsIdx += 3)
        {
            long l0 = tmp[tmpIdx + 0] << 4;
            l0 |= (tmp[tmpIdx + 1] >>> 2) & MASK16_4;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 1] & MASK16_2) << 8;
            l1 |= tmp[tmpIdx + 2] << 2;
            l1 |= (tmp[tmpIdx + 3] >>> 4) & MASK16_2;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 3] & MASK16_4) << 6;
            l2 |= tmp[tmpIdx + 4] << 0;
            longs[longsIdx + 2] = l2;
        }
    }

    internal static void Decode11(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(22, longs, 5, 11, MASK16_11, tmp, 0, MASK16_5);
        for (int iter = 0, tmpIdx = 0, longsIdx = 22; iter < 2; ++iter, tmpIdx += 11, longsIdx += 5)
        {
            long l0 = tmp[tmpIdx + 0] << 6;
            l0 |= tmp[tmpIdx + 1] << 1;
            l0 |= (tmp[tmpIdx + 2] >>> 4) & MASK16_1;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 2] & MASK16_4) << 7;
            l1 |= tmp[tmpIdx + 3] << 2;
            l1 |= (tmp[tmpIdx + 4] >>> 3) & MASK16_2;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 4] & MASK16_3) << 8;
            l2 |= tmp[tmpIdx + 5] << 3;
            l2 |= (tmp[tmpIdx + 6] >>> 2) & MASK16_3;
            longs[longsIdx + 2] = l2;
            long l3 = (tmp[tmpIdx + 6] & MASK16_2) << 9;
            l3 |= tmp[tmpIdx + 7] << 4;
            l3 |= (tmp[tmpIdx + 8] >>> 1) & MASK16_4;
            longs[longsIdx + 3] = l3;
            long l4 = (tmp[tmpIdx + 8] & MASK16_1) << 10;
            l4 |= tmp[tmpIdx + 9] << 5;
            l4 |= tmp[tmpIdx + 10] << 0;
            longs[longsIdx + 4] = l4;
        }
    }

    internal static void Decode12(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(24, longs, 4, 12, MASK16_12, tmp, 0, MASK16_4);
        for (int iter = 0, tmpIdx = 0, longsIdx = 24; iter < 8; ++iter, tmpIdx += 3, longsIdx += 1)
        {
            long l0 = tmp[tmpIdx + 0] << 8;
            l0 |= tmp[tmpIdx + 1] << 4;
            l0 |= tmp[tmpIdx + 2] << 0;
            longs[longsIdx + 0] = l0;
        }
    }

    internal static void Decode13(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(26, longs, 3, 13, MASK16_13, tmp, 0, MASK16_3);
        for (int iter = 0, tmpIdx = 0, longsIdx = 26; iter < 2; ++iter, tmpIdx += 13, longsIdx += 3)
        {
            long l0 = tmp[tmpIdx + 0] << 10;
            l0 |= tmp[tmpIdx + 1] << 7;
            l0 |= tmp[tmpIdx + 2] << 4;
            l0 |= tmp[tmpIdx + 3] << 1;
            l0 |= (tmp[tmpIdx + 4] >>> 2) & MASK16_1;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 4] & MASK16_2) << 11;
            l1 |= tmp[tmpIdx + 5] << 8;
            l1 |= tmp[tmpIdx + 6] << 5;
            l1 |= tmp[tmpIdx + 7] << 2;
            l1 |= (tmp[tmpIdx + 8] >>> 1) & MASK16_2;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 8] & MASK16_1) << 12;
            l2 |= tmp[tmpIdx + 9] << 9;
            l2 |= tmp[tmpIdx + 10] << 6;
            l2 |= tmp[tmpIdx + 11] << 3;
            l2 |= tmp[tmpIdx + 12] << 0;
            longs[longsIdx + 2] = l2;
        }
    }

    internal static void Decode14(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(28, longs, 2, 14, MASK16_14, tmp, 0, MASK16_2);
        for (int iter = 0, tmpIdx = 0, longsIdx = 28; iter < 4; ++iter, tmpIdx += 7, longsIdx += 1)
        {
            long l0 = tmp[tmpIdx + 0] << 12;
            l0 |= tmp[tmpIdx + 1] << 10;
            l0 |= tmp[tmpIdx + 2] << 8;
            l0 |= tmp[tmpIdx + 3] << 6;
            l0 |= tmp[tmpIdx + 4] << 4;
            l0 |= tmp[tmpIdx + 5] << 2;
            l0 |= tmp[tmpIdx + 6] << 0;
            longs[longsIdx + 0] = l0;
        }
    }

    internal static void Decode15(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(30, longs, 1, 15, MASK16_15, tmp, 0, MASK16_1);
        for (int iter = 0, tmpIdx = 0, longsIdx = 30; iter < 2; ++iter, tmpIdx += 15, longsIdx += 1)
        {
            long l0 = tmp[tmpIdx + 0] << 14;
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
            longs[longsIdx + 0] = l0;
        }
    }

    internal static void Decode16(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.@in.ReadLongs(longs, 0, 32);
    }

    internal static void Decode17(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(34, longs, 15, 17, MASK32_17, tmp, 0, MASK32_15);
        for (int iter = 0, tmpIdx = 0, longsIdx = 34; iter < 2; ++iter, tmpIdx += 17, longsIdx += 15)
        {
            long l0 = tmp[tmpIdx + 0] << 2;
            l0 |= (tmp[tmpIdx + 1] >>> 13) & MASK32_2;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 1] & MASK32_13) << 4;
            l1 |= (tmp[tmpIdx + 2] >>> 11) & MASK32_4;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 2] & MASK32_11) << 6;
            l2 |= (tmp[tmpIdx + 3] >>> 9) & MASK32_6;
            longs[longsIdx + 2] = l2;
            long l3 = (tmp[tmpIdx + 3] & MASK32_9) << 8;
            l3 |= (tmp[tmpIdx + 4] >>> 7) & MASK32_8;
            longs[longsIdx + 3] = l3;
            long l4 = (tmp[tmpIdx + 4] & MASK32_7) << 10;
            l4 |= (tmp[tmpIdx + 5] >>> 5) & MASK32_10;
            longs[longsIdx + 4] = l4;
            long l5 = (tmp[tmpIdx + 5] & MASK32_5) << 12;
            l5 |= (tmp[tmpIdx + 6] >>> 3) & MASK32_12;
            longs[longsIdx + 5] = l5;
            long l6 = (tmp[tmpIdx + 6] & MASK32_3) << 14;
            l6 |= (tmp[tmpIdx + 7] >>> 1) & MASK32_14;
            longs[longsIdx + 6] = l6;
            long l7 = (tmp[tmpIdx + 7] & MASK32_1) << 16;
            l7 |= tmp[tmpIdx + 8] << 1;
            l7 |= (tmp[tmpIdx + 9] >>> 14) & MASK32_1;
            longs[longsIdx + 7] = l7;
            long l8 = (tmp[tmpIdx + 9] & MASK32_14) << 3;
            l8 |= (tmp[tmpIdx + 10] >>> 12) & MASK32_3;
            longs[longsIdx + 8] = l8;
            long l9 = (tmp[tmpIdx + 10] & MASK32_12) << 5;
            l9 |= (tmp[tmpIdx + 11] >>> 10) & MASK32_5;
            longs[longsIdx + 9] = l9;
            long l10 = (tmp[tmpIdx + 11] & MASK32_10) << 7;
            l10 |= (tmp[tmpIdx + 12] >>> 8) & MASK32_7;
            longs[longsIdx + 10] = l10;
            long l11 = (tmp[tmpIdx + 12] & MASK32_8) << 9;
            l11 |= (tmp[tmpIdx + 13] >>> 6) & MASK32_9;
            longs[longsIdx + 11] = l11;
            long l12 = (tmp[tmpIdx + 13] & MASK32_6) << 11;
            l12 |= (tmp[tmpIdx + 14] >>> 4) & MASK32_11;
            longs[longsIdx + 12] = l12;
            long l13 = (tmp[tmpIdx + 14] & MASK32_4) << 13;
            l13 |= (tmp[tmpIdx + 15] >>> 2) & MASK32_13;
            longs[longsIdx + 13] = l13;
            long l14 = (tmp[tmpIdx + 15] & MASK32_2) << 15;
            l14 |= tmp[tmpIdx + 16] << 0;
            longs[longsIdx + 14] = l14;
        }
    }

    internal static void Decode18(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(36, longs, 14, 18, MASK32_18, tmp, 0, MASK32_14);
        for (int iter = 0, tmpIdx = 0, longsIdx = 36; iter < 4; ++iter, tmpIdx += 9, longsIdx += 7)
        {
            long l0 = tmp[tmpIdx + 0] << 4;
            l0 |= (tmp[tmpIdx + 1] >>> 10) & MASK32_4;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 1] & MASK32_10) << 8;
            l1 |= (tmp[tmpIdx + 2] >>> 6) & MASK32_8;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 2] & MASK32_6) << 12;
            l2 |= (tmp[tmpIdx + 3] >>> 2) & MASK32_12;
            longs[longsIdx + 2] = l2;
            long l3 = (tmp[tmpIdx + 3] & MASK32_2) << 16;
            l3 |= tmp[tmpIdx + 4] << 2;
            l3 |= (tmp[tmpIdx + 5] >>> 12) & MASK32_2;
            longs[longsIdx + 3] = l3;
            long l4 = (tmp[tmpIdx + 5] & MASK32_12) << 6;
            l4 |= (tmp[tmpIdx + 6] >>> 8) & MASK32_6;
            longs[longsIdx + 4] = l4;
            long l5 = (tmp[tmpIdx + 6] & MASK32_8) << 10;
            l5 |= (tmp[tmpIdx + 7] >>> 4) & MASK32_10;
            longs[longsIdx + 5] = l5;
            long l6 = (tmp[tmpIdx + 7] & MASK32_4) << 14;
            l6 |= tmp[tmpIdx + 8] << 0;
            longs[longsIdx + 6] = l6;
        }
    }

    internal static void Decode19(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(38, longs, 13, 19, MASK32_19, tmp, 0, MASK32_13);
        for (int iter = 0, tmpIdx = 0, longsIdx = 38; iter < 2; ++iter, tmpIdx += 19, longsIdx += 13)
        {
            long l0 = tmp[tmpIdx + 0] << 6;
            l0 |= (tmp[tmpIdx + 1] >>> 7) & MASK32_6;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 1] & MASK32_7) << 12;
            l1 |= (tmp[tmpIdx + 2] >>> 1) & MASK32_12;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 2] & MASK32_1) << 18;
            l2 |= tmp[tmpIdx + 3] << 5;
            l2 |= (tmp[tmpIdx + 4] >>> 8) & MASK32_5;
            longs[longsIdx + 2] = l2;
            long l3 = (tmp[tmpIdx + 4] & MASK32_8) << 11;
            l3 |= (tmp[tmpIdx + 5] >>> 2) & MASK32_11;
            longs[longsIdx + 3] = l3;
            long l4 = (tmp[tmpIdx + 5] & MASK32_2) << 17;
            l4 |= tmp[tmpIdx + 6] << 4;
            l4 |= (tmp[tmpIdx + 7] >>> 9) & MASK32_4;
            longs[longsIdx + 4] = l4;
            long l5 = (tmp[tmpIdx + 7] & MASK32_9) << 10;
            l5 |= (tmp[tmpIdx + 8] >>> 3) & MASK32_10;
            longs[longsIdx + 5] = l5;
            long l6 = (tmp[tmpIdx + 8] & MASK32_3) << 16;
            l6 |= tmp[tmpIdx + 9] << 3;
            l6 |= (tmp[tmpIdx + 10] >>> 10) & MASK32_3;
            longs[longsIdx + 6] = l6;
            long l7 = (tmp[tmpIdx + 10] & MASK32_10) << 9;
            l7 |= (tmp[tmpIdx + 11] >>> 4) & MASK32_9;
            longs[longsIdx + 7] = l7;
            long l8 = (tmp[tmpIdx + 11] & MASK32_4) << 15;
            l8 |= tmp[tmpIdx + 12] << 2;
            l8 |= (tmp[tmpIdx + 13] >>> 11) & MASK32_2;
            longs[longsIdx + 8] = l8;
            long l9 = (tmp[tmpIdx + 13] & MASK32_11) << 8;
            l9 |= (tmp[tmpIdx + 14] >>> 5) & MASK32_8;
            longs[longsIdx + 9] = l9;
            long l10 = (tmp[tmpIdx + 14] & MASK32_5) << 14;
            l10 |= tmp[tmpIdx + 15] << 1;
            l10 |= (tmp[tmpIdx + 16] >>> 12) & MASK32_1;
            longs[longsIdx + 10] = l10;
            long l11 = (tmp[tmpIdx + 16] & MASK32_12) << 7;
            l11 |= (tmp[tmpIdx + 17] >>> 6) & MASK32_7;
            longs[longsIdx + 11] = l11;
            long l12 = (tmp[tmpIdx + 17] & MASK32_6) << 13;
            l12 |= tmp[tmpIdx + 18] << 0;
            longs[longsIdx + 12] = l12;
        }
    }

    internal static void Decode20(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(40, longs, 12, 20, MASK32_20, tmp, 0, MASK32_12);
        for (int iter = 0, tmpIdx = 0, longsIdx = 40; iter < 8; ++iter, tmpIdx += 5, longsIdx += 3)
        {
            long l0 = tmp[tmpIdx + 0] << 8;
            l0 |= (tmp[tmpIdx + 1] >>> 4) & MASK32_8;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 1] & MASK32_4) << 16;
            l1 |= tmp[tmpIdx + 2] << 4;
            l1 |= (tmp[tmpIdx + 3] >>> 8) & MASK32_4;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 3] & MASK32_8) << 12;
            l2 |= tmp[tmpIdx + 4] << 0;
            longs[longsIdx + 2] = l2;
        }
    }

    internal static void Decode21(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(42, longs, 11, 21, MASK32_21, tmp, 0, MASK32_11);
        for (int iter = 0, tmpIdx = 0, longsIdx = 42; iter < 2; ++iter, tmpIdx += 21, longsIdx += 11)
        {
            long l0 = tmp[tmpIdx + 0] << 10;
            l0 |= (tmp[tmpIdx + 1] >>> 1) & MASK32_10;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 1] & MASK32_1) << 20;
            l1 |= tmp[tmpIdx + 2] << 9;
            l1 |= (tmp[tmpIdx + 3] >>> 2) & MASK32_9;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 3] & MASK32_2) << 19;
            l2 |= tmp[tmpIdx + 4] << 8;
            l2 |= (tmp[tmpIdx + 5] >>> 3) & MASK32_8;
            longs[longsIdx + 2] = l2;
            long l3 = (tmp[tmpIdx + 5] & MASK32_3) << 18;
            l3 |= tmp[tmpIdx + 6] << 7;
            l3 |= (tmp[tmpIdx + 7] >>> 4) & MASK32_7;
            longs[longsIdx + 3] = l3;
            long l4 = (tmp[tmpIdx + 7] & MASK32_4) << 17;
            l4 |= tmp[tmpIdx + 8] << 6;
            l4 |= (tmp[tmpIdx + 9] >>> 5) & MASK32_6;
            longs[longsIdx + 4] = l4;
            long l5 = (tmp[tmpIdx + 9] & MASK32_5) << 16;
            l5 |= tmp[tmpIdx + 10] << 5;
            l5 |= (tmp[tmpIdx + 11] >>> 6) & MASK32_5;
            longs[longsIdx + 5] = l5;
            long l6 = (tmp[tmpIdx + 11] & MASK32_6) << 15;
            l6 |= tmp[tmpIdx + 12] << 4;
            l6 |= (tmp[tmpIdx + 13] >>> 7) & MASK32_4;
            longs[longsIdx + 6] = l6;
            long l7 = (tmp[tmpIdx + 13] & MASK32_7) << 14;
            l7 |= tmp[tmpIdx + 14] << 3;
            l7 |= (tmp[tmpIdx + 15] >>> 8) & MASK32_3;
            longs[longsIdx + 7] = l7;
            long l8 = (tmp[tmpIdx + 15] & MASK32_8) << 13;
            l8 |= tmp[tmpIdx + 16] << 2;
            l8 |= (tmp[tmpIdx + 17] >>> 9) & MASK32_2;
            longs[longsIdx + 8] = l8;
            long l9 = (tmp[tmpIdx + 17] & MASK32_9) << 12;
            l9 |= tmp[tmpIdx + 18] << 1;
            l9 |= (tmp[tmpIdx + 19] >>> 10) & MASK32_1;
            longs[longsIdx + 9] = l9;
            long l10 = (tmp[tmpIdx + 19] & MASK32_10) << 11;
            l10 |= tmp[tmpIdx + 20] << 0;
            longs[longsIdx + 10] = l10;
        }
    }

    internal static void Decode22(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(44, longs, 10, 22, MASK32_22, tmp, 0, MASK32_10);
        for (int iter = 0, tmpIdx = 0, longsIdx = 44; iter < 4; ++iter, tmpIdx += 11, longsIdx += 5)
        {
            long l0 = tmp[tmpIdx + 0] << 12;
            l0 |= tmp[tmpIdx + 1] << 2;
            l0 |= (tmp[tmpIdx + 2] >>> 8) & MASK32_2;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 2] & MASK32_8) << 14;
            l1 |= tmp[tmpIdx + 3] << 4;
            l1 |= (tmp[tmpIdx + 4] >>> 6) & MASK32_4;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 4] & MASK32_6) << 16;
            l2 |= tmp[tmpIdx + 5] << 6;
            l2 |= (tmp[tmpIdx + 6] >>> 4) & MASK32_6;
            longs[longsIdx + 2] = l2;
            long l3 = (tmp[tmpIdx + 6] & MASK32_4) << 18;
            l3 |= tmp[tmpIdx + 7] << 8;
            l3 |= (tmp[tmpIdx + 8] >>> 2) & MASK32_8;
            longs[longsIdx + 3] = l3;
            long l4 = (tmp[tmpIdx + 8] & MASK32_2) << 20;
            l4 |= tmp[tmpIdx + 9] << 10;
            l4 |= tmp[tmpIdx + 10] << 0;
            longs[longsIdx + 4] = l4;
        }
    }

    internal static void Decode23(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(46, longs, 9, 23, MASK32_23, tmp, 0, MASK32_9);
        for (int iter = 0, tmpIdx = 0, longsIdx = 46; iter < 2; ++iter, tmpIdx += 23, longsIdx += 9)
        {
            long l0 = tmp[tmpIdx + 0] << 14;
            l0 |= tmp[tmpIdx + 1] << 5;
            l0 |= (tmp[tmpIdx + 2] >>> 4) & MASK32_5;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 2] & MASK32_4) << 19;
            l1 |= tmp[tmpIdx + 3] << 10;
            l1 |= tmp[tmpIdx + 4] << 1;
            l1 |= (tmp[tmpIdx + 5] >>> 8) & MASK32_1;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 5] & MASK32_8) << 15;
            l2 |= tmp[tmpIdx + 6] << 6;
            l2 |= (tmp[tmpIdx + 7] >>> 3) & MASK32_6;
            longs[longsIdx + 2] = l2;
            long l3 = (tmp[tmpIdx + 7] & MASK32_3) << 20;
            l3 |= tmp[tmpIdx + 8] << 11;
            l3 |= tmp[tmpIdx + 9] << 2;
            l3 |= (tmp[tmpIdx + 10] >>> 7) & MASK32_2;
            longs[longsIdx + 3] = l3;
            long l4 = (tmp[tmpIdx + 10] & MASK32_7) << 16;
            l4 |= tmp[tmpIdx + 11] << 7;
            l4 |= (tmp[tmpIdx + 12] >>> 2) & MASK32_7;
            longs[longsIdx + 4] = l4;
            long l5 = (tmp[tmpIdx + 12] & MASK32_2) << 21;
            l5 |= tmp[tmpIdx + 13] << 12;
            l5 |= tmp[tmpIdx + 14] << 3;
            l5 |= (tmp[tmpIdx + 15] >>> 6) & MASK32_3;
            longs[longsIdx + 5] = l5;
            long l6 = (tmp[tmpIdx + 15] & MASK32_6) << 17;
            l6 |= tmp[tmpIdx + 16] << 8;
            l6 |= (tmp[tmpIdx + 17] >>> 1) & MASK32_8;
            longs[longsIdx + 6] = l6;
            long l7 = (tmp[tmpIdx + 17] & MASK32_1) << 22;
            l7 |= tmp[tmpIdx + 18] << 13;
            l7 |= tmp[tmpIdx + 19] << 4;
            l7 |= (tmp[tmpIdx + 20] >>> 5) & MASK32_4;
            longs[longsIdx + 7] = l7;
            long l8 = (tmp[tmpIdx + 20] & MASK32_5) << 18;
            l8 |= tmp[tmpIdx + 21] << 9;
            l8 |= tmp[tmpIdx + 22] << 0;
            longs[longsIdx + 8] = l8;
        }
    }

    internal static void Decode24(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(48, longs, 8, 24, MASK32_24, tmp, 0, MASK32_8);
        for (int iter = 0, tmpIdx = 0, longsIdx = 48; iter < 16; ++iter, tmpIdx += 3, longsIdx += 1)
        {
            long l0 = tmp[tmpIdx + 0] << 16;
            l0 |= tmp[tmpIdx + 1] << 8;
            l0 |= tmp[tmpIdx + 2] << 0;
            longs[longsIdx + 0] = l0;
        }
    }
}