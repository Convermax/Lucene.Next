using static Org.Apache.Lucene.Util.Packed.AbstractBlockPackedWriter;
using static Org.Apache.Lucene.Util.Packed.PackedInts;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Util.Packed;
public class MonotonicBlockPackedReader : Org.Apache.Lucene.Search.LongValues, Accountable
{
    internal static long Expected(long origin, float average, int index)
    {
        return origin + (long)((average * (long)(index)));
    }

    // #bits in a block
    private static readonly int BLOCK_SIZE = (sizeof(byte) * 8);
    // The #bits representing BLOCK_SIZE
    private static readonly int BLOCK_BITS = 3;
    // x % BLOCK_SIZE
    private static readonly int MOD_MASK = BLOCK_SIZE - 1;
    internal readonly int blockShift, blockMask;
    internal readonly long valueCount;
    internal readonly long[] minValues;
    internal readonly float[] averages;
    internal readonly Org.Apache.Lucene.Search.LongValues[] subReaders;
    internal readonly long sumBPV;
    internal readonly long totalByteCount;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public static MonotonicBlockPackedReader Of(IndexInput @in, int packedIntsVersion, int blockSize, long valueCount)
    {
        return new MonotonicBlockPackedReader(@in, packedIntsVersion, blockSize, valueCount);
    }

    private MonotonicBlockPackedReader(IndexInput @in, int packedIntsVersion, int blockSize, long valueCount)
    {
        this.valueCount = valueCount;
        blockShift = CheckBlockSize(blockSize, MIN_BLOCK_SIZE, MAX_BLOCK_SIZE);
        blockMask = blockSize - 1;
        int numBlocks = NumBlocks(valueCount, blockSize);
        minValues = new long[numBlocks];
        averages = new float[numBlocks];
        subReaders = new Org.Apache.Lucene.Search.LongValues[numBlocks];
        long sumBPV = 0, totalByteCount = 0;
        for (int i = 0; i < numBlocks; ++i)
        {
            minValues[i] = @in.ReadZLong();
            averages[i] = Float.IntBitsToFloat(@in.ReadInt());
            int bitsPerValue = @in.ReadVInt();
            sumBPV += bitsPerValue;
            if (bitsPerValue > 64)
            {
                throw new System.IO.IOException("Corrupted");
            }

            if (bitsPerValue == 0)
            {
                subReaders[i] = LongValues.ZEROES;
            }
            else
            {
                int size = (int)(Math.Min(blockSize, valueCount - (long)(i) * blockSize));
                int byteCount = Math.ToIntExact(PackedInts.Format.PACKED.ByteCount(packedIntsVersion, size, bitsPerValue));
                totalByteCount += byteCount;
                byte[] blocks = new byte[byteCount];
                @in.ReadBytes(blocks, 0, byteCount);
                long maskRight = ((1 << bitsPerValue) - 1);
                int bpvMinusBlockSize = bitsPerValue - BLOCK_SIZE;
                subReaders[i] = new AnonymousOrgApacheLuceneSearchLongValues(bitsPerValue, bpvMinusBlockSize, blocks, maskRight);
            }
        }

        this.sumBPV = sumBPV;
        this.totalByteCount = totalByteCount;
    }

    private sealed class AnonymousOrgApacheLuceneSearchLongValues : Org.Apache.Lucene.Search.LongValues
    {
        public long Get(long index)
        {
            // The abstract index in a bit stream
            long majorBitPos = index * bitsPerValue;
            // The offset of the first block in the backing byte-array
            int blockOffset = (int)((majorBitPos >>> BLOCK_BITS));
            // The number of value-bits after the first byte
            long endBits = (majorBitPos & MOD_MASK) + bpvMinusBlockSize;
            if (endBits <= 0)
            {
                // Single block
                return ((blocks[blockOffset] & 0xFF) >>> -endBits) & maskRight;
            }

            // Multiple blocks
            long value = ((blocks[blockOffset++] & 0xFF) << endBits) & maskRight;
            while (endBits > BLOCK_SIZE)
            {
                endBits -= BLOCK_SIZE;
                value |= (blocks[blockOffset++] & 0xFF) << endBits;
            }

            return value | ((blocks[blockOffset] & 0xFF) >>> (BLOCK_SIZE - endBits));
        }

        public override long LongValue()
        {
            throw new NotImplementedException();
        }

        public override bool AdvanceExact(int doc)
        {
            throw new NotImplementedException();
        }

        private readonly int bitsPerValue;
        private readonly int bpvMinusBlockSize;
        private readonly byte[] blocks;
        private readonly long maskRight;
        public AnonymousOrgApacheLuceneSearchLongValues(int bitsPerValue, int bpvMinusBlockSize, byte[] blocks, long maskRight)
        {
            this.bitsPerValue = bitsPerValue;
            this.bpvMinusBlockSize = bpvMinusBlockSize;
            this.blocks = blocks;
            this.maskRight = maskRight;
        }
    }

    public virtual long Get(long index)
    {
        int block = (int)((index >>> blockShift));
        int idx = (int)((index & blockMask));
        return Expected(minValues[block], averages[block], idx) + subReaders[block][idx];
    }

    /// <summary>
    /// Returns the number of values
    /// </summary>
    public virtual long Size()
    {
        return valueCount;
    }

    public virtual long RamBytesUsed()
    {
        long sizeInBytes = 0;
        sizeInBytes += RamUsageEstimator.SizeOf(minValues);
        sizeInBytes += RamUsageEstimator.SizeOf(averages);
        sizeInBytes += totalByteCount;
        return sizeInBytes;
    }

    public override string ToString()
    {
        long avgBPV = subReaders.Length == 0 ? 0 : sumBPV / subReaders.Length;
        return GetType().GetSimpleName() + "(blocksize=" + (1 << blockShift) + ",size=" + valueCount + ",avgBPV=" + avgBPV + ")";
    }

    public override long LongValue()
    {
        throw new NotImplementedException();
    }

    public override bool AdvanceExact(int doc)
    {
        throw new NotImplementedException();
    }

    public long this[long index]
    {
        get
        {
            return Get(index);
        }
    }
}