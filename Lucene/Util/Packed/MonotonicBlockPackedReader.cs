using Lucene.Store;
using static Lucene.Util.Packed.AbstractBlockPackedWriter;
using static Lucene.Util.Packed.PackedInts;

namespace Lucene.Util.Packed;

/// <summary>
/// Provides random access to a stream written with <see cref="MonotonicBlockPackedWriter"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class MonotonicBlockPackedReader : LongValues, IAccountable
{
    internal static long Expected(long origin, float average, int index)
    {
        return origin + (long)(average * (long)index);
    }

    // #bits in a block
    private static readonly int BlockSize = (sizeof(byte) * 8);
    // The #bits representing BlockSize
    private static readonly int BlockBits = 3;
    // x % BlockSize
    private static readonly int ModMask = BlockSize - 1;
    internal readonly int blockShift, blockMask;
    internal readonly long valueCount;
    internal readonly long[] minValues;
    internal readonly float[] averages;
    internal readonly LongValues[] subReaders;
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
        blockShift = CheckBlockSize(blockSize, MinBlockSize, MaxBlockSize);
        blockMask = blockSize - 1;
        int numBlocks = NumBlocks(valueCount, blockSize);
        minValues = new long[numBlocks];
        averages = new float[numBlocks];
        subReaders = new LongValues[numBlocks];
        long sumBPV = 0, totalByteCount = 0;
        for (int i = 0; i < numBlocks; ++i)
        {
            minValues[i] = @in.ReadZLong();
            averages[i] = FloatUtils.IntBitsToFloat(@in.ReadInt());
            int bitsPerValue = @in.ReadVInt();
            sumBPV += bitsPerValue;
            if (bitsPerValue > 64)
            {
                throw new IOException("Corrupted");
            }

            if (bitsPerValue == 0)
            {
                subReaders[i] = LongValues.Zeroes;
            }
            else
            {
                int size = (int)Math.Min(blockSize, valueCount - (long)i * blockSize);
                int byteCount = checked((int)PackedInts.Format.Packed.GetByteCount(packedIntsVersion, size, bitsPerValue));
                totalByteCount += byteCount;
                byte[] blocks = new byte[byteCount];
                @in.ReadBytes(blocks, 0, byteCount);
                long maskRight = ((1L << bitsPerValue) - 1);
                int bpvMinusBlockSize = bitsPerValue - BlockSize;
                subReaders[i] = new AnonymousLongValues(bitsPerValue, bpvMinusBlockSize, blocks, maskRight);
            }
        }

        this.sumBPV = sumBPV;
        this.totalByteCount = totalByteCount;
    }

    private sealed class AnonymousLongValues : LongValues
    {
        public override long Get(long index)
        {
            // The abstract index in a bit stream
            long majorBitPos = index * bitsPerValue;
            // The offset of the first block in the backing byte-array
            int blockOffset = (int)(majorBitPos >>> BlockBits);
            // The number of value-bits after the first byte
            long endBits = (majorBitPos & ModMask) + bpvMinusBlockSize;
            if (endBits <= 0)
            {
                // Single block
                return ((blocks[blockOffset] & 0xFFL) >>> (int)-endBits) & maskRight;
            }

            // Multiple blocks
            long value = ((blocks[blockOffset++] & 0xFFL) << (int)endBits) & maskRight;
            while (endBits > BlockSize)
            {
                endBits -= BlockSize;
                value |= (blocks[blockOffset++] & 0xFFL) << (int)endBits;
            }

            return value | ((blocks[blockOffset] & 0xFFL) >>> (int)(BlockSize - endBits));
        }

        private readonly int bitsPerValue;
        private readonly int bpvMinusBlockSize;
        private readonly byte[] blocks;
        private readonly long maskRight;
        public AnonymousLongValues(int bitsPerValue, int bpvMinusBlockSize, byte[] blocks, long maskRight)
        {
            this.bitsPerValue = bitsPerValue;
            this.bpvMinusBlockSize = bpvMinusBlockSize;
            this.blocks = blocks;
            this.maskRight = maskRight;
        }
    }

    public override long Get(long index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < valueCount))
            throw new InvalidOperationException("index>=0&&index<valueCount");
        int block = (int)(index >>> blockShift);
        int idx = (int)(index & blockMask);
        return Expected(minValues[block], averages[block], idx) + subReaders[block][idx];
    }

    /// <summary>
    /// Returns the number of values
    /// </summary>
    public virtual long Count => valueCount;

    public virtual long RamBytesUsed
    {
        get
        {
            long sizeInBytes = 0;
            sizeInBytes += RamUsageEstimator.SizeOf(minValues);
            sizeInBytes += RamUsageEstimator.SizeOf(averages);
            sizeInBytes += totalByteCount;
            return sizeInBytes;
        }
    }

    public override string ToString()
    {
        long avgBPV = subReaders.Length == 0 ? 0 : sumBPV / subReaders.Length;
        return GetType().GetSimpleName() + "(blocksize=" + (1L << blockShift) + ",size=" + valueCount + ",avgBPV=" + avgBPV + ")";
    }

    public new long this[long index]
    {
        get
        {
            return Get(index);
        }
    }
}
