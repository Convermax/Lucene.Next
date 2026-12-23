using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Util.Packed;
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
internal sealed class PForUtil
{
    private static readonly int MAX_EXCEPTIONS = 7;
    internal static bool AllEqual(int[] l)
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

    static PForUtil()
    {
        if (Asserts.Enabled && !(ForUtil.BLOCK_SIZE <= 256))
            throw new InvalidOperationException("blocksize must fit in one byte. got " + ForUtil.BLOCK_SIZE);
    }

    private readonly ForUtil forUtil;
    internal PForUtil(ForUtil forUtil)
    {
        this.forUtil = forUtil;
    }

    /// <summary>
    /// Encode 256 integers from {@code ints} into {@code out}.
    /// </summary>
    internal void Encode(int[] ints, Lucene.Store.DataOutput @out)
    {
        // histogram of bit widths
        int[] histogram = new int[32];
        int maxBitsRequired = 0;
        for (int i = 0; i < ForUtil.BLOCK_SIZE; ++i)
        {
            int v = ints[i];
            int bits = PackedInts.BitsRequired(v);
            histogram[bits]++;
            maxBitsRequired = Math.Max(maxBitsRequired, bits);
        }

        // We store patch on a byte, so we can't decrease bits by more than 8
        int minBits = Math.Max(0, maxBitsRequired - 8);
        int cumulativeExceptions = 0;
        int patchedBitsRequired = maxBitsRequired;
        int numExceptions = 0;
        for (int b = maxBitsRequired; b >= minBits; --b)
        {
            if (cumulativeExceptions > MAX_EXCEPTIONS)
            {
                break;
            }

            patchedBitsRequired = b;
            numExceptions = cumulativeExceptions;
            cumulativeExceptions += histogram[b];
        }

        int maxUnpatchedValue = (1 << patchedBitsRequired) - 1;
        byte[] exceptions = new byte[numExceptions * 2];
        if (numExceptions > 0)
        {
            int exceptionCount = 0;
            for (int i = 0; i < ForUtil.BLOCK_SIZE; ++i)
            {
                if (ints[i] > maxUnpatchedValue)
                {
                    exceptions[exceptionCount * 2] = (byte)(i);
                    exceptions[exceptionCount * 2 + 1] = (byte)((ints[i] >>> patchedBitsRequired));
                    ints[i] &= maxUnpatchedValue;
                    exceptionCount++;
                }
            }

            if (Asserts.Enabled && !(exceptionCount == numExceptions))
                throw new InvalidOperationException(exceptionCount + " " + numExceptions);
        }

        if (AllEqual(ints) && maxBitsRequired <= 8)
        {
            for (int i = 0; i < numExceptions; ++i)
            {
                exceptions[2 * i + 1] = (byte)(((uint)(exceptions[2 * i + 1]) << patchedBitsRequired));
            }

            @out.WriteByte((byte)((numExceptions << 5)));
            @out.WriteVInt(ints[0]);
        }
        else
        {
            int token = (numExceptions << 5) | patchedBitsRequired;
            @out.WriteByte((byte)(token));
            forUtil.Encode(ints, patchedBitsRequired, @out);
        }

        @out.WriteBytes(exceptions, exceptions.Length);
    }

    /// <summary>
    /// Decode 256 integers into {@code ints}.
    /// </summary>
    internal void Decode(PostingDecodingUtil pdu, int[] ints)
    {
        var @in = pdu.@in;
        int token = unchecked((int)(uint)(@in.ReadByte()));
        int bitsPerValue = token & 0x1f;
        if (bitsPerValue == 0)
        {
            DummyArrays.Fill(ints, 0, ForUtil.BLOCK_SIZE, @in.ReadVInt());
        }
        else
        {
            forUtil.Decode(bitsPerValue, pdu, ints);
        }

        int numExceptions = token >>> 5;
        for (int i = 0; i < numExceptions; ++i)
        {
            ints[(uint)(@in.ReadByte())] |= unchecked((int)(uint)(@in.ReadByte()) << bitsPerValue);
        }
    }

    /// <summary>
    /// Skip 256 integers.
    /// </summary>
    internal static void Skip(Lucene.Store.DataInput @in)
    {
        int token = (int)(uint)(@in.ReadByte());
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