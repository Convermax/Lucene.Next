using static Lucene.Util.BitUtil;
using static Lucene.Util.Packed.AbstractBlockPackedWriter;
using static Lucene.Util.Packed.PackedInts;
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

namespace Lucene.Util.Packed;
public sealed class BlockPackedReaderIterator
{
    // same as DataInput.readVLong but supports negative values
    internal static long ReadVLong(Lucene.Store.DataInput @in)
    {
        long l = 0L;
        for (int shift = 0; shift < 56; shift += 7)
        {
            byte b = @in.ReadByte();
            l |= (b & 0x7FL) << shift;
            if ((b & 0x80) == 0)
            {
                return l;
            }
        }

        return l | ((@in.ReadByte() & 0xFFL) << 56);
    }

    internal Lucene.Store.DataInput @in;
    internal readonly int packedIntsVersion;
    internal long valueCount;
    internal readonly int blockSize;
    internal readonly long[] values;
    internal readonly LongsRef valuesRef;
    internal byte[] blocks;
    internal int off;
    internal long ord;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "blockSize">the number of values of a block, must be equal to the block size of the {@link
    ///     BlockPackedWriter} which has been used to write the stream</param>
    public BlockPackedReaderIterator(Lucene.Store.DataInput @in, int packedIntsVersion, int blockSize, long valueCount)
    {
        CheckBlockSize(blockSize, MIN_BLOCK_SIZE, MAX_BLOCK_SIZE);
        this.packedIntsVersion = packedIntsVersion;
        this.blockSize = blockSize;
        this.values = new long[blockSize];
        this.valuesRef = new LongsRef(this.values, 0, 0);
        Reset(@in, valueCount);
    }

    /// <summary>
    /// Reset the current reader to wrap a stream of <code>valueCount</code> values contained in <code>
    /// in</code>. The block size remains unchanged.
    /// </summary>
    public void Reset(Lucene.Store.DataInput @in, long valueCount)
    {
        this.@in = @in;
        if (Asserts.Enabled && !(valueCount >= 0))
            throw new InvalidOperationException("valueCount>=0");
        this.valueCount = valueCount;
        off = blockSize;
        ord = 0;
    }

    /// <summary>
    /// Skip exactly <code>count</code> values.
    /// </summary>
    public void Skip(long count)
    {
        if (Asserts.Enabled && !(count >= 0))
            throw new InvalidOperationException("count>=0");
        if (ord + count > valueCount || ord + count < 0)
        {
            throw new System.IO.EndOfStreamException();
        }

        // 1. skip buffered values
        int skipBuffer = (int)(Math.Min(count, blockSize - off));
        off += skipBuffer;
        ord += skipBuffer;
        count -= skipBuffer;
        if (count == 0L)
        {
            return;
        }

        // 2. skip as many blocks as necessary
        if (Asserts.Enabled && !(off == blockSize))
            throw new InvalidOperationException("off==blockSize");
        while (count >= blockSize)
        {
            int token = @in.ReadByte() & 0xFF;
            int bitsPerValue = token >>> BPV_SHIFT;
            if (bitsPerValue > 64)
            {
                throw new System.IO.IOException("Corrupted");
            }

            if ((token & MIN_VALUE_EQUALS_0) == 0)
            {
                ReadVLong(@in);
            }

            long blockBytes = PackedInts.Format.PACKED.ByteCount(packedIntsVersion, blockSize, bitsPerValue);
            SkipBytes(blockBytes);
            ord += blockSize;
            count -= blockSize;
        }

        if (count == 0L)
        {
            return;
        }

        // 3. skip last values
        if (Asserts.Enabled && !(count < blockSize))
            throw new InvalidOperationException("count<blockSize");
        Refill();
        ord += count;
        off += (int) count;
    }

    private void SkipBytes(long count)
    {
        if (@in is IndexInput iin)
        {
            iin.Seek(iin.GetFilePointer() + count);
        }
        else
        {
            if (blocks == null)
            {
                blocks = new byte[blockSize];
            }

            long skipped = 0;
            while (skipped < count)
            {
                int toSkip = (int)(Math.Min(blocks.Length, count - skipped));
                @in.ReadBytes(blocks, 0, toSkip);
                skipped += toSkip;
            }
        }
    }

    /// <summary>
    /// Read the next value.
    /// </summary>
    public long Next()
    {
        if (ord == valueCount)
        {
            throw new System.IO.EndOfStreamException();
        }

        if (off == blockSize)
        {
            Refill();
        }

        long value = values[off++];
        ++ord;
        return value;
    }

    /// <summary>
    /// Read between <code>1</code> and <code>count</code> values.
    /// </summary>
    public LongsRef Next(int count)
    {
        if (Asserts.Enabled && !(count > 0))
            throw new InvalidOperationException("count>0");
        if (ord == valueCount)
        {
            throw new System.IO.EndOfStreamException();
        }

        if (off == blockSize)
        {
            Refill();
        }

        count = Math.Min(count, blockSize - off);
        count = (int)(Math.Min(count, valueCount - ord));
        valuesRef.offset = off;
        valuesRef.length = count;
        off += count;
        ord += count;
        return valuesRef;
    }

    private void Refill()
    {
        int token = @in.ReadByte() & 0xFF;
        bool minEquals0 = (token & MIN_VALUE_EQUALS_0) != 0;
        int bitsPerValue = token >>> BPV_SHIFT;
        if (bitsPerValue > 64)
        {
            throw new System.IO.IOException("Corrupted");
        }

        long minValue = minEquals0 ? 0L : ZigZagDecode(1L + ReadVLong(@in));
        if (Asserts.Enabled && !(minEquals0 || minValue != 0))
            throw new InvalidOperationException("minEquals0||minValue!=0");
        if (bitsPerValue == 0)
        {
            DummyArrays.Fill(values, minValue);
        }
        else
        {
            PackedInts.Decoder decoder = PackedInts.GetDecoder(PackedInts.Format.PACKED, packedIntsVersion, bitsPerValue);
            int iterations = blockSize / decoder.ByteValueCount();
            int blocksSize = iterations * decoder.ByteBlockCount();
            if (blocks == null || blocks.Length < blocksSize)
            {
                blocks = new byte[blocksSize];
            }

            int valueCount = (int)(Math.Min(this.valueCount - ord, blockSize));
            int blocksCount = (int)(PackedInts.Format.PACKED.ByteCount(packedIntsVersion, valueCount, bitsPerValue));
            @in.ReadBytes(blocks, 0, blocksCount);
            decoder.Decode(blocks, 0, values, 0, iterations);
            if (minValue != 0)
            {
                for (int i = 0; i < valueCount; ++i)
                {
                    values[i] += minValue;
                }
            }
        }

        off = 0;
    }

    /// <summary>
    /// Return the offset of the next value to read.
    /// </summary>
    public long Ord()
    {
        return ord;
    }
}