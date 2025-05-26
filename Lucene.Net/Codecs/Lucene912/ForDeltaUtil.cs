using Org.Apache.Lucene.Codecs.Lucene912;
using Org.Apache.Lucene.Internal.Vectorization;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util.Packed;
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
public sealed class ForDeltaUtil
{
    private static readonly int ONE_BLOCK_SIZE_FOURTH = BLOCK_SIZE / 4;
    private static readonly int TWO_BLOCK_SIZE_FOURTHS = BLOCK_SIZE / 2;
    private static readonly int THREE_BLOCK_SIZE_FOURTHS = 3 * BLOCK_SIZE / 4;
    private static readonly int ONE_BLOCK_SIZE_EIGHT = BLOCK_SIZE / 8;
    private static readonly int TWO_BLOCK_SIZE_EIGHTS = BLOCK_SIZE / 4;
    private static readonly int THREE_BLOCK_SIZE_EIGHTS = 3 * BLOCK_SIZE / 8;
    private static readonly int FOUR_BLOCK_SIZE_EIGHTS = BLOCK_SIZE / 2;
    private static readonly int FIVE_BLOCK_SIZE_EIGHTS = 5 * BLOCK_SIZE / 8;
    private static readonly int SIX_BLOCK_SIZE_EIGHTS = 3 * BLOCK_SIZE / 4;
    private static readonly int SEVEN_BLOCK_SIZE_EIGHTS = 7 * BLOCK_SIZE / 8;
    // IDENTITY_PLUS_ONE[i] == i+1
    private static readonly long[] IDENTITY_PLUS_ONE = new long[ForUtil.BLOCK_SIZE];
    static ForDeltaUtil()
    {
        for (int i = 0; i < ForUtil.BLOCK_SIZE; ++i)
        {
            IDENTITY_PLUS_ONE[i] = i + 1;
        }
    }

    private static void PrefixSumOfOnes(long[] arr, long @base)
    {
        Array.Copy(IDENTITY_PLUS_ONE, 0, arr, 0, ForUtil.BLOCK_SIZE);
        // This loop gets auto-vectorized
        for (int i = 0; i < ForUtil.BLOCK_SIZE; ++i)
        {
            arr[i] += @base;
        }
    }

    private static void PrefixSum8(long[] arr, long @base)
    {
        // When the number of bits per value is 4 or less, we can sum up all values in a block without
        // risking overflowing a 8-bits integer. This allows computing the prefix sum by summing up 8
        // values at once.
        InnerPrefixSum8(arr);
        Expand8(arr);
        long l0 = @base;
        long l1 = l0 + arr[ONE_BLOCK_SIZE_EIGHT - 1];
        long l2 = l1 + arr[TWO_BLOCK_SIZE_EIGHTS - 1];
        long l3 = l2 + arr[THREE_BLOCK_SIZE_EIGHTS - 1];
        long l4 = l3 + arr[FOUR_BLOCK_SIZE_EIGHTS - 1];
        long l5 = l4 + arr[FIVE_BLOCK_SIZE_EIGHTS - 1];
        long l6 = l5 + arr[SIX_BLOCK_SIZE_EIGHTS - 1];
        long l7 = l6 + arr[SEVEN_BLOCK_SIZE_EIGHTS - 1];
        for (int i = 0; i < ONE_BLOCK_SIZE_EIGHT; ++i)
        {
            arr[i] += l0;
            arr[ONE_BLOCK_SIZE_EIGHT + i] += l1;
            arr[TWO_BLOCK_SIZE_EIGHTS + i] += l2;
            arr[THREE_BLOCK_SIZE_EIGHTS + i] += l3;
            arr[FOUR_BLOCK_SIZE_EIGHTS + i] += l4;
            arr[FIVE_BLOCK_SIZE_EIGHTS + i] += l5;
            arr[SIX_BLOCK_SIZE_EIGHTS + i] += l6;
            arr[SEVEN_BLOCK_SIZE_EIGHTS + i] += l7;
        }
    }

    private static void PrefixSum16(long[] arr, long @base)
    {
        // When the number of bits per value is 11 or less, we can sum up all values in a block without
        // risking overflowing a 16-bits integer. This allows computing the prefix sum by summing up 4
        // values at once.
        InnerPrefixSum16(arr);
        Expand16(arr);
        long l0 = @base;
        long l1 = l0 + arr[ONE_BLOCK_SIZE_FOURTH - 1];
        long l2 = l1 + arr[TWO_BLOCK_SIZE_FOURTHS - 1];
        long l3 = l2 + arr[THREE_BLOCK_SIZE_FOURTHS - 1];
        for (int i = 0; i < ONE_BLOCK_SIZE_FOURTH; ++i)
        {
            arr[i] += l0;
            arr[ONE_BLOCK_SIZE_FOURTH + i] += l1;
            arr[TWO_BLOCK_SIZE_FOURTHS + i] += l2;
            arr[THREE_BLOCK_SIZE_FOURTHS + i] += l3;
        }
    }

    private static void PrefixSum32(long[] arr, long @base)
    {
        arr[0] += @base << 32;
        InnerPrefixSum32(arr);
        Expand32(arr);
        long l = arr[BLOCK_SIZE / 2 - 1];
        for (int i = BLOCK_SIZE / 2; i < BLOCK_SIZE; ++i)
        {
            arr[i] += l;
        }
    }

    // For some reason unrolling seems to help
    private static void InnerPrefixSum8(long[] arr)
    {
        arr[1] += arr[0];
        arr[2] += arr[1];
        arr[3] += arr[2];
        arr[4] += arr[3];
        arr[5] += arr[4];
        arr[6] += arr[5];
        arr[7] += arr[6];
        arr[8] += arr[7];
        arr[9] += arr[8];
        arr[10] += arr[9];
        arr[11] += arr[10];
        arr[12] += arr[11];
        arr[13] += arr[12];
        arr[14] += arr[13];
        arr[15] += arr[14];
    }

    // For some reason unrolling seems to help
    private static void InnerPrefixSum16(long[] arr)
    {
        arr[1] += arr[0];
        arr[2] += arr[1];
        arr[3] += arr[2];
        arr[4] += arr[3];
        arr[5] += arr[4];
        arr[6] += arr[5];
        arr[7] += arr[6];
        arr[8] += arr[7];
        arr[9] += arr[8];
        arr[10] += arr[9];
        arr[11] += arr[10];
        arr[12] += arr[11];
        arr[13] += arr[12];
        arr[14] += arr[13];
        arr[15] += arr[14];
        arr[16] += arr[15];
        arr[17] += arr[16];
        arr[18] += arr[17];
        arr[19] += arr[18];
        arr[20] += arr[19];
        arr[21] += arr[20];
        arr[22] += arr[21];
        arr[23] += arr[22];
        arr[24] += arr[23];
        arr[25] += arr[24];
        arr[26] += arr[25];
        arr[27] += arr[26];
        arr[28] += arr[27];
        arr[29] += arr[28];
        arr[30] += arr[29];
        arr[31] += arr[30];
    }

    // For some reason unrolling seems to help
    private static void InnerPrefixSum32(long[] arr)
    {
        arr[1] += arr[0];
        arr[2] += arr[1];
        arr[3] += arr[2];
        arr[4] += arr[3];
        arr[5] += arr[4];
        arr[6] += arr[5];
        arr[7] += arr[6];
        arr[8] += arr[7];
        arr[9] += arr[8];
        arr[10] += arr[9];
        arr[11] += arr[10];
        arr[12] += arr[11];
        arr[13] += arr[12];
        arr[14] += arr[13];
        arr[15] += arr[14];
        arr[16] += arr[15];
        arr[17] += arr[16];
        arr[18] += arr[17];
        arr[19] += arr[18];
        arr[20] += arr[19];
        arr[21] += arr[20];
        arr[22] += arr[21];
        arr[23] += arr[22];
        arr[24] += arr[23];
        arr[25] += arr[24];
        arr[26] += arr[25];
        arr[27] += arr[26];
        arr[28] += arr[27];
        arr[29] += arr[28];
        arr[30] += arr[29];
        arr[31] += arr[30];
        arr[32] += arr[31];
        arr[33] += arr[32];
        arr[34] += arr[33];
        arr[35] += arr[34];
        arr[36] += arr[35];
        arr[37] += arr[36];
        arr[38] += arr[37];
        arr[39] += arr[38];
        arr[40] += arr[39];
        arr[41] += arr[40];
        arr[42] += arr[41];
        arr[43] += arr[42];
        arr[44] += arr[43];
        arr[45] += arr[44];
        arr[46] += arr[45];
        arr[47] += arr[46];
        arr[48] += arr[47];
        arr[49] += arr[48];
        arr[50] += arr[49];
        arr[51] += arr[50];
        arr[52] += arr[51];
        arr[53] += arr[52];
        arr[54] += arr[53];
        arr[55] += arr[54];
        arr[56] += arr[55];
        arr[57] += arr[56];
        arr[58] += arr[57];
        arr[59] += arr[58];
        arr[60] += arr[59];
        arr[61] += arr[60];
        arr[62] += arr[61];
        arr[63] += arr[62];
    }

    private readonly long[] tmp = new long[BLOCK_SIZE / 2];
    /// <summary>
    /// Encode deltas of a strictly monotonically increasing sequence of integers. The provided {@code
    /// longs} are expected to be deltas between consecutive values.
    /// </summary>
    internal void EncodeDeltas(long[] longs, Org.Apache.Lucene.Store.DataOutput @out)
    {
        if (longs[0] == 1 && PForUtil.AllEqual(longs))
        {
            // happens with very dense postings
            @out.WriteByte((byte)(0));
        }
        else
        {
            long or = 0;
            foreach (long l in longs)
            {
                or |= l;
            }

            if (!(or != 0))
                Debug.Fail("or!=0");
            int bitsPerValue = PackedInts.BitsRequired(or);
            @out.WriteByte((byte)(bitsPerValue));
            int primitiveSize;
            if (bitsPerValue <= 4)
            {
                primitiveSize = 8;
                Collapse8(longs);
            }
            else if (bitsPerValue <= 11)
            {
                primitiveSize = 16;
                Collapse16(longs);
            }
            else
            {
                primitiveSize = 32;
                Collapse32(longs);
            }

            Encode(longs, bitsPerValue, primitiveSize, @out, tmp);
        }
    }

    /// <summary>
    /// Decode deltas, compute the prefix sum and add {@code base} to all decoded longs.
    /// </summary>
    internal void DecodeAndPrefixSum(PostingDecodingUtil pdu, long @base, long[] longs)
    {
        int bitsPerValue = (uint)(pdu.@in.ReadByte());
        if (bitsPerValue == 0)
        {
            PrefixSumOfOnes(longs, @base);
        }
        else
        {
            DecodeAndPrefixSum(bitsPerValue, pdu, @base, longs);
        }
    }

    internal void Skip(IndexInput @in)
    {
        int bitsPerValue = (uint)(@in.ReadByte());
        @in.SkipBytes(NumBytes(bitsPerValue));
    }

    /// <summary>
    /// Delta-decode 128 integers into {@code longs}.
    /// </summary>
    internal void DecodeAndPrefixSum(int bitsPerValue, PostingDecodingUtil pdu, long @base, long[] longs)
    {
        switch (bitsPerValue)
        {
            case 1:
                Decode1(pdu, tmp, longs);
                PrefixSum8(longs, @base);
                break;
            case 2:
                Decode2(pdu, tmp, longs);
                PrefixSum8(longs, @base);
                break;
            case 3:
                Decode3(pdu, tmp, longs);
                PrefixSum8(longs, @base);
                break;
            case 4:
                Decode4(pdu, tmp, longs);
                PrefixSum8(longs, @base);
                break;
            case 5:
                Decode5To16(pdu, tmp, longs);
                PrefixSum16(longs, @base);
                break;
            case 6:
                Decode6To16(pdu, tmp, longs);
                PrefixSum16(longs, @base);
                break;
            case 7:
                Decode7To16(pdu, tmp, longs);
                PrefixSum16(longs, @base);
                break;
            case 8:
                Decode8To16(pdu, tmp, longs);
                PrefixSum16(longs, @base);
                break;
            case 9:
                Decode9(pdu, tmp, longs);
                PrefixSum16(longs, @base);
                break;
            case 10:
                Decode10(pdu, tmp, longs);
                PrefixSum16(longs, @base);
                break;
            case 11:
                Decode11(pdu, tmp, longs);
                PrefixSum16(longs, @base);
                break;
            case 12:
                Decode12To32(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 13:
                Decode13To32(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 14:
                Decode14To32(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 15:
                Decode15To32(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 16:
                Decode16To32(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 17:
                Decode17(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 18:
                Decode18(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 19:
                Decode19(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 20:
                Decode20(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 21:
                Decode21(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 22:
                Decode22(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 23:
                Decode23(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            case 24:
                Decode24(pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
            default:
                DecodeSlow(bitsPerValue, pdu, tmp, longs);
                PrefixSum32(longs, @base);
                break;
        }
    }

    private static void Decode5To16(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(10, longs, 11, 5, MASK16_5, tmp, 0, MASK16_1);
        for (int iter = 0, tmpIdx = 0, longsIdx = 30; iter < 2; ++iter, tmpIdx += 5, longsIdx += 1)
        {
            long l0 = tmp[tmpIdx + 0] << 4;
            l0 |= tmp[tmpIdx + 1] << 3;
            l0 |= tmp[tmpIdx + 2] << 2;
            l0 |= tmp[tmpIdx + 3] << 1;
            l0 |= tmp[tmpIdx + 4] << 0;
            longs[longsIdx + 0] = l0;
        }
    }

    private static void Decode6To16(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(12, longs, 10, 6, MASK16_6, tmp, 0, MASK16_4);
        for (int iter = 0, tmpIdx = 0, longsIdx = 24; iter < 4; ++iter, tmpIdx += 3, longsIdx += 2)
        {
            long l0 = tmp[tmpIdx + 0] << 2;
            l0 |= (tmp[tmpIdx + 1] >>> 2) & MASK16_2;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 1] & MASK16_2) << 4;
            l1 |= tmp[tmpIdx + 2] << 0;
            longs[longsIdx + 1] = l1;
        }
    }

    private static void Decode7To16(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(14, longs, 9, 7, MASK16_7, tmp, 0, MASK16_2);
        for (int iter = 0, tmpIdx = 0, longsIdx = 28; iter < 2; ++iter, tmpIdx += 7, longsIdx += 2)
        {
            long l0 = tmp[tmpIdx + 0] << 5;
            l0 |= tmp[tmpIdx + 1] << 3;
            l0 |= tmp[tmpIdx + 2] << 1;
            l0 |= (tmp[tmpIdx + 3] >>> 1) & MASK16_1;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 3] & MASK16_1) << 6;
            l1 |= tmp[tmpIdx + 4] << 4;
            l1 |= tmp[tmpIdx + 5] << 2;
            l1 |= tmp[tmpIdx + 6] << 0;
            longs[longsIdx + 1] = l1;
        }
    }

    private static void Decode8To16(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(16, longs, 8, 8, MASK16_8, longs, 16, MASK16_8);
    }

    private static void Decode12To32(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(24, longs, 20, 12, MASK32_12, tmp, 0, MASK32_8);
        for (int iter = 0, tmpIdx = 0, longsIdx = 48; iter < 8; ++iter, tmpIdx += 3, longsIdx += 2)
        {
            long l0 = tmp[tmpIdx + 0] << 4;
            l0 |= (tmp[tmpIdx + 1] >>> 4) & MASK32_4;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 1] & MASK32_4) << 8;
            l1 |= tmp[tmpIdx + 2] << 0;
            longs[longsIdx + 1] = l1;
        }
    }

    private static void Decode13To32(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(26, longs, 19, 13, MASK32_13, tmp, 0, MASK32_6);
        for (int iter = 0, tmpIdx = 0, longsIdx = 52; iter < 2; ++iter, tmpIdx += 13, longsIdx += 6)
        {
            long l0 = tmp[tmpIdx + 0] << 7;
            l0 |= tmp[tmpIdx + 1] << 1;
            l0 |= (tmp[tmpIdx + 2] >>> 5) & MASK32_1;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 2] & MASK32_5) << 8;
            l1 |= tmp[tmpIdx + 3] << 2;
            l1 |= (tmp[tmpIdx + 4] >>> 4) & MASK32_2;
            longs[longsIdx + 1] = l1;
            long l2 = (tmp[tmpIdx + 4] & MASK32_4) << 9;
            l2 |= tmp[tmpIdx + 5] << 3;
            l2 |= (tmp[tmpIdx + 6] >>> 3) & MASK32_3;
            longs[longsIdx + 2] = l2;
            long l3 = (tmp[tmpIdx + 6] & MASK32_3) << 10;
            l3 |= tmp[tmpIdx + 7] << 4;
            l3 |= (tmp[tmpIdx + 8] >>> 2) & MASK32_4;
            longs[longsIdx + 3] = l3;
            long l4 = (tmp[tmpIdx + 8] & MASK32_2) << 11;
            l4 |= tmp[tmpIdx + 9] << 5;
            l4 |= (tmp[tmpIdx + 10] >>> 1) & MASK32_5;
            longs[longsIdx + 4] = l4;
            long l5 = (tmp[tmpIdx + 10] & MASK32_1) << 12;
            l5 |= tmp[tmpIdx + 11] << 6;
            l5 |= tmp[tmpIdx + 12] << 0;
            longs[longsIdx + 5] = l5;
        }
    }

    private static void Decode14To32(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(28, longs, 18, 14, MASK32_14, tmp, 0, MASK32_4);
        for (int iter = 0, tmpIdx = 0, longsIdx = 56; iter < 4; ++iter, tmpIdx += 7, longsIdx += 2)
        {
            long l0 = tmp[tmpIdx + 0] << 10;
            l0 |= tmp[tmpIdx + 1] << 6;
            l0 |= tmp[tmpIdx + 2] << 2;
            l0 |= (tmp[tmpIdx + 3] >>> 2) & MASK32_2;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 3] & MASK32_2) << 12;
            l1 |= tmp[tmpIdx + 4] << 8;
            l1 |= tmp[tmpIdx + 5] << 4;
            l1 |= tmp[tmpIdx + 6] << 0;
            longs[longsIdx + 1] = l1;
        }
    }

    private static void Decode15To32(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(30, longs, 17, 15, MASK32_15, tmp, 0, MASK32_2);
        for (int iter = 0, tmpIdx = 0, longsIdx = 60; iter < 2; ++iter, tmpIdx += 15, longsIdx += 2)
        {
            long l0 = tmp[tmpIdx + 0] << 13;
            l0 |= tmp[tmpIdx + 1] << 11;
            l0 |= tmp[tmpIdx + 2] << 9;
            l0 |= tmp[tmpIdx + 3] << 7;
            l0 |= tmp[tmpIdx + 4] << 5;
            l0 |= tmp[tmpIdx + 5] << 3;
            l0 |= tmp[tmpIdx + 6] << 1;
            l0 |= (tmp[tmpIdx + 7] >>> 1) & MASK32_1;
            longs[longsIdx + 0] = l0;
            long l1 = (tmp[tmpIdx + 7] & MASK32_1) << 14;
            l1 |= tmp[tmpIdx + 8] << 12;
            l1 |= tmp[tmpIdx + 9] << 10;
            l1 |= tmp[tmpIdx + 10] << 8;
            l1 |= tmp[tmpIdx + 11] << 6;
            l1 |= tmp[tmpIdx + 12] << 4;
            l1 |= tmp[tmpIdx + 13] << 2;
            l1 |= tmp[tmpIdx + 14] << 0;
            longs[longsIdx + 1] = l1;
        }
    }

    private static void Decode16To32(PostingDecodingUtil pdu, long[] tmp, long[] longs)
    {
        pdu.SplitLongs(32, longs, 16, 16, MASK32_16, longs, 32, MASK32_16);
    }
}