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

namespace Lucene.Util.Packed;
internal class BulkOperationPacked : BulkOperation
{
    private readonly int bitsPerValue;
    private readonly int longBlockCount;
    private readonly int longValueCount;
    private readonly int byteBlockCount;
    private readonly int byteValueCount;
    private readonly long mask;
    private readonly int intMask;
    public BulkOperationPacked(int bitsPerValue)
    {
        this.bitsPerValue = bitsPerValue;
        if (Asserts.Enabled && !(bitsPerValue > 0 && bitsPerValue <= 64))
            throw new InvalidOperationException("bitsPerValue>0&&bitsPerValue<=64");
        int blocks = bitsPerValue;
        while ((blocks & 1) == 0)
        {
            blocks >>>= 1;
        }

        this.longBlockCount = blocks;
        this.longValueCount = 64 * longBlockCount / bitsPerValue;
        int byteBlockCount = 8 * longBlockCount;
        int byteValueCount = longValueCount;
        while ((byteBlockCount & 1) == 0 && (byteValueCount & 1) == 0)
        {
            byteBlockCount >>>= 1;
            byteValueCount >>>= 1;
        }

        this.byteBlockCount = byteBlockCount;
        this.byteValueCount = byteValueCount;
        if (bitsPerValue == 64)
        {
            this.mask = ~0L;
        }
        else
        {
            this.mask = (1L << bitsPerValue) - 1;
        }

        this.intMask = (int)(mask);
        if (Asserts.Enabled && !(longValueCount * bitsPerValue == 64 * longBlockCount))
            throw new InvalidOperationException("longValueCount*bitsPerValue==64*longBlockCount");
    }

    public override int LongBlockCount()
    {
        return longBlockCount;
    }

    public override int LongValueCount()
    {
        return longValueCount;
    }

    public override int ByteBlockCount()
    {
        return byteBlockCount;
    }

    public override int ByteValueCount()
    {
        return byteValueCount;
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        int bitsLeft = 64;
        for (int i = 0; i < longValueCount * iterations; ++i)
        {
            bitsLeft -= bitsPerValue;
            if (bitsLeft < 0)
            {
                values[valuesOffset++] = ((blocks[blocksOffset++] & ((1L << (bitsPerValue + bitsLeft)) - 1)) << -bitsLeft) | (blocks[blocksOffset] >>> (64 + bitsLeft));
                bitsLeft += 64;
            }
            else
            {
                values[valuesOffset++] = (blocks[blocksOffset] >>> bitsLeft) & mask;
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        long nextValue = 0L;
        int bitsLeft = bitsPerValue;
        for (int i = 0; i < iterations * byteBlockCount; ++i)
        {
            long bytes = blocks[blocksOffset++] & 0xFFL;
            if (bitsLeft > 8)
            {
                // just buffer
                bitsLeft -= 8;
                nextValue |= bytes << bitsLeft;
            }
            else
            {
                // flush
                int bits = 8 - bitsLeft;
                values[valuesOffset++] = nextValue | (bytes >>> bits);
                while (bits >= bitsPerValue)
                {
                    bits -= bitsPerValue;
                    values[valuesOffset++] = (bytes >>> bits) & mask;
                }

                // then buffer
                bitsLeft = bitsPerValue - bits;
                nextValue = (bytes & ((1L << bits) - 1)) << bitsLeft;
            }
        }

        if (Asserts.Enabled && !(bitsLeft == bitsPerValue))
            throw new InvalidOperationException("bitsLeft==bitsPerValue");
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        if (bitsPerValue > 32)
        {
            throw new NotSupportedException("Cannot decode " + bitsPerValue + "-bits values into an int[]");
        }

        int bitsLeft = 64;
        for (int i = 0; i < longValueCount * iterations; ++i)
        {
            bitsLeft -= bitsPerValue;
            if (bitsLeft < 0)
            {
                values[valuesOffset++] = (int)((((blocks[blocksOffset++] & ((1L << (bitsPerValue + bitsLeft)) - 1)) << -bitsLeft) | (blocks[blocksOffset] >>> (64 + bitsLeft))));
                bitsLeft += 64;
            }
            else
            {
                values[valuesOffset++] = (int)(((blocks[blocksOffset] >>> bitsLeft) & mask));
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        int nextValue = 0;
        int bitsLeft = bitsPerValue;
        for (int i = 0; i < iterations * byteBlockCount; ++i)
        {
            int bytes = blocks[blocksOffset++] & 0xFF;
            if (bitsLeft > 8)
            {
                // just buffer
                bitsLeft -= 8;
                nextValue |= bytes << bitsLeft;
            }
            else
            {
                // flush
                int bits = 8 - bitsLeft;
                values[valuesOffset++] = nextValue | (bytes >>> bits);
                while (bits >= bitsPerValue)
                {
                    bits -= bitsPerValue;
                    values[valuesOffset++] = (bytes >>> bits) & intMask;
                }

                // then buffer
                bitsLeft = bitsPerValue - bits;
                nextValue = (bytes & ((1 << bits) - 1)) << bitsLeft;
            }
        }

        if (Asserts.Enabled && !(bitsLeft == bitsPerValue))
            throw new InvalidOperationException("bitsLeft==bitsPerValue");
    }

    public override void Encode(long[] values, int valuesOffset, long[] blocks, int blocksOffset, int iterations)
    {
        long nextBlock = 0;
        int bitsLeft = 64;
        for (int i = 0; i < longValueCount * iterations; ++i)
        {
            bitsLeft -= bitsPerValue;
            if (bitsLeft > 0)
            {
                nextBlock |= values[valuesOffset++] << bitsLeft;
            }
            else if (bitsLeft == 0)
            {
                nextBlock |= values[valuesOffset++];
                blocks[blocksOffset++] = nextBlock;
                nextBlock = 0;
                bitsLeft = 64;
            }
            else
            {
                // bitsLeft < 0
                nextBlock |= values[valuesOffset] >>> -bitsLeft;
                blocks[blocksOffset++] = nextBlock;
                nextBlock = (values[valuesOffset++] & ((1L << -bitsLeft) - 1)) << (64 + bitsLeft);
                bitsLeft += 64;
            }
        }
    }

    public override void Encode(int[] values, int valuesOffset, long[] blocks, int blocksOffset, int iterations)
    {
        long nextBlock = 0;
        int bitsLeft = 64;
        for (int i = 0; i < longValueCount * iterations; ++i)
        {
            bitsLeft -= bitsPerValue;
            if (bitsLeft > 0)
            {
                nextBlock |= (values[valuesOffset++] & 0xFFFFFFFFL) << bitsLeft;
            }
            else if (bitsLeft == 0)
            {
                nextBlock |= (values[valuesOffset++] & 0xFFFFFFFFL);
                blocks[blocksOffset++] = nextBlock;
                nextBlock = 0;
                bitsLeft = 64;
            }
            else
            {
                // bitsLeft < 0
                nextBlock |= (values[valuesOffset] & 0xFFFFFFFFL) >>> -bitsLeft;
                blocks[blocksOffset++] = nextBlock;
                nextBlock = (values[valuesOffset++] & ((1L << -bitsLeft) - 1)) << (64 + bitsLeft);
                bitsLeft += 64;
            }
        }
    }

    public override void Encode(long[] values, int valuesOffset, byte[] blocks, int blocksOffset, int iterations)
    {
        int nextBlock = 0;
        int bitsLeft = 8;
        for (int i = 0; i < byteValueCount * iterations; ++i)
        {
            long v = values[valuesOffset++];
            if (Asserts.Enabled && !(PackedInts.UnsignedBitsRequired(v) <= bitsPerValue))
                throw new InvalidOperationException("PackedInts.UnsignedBitsRequired(v)<=bitsPerValue");
            if (bitsPerValue < bitsLeft)
            {
                // just buffer
                nextBlock |=(int) (v << (bitsLeft - bitsPerValue));
                bitsLeft -= bitsPerValue;
            }
            else
            {
                // flush as many blocks as possible
                int bits = bitsPerValue - bitsLeft;
                blocks[blocksOffset++] = (byte)((nextBlock | (v >>> bits)));
                while (bits >= 8)
                {
                    bits -= 8;
                    blocks[blocksOffset++] = (byte)((v >>> bits));
                }

                // then buffer
                bitsLeft = 8 - bits;
                nextBlock = (int)(((v & ((1L << bits) - 1)) << bitsLeft));
            }
        }

        if (Asserts.Enabled && !(bitsLeft == 8))
            throw new InvalidOperationException("bitsLeft==8");
    }

    public override void Encode(int[] values, int valuesOffset, byte[] blocks, int blocksOffset, int iterations)
    {
        int nextBlock = 0;
        int bitsLeft = 8;
        for (int i = 0; i < byteValueCount * iterations; ++i)
        {
            int v = values[valuesOffset++];
            if (Asserts.Enabled && !(PackedInts.BitsRequired(v & 0xFFFFFFFFL) <= bitsPerValue))
                throw new InvalidOperationException("PackedInts.BitsRequired(v&0xFFFFFFFFL)<=bitsPerValue");
            if (bitsPerValue < bitsLeft)
            {
                // just buffer
                nextBlock |= v << (bitsLeft - bitsPerValue);
                bitsLeft -= bitsPerValue;
            }
            else
            {
                // flush as many blocks as possible
                int bits = bitsPerValue - bitsLeft;
                blocks[blocksOffset++] = (byte)((nextBlock | (v >>> bits)));
                while (bits >= 8)
                {
                    bits -= 8;
                    blocks[blocksOffset++] = (byte)((v >>> bits));
                }

                // then buffer
                bitsLeft = 8 - bits;
                nextBlock = (v & ((1 << bits) - 1)) << bitsLeft;
            }
        }

        if (Asserts.Enabled && !(bitsLeft == 8))
            throw new InvalidOperationException("bitsLeft==8");
    }
}