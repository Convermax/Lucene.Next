using Org.Apache.Lucene.Internal.Vectorization;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Lucene912;
internal sealed class PForUtil
{
    private static readonly int MAX_EXCEPTIONS = 7;
    internal static bool AllEqual(long[] l)
    {
        for (int i = 1; i < ForUtil.BLOCK_SIZE; ++i)
        {
            if (l[i] != l[0])
            {
                return false;
            }
        }

        return true;
    }

    private readonly ForUtil forUtil;
    internal PForUtil(ForUtil forUtil)
    {
        if (!(ForUtil.BLOCK_SIZE <= 256))
            throw new InvalidOperationException("blocksize must fit in one byte. got " + ForUtil.BLOCK_SIZE);
        this.forUtil = forUtil;
    }

    /// <summary>
    /// Encode 128 integers from {@code longs} into {@code out}.
    /// </summary>
    internal void Encode(long[] longs, Org.Apache.Lucene.Store.DataOutput @out)
    {
        // Determine the top MAX_EXCEPTIONS + 1 values
        LongHeap top = new LongHeap(MAX_EXCEPTIONS + 1);
        for (int i = 0; i <= MAX_EXCEPTIONS; ++i)
        {
            top.Push(longs[i]);
        }

        long topValue = top.Top();
        for (int i = MAX_EXCEPTIONS + 1; i < ForUtil.BLOCK_SIZE; ++i)
        {
            if (longs[i] > topValue)
            {
                topValue = top.UpdateTop(longs[i]);
            }
        }

        long max = 0;
        for (int i = 1; i <= top.Count(); ++i)
        {
            max = Math.Max(max, top[i]);
        }

        int maxBitsRequired = PackedInts.BitsRequired(max);
        // We store the patch on a byte, so we can't decrease the number of bits required by more than 8
        int patchedBitsRequired = Math.Max(PackedInts.BitsRequired(topValue), maxBitsRequired - 8);
        int numExceptions = 0;
        long maxUnpatchedValue = (1 << patchedBitsRequired) - 1;
        for (int i = 2; i <= top.Count(); ++i)
        {
            if (top[i] > maxUnpatchedValue)
            {
                numExceptions++;
            }
        }

        byte[] exceptions = new byte[numExceptions * 2];
        if (numExceptions > 0)
        {
            int exceptionCount = 0;
            for (int i = 0; i < ForUtil.BLOCK_SIZE; ++i)
            {
                if (longs[i] > maxUnpatchedValue)
                {
                    exceptions[exceptionCount * 2] = (byte)(i);
                    exceptions[exceptionCount * 2 + 1] = (byte)((longs[i] >>> patchedBitsRequired));
                    longs[i] &= maxUnpatchedValue;
                    exceptionCount++;
                }
            }

            if (!(exceptionCount == numExceptions))
                throw new InvalidOperationException(exceptionCount + " " + numExceptions);
        }

        if (AllEqual(longs) && maxBitsRequired <= 8)
        {
            for (int i = 0; i < numExceptions; ++i)
            {
                exceptions[2 * i + 1] = (byte)(((ulong)(exceptions[2 * i + 1]) << patchedBitsRequired));
            }

            @out.WriteByte((byte)((numExceptions << 5)));
            @out.WriteVLong(longs[0]);
        }
        else
        {
            int token = (numExceptions << 5) | patchedBitsRequired;
            @out.WriteByte((byte)(token));
            forUtil.Encode(longs, patchedBitsRequired, @out);
        }

        @out.WriteBytes(exceptions, exceptions.Length);
    }

    /// <summary>
    /// Decode 128 integers into {@code ints}.
    /// </summary>
    internal void Decode(PostingDecodingUtil pdu, long[] longs)
    {
        int token = (uint)(pdu.@in.ReadByte());
        int bitsPerValue = token & 0x1f;
        int numExceptions = token >>> 5;
        if (bitsPerValue == 0)
        {
            DummyArrays.Fill(longs, 0, ForUtil.BLOCK_SIZE, pdu.@in.ReadVLong());
        }
        else
        {
            forUtil.Decode(bitsPerValue, pdu, longs);
        }

        for (int i = 0; i < numExceptions; ++i)
        {
            longs[(uint)(pdu.@in.ReadByte())] |= (ulong)(pdu.@in.ReadByte()) << bitsPerValue;
        }
    }

    /// <summary>
    /// Skip 128 integers.
    /// </summary>
    internal void Skip(Org.Apache.Lucene.Store.DataInput @in)
    {
        int token = (uint)(@in.ReadByte());
        int bitsPerValue = token & 0x1f;
        int numExceptions = token >>> 5;
        if (bitsPerValue == 0)
        {
            @in.ReadVLong();
            @in.SkipBytes((numExceptions << 1));
        }
        else
        {
            @in.SkipBytes(ForUtil.NumBytes(bitsPerValue) + (numExceptions << 1));
        }
    }
}
