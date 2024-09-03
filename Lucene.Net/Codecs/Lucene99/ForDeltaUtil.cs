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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene99;
public class ForDeltaUtil
{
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

    private readonly ForUtil forUtil;
    internal ForDeltaUtil(ForUtil forUtil)
    {
        this.forUtil = forUtil;
    }

    /// <summary>
    /// Encode deltas of a strictly monotonically increasing sequence of integers. The provided {@code
    /// longs} are expected to be deltas between consecutive values.
    /// </summary>
    internal virtual void EncodeDeltas(long[] longs, Org.Apache.Lucene.Store.DataOutput @out)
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

            int bitsPerValue = PackedInts.BitsRequired(or);
            @out.WriteByte((byte)(bitsPerValue));
            forUtil.Encode(longs, bitsPerValue, @out);
        }
    }

    /// <summary>
    /// Decode deltas, compute the prefix sum and add {@code base} to all decoded longs.
    /// </summary>
    internal virtual void DecodeAndPrefixSum(Org.Apache.Lucene.Store.DataInput @in, long @base, long[] longs)
    {
        int bitsPerValue = Byte.ToUnsignedInt(@in.ReadByte());
        if (bitsPerValue == 0)
        {
            PrefixSumOfOnes(longs, @base);
        }
        else
        {
            forUtil.DecodeAndPrefixSum(bitsPerValue, @in, @base, longs);
        }
    }
}