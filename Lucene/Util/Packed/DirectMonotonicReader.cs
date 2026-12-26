using System.Runtime.Intrinsics;
using Lucene.Store;

namespace Lucene.Util.Packed;

/// <summary>
/// Retrieves an instance previously written by <see cref="DirectMonotonicWriter"/>.
/// </summary>
/// <seealso cref="DirectMonotonicWriter"/>
public sealed class DirectMonotonicReader : LongValues
{
    /// <summary>
    /// In-memory metadata that needs to be kept around for <see cref="DirectMonotonicReader"/> to read data
    /// from disk.
    /// </summary>
    public class Meta
    {
        // Use a shift of 63 so that there would be a single block regardless of the number of values.
        internal static readonly Meta SingleZeroBlock = new Meta(1L, 63);
        internal readonly int blockShift;
        internal readonly int numBlocks;
        internal readonly long[] mins;
        internal readonly float[] avgs;
        internal readonly byte[] bpvs;
        internal readonly long[] offsets;
        internal Meta(long numValues, int blockShift)
        {
            this.blockShift = blockShift;
            long numBlocks = numValues >>> blockShift;
            if ((numBlocks << blockShift) < numValues)
            {
                numBlocks += 1;
            }

            this.numBlocks = (int)numBlocks;
            this.mins = new long[this.numBlocks];
            this.avgs = new float[this.numBlocks];
            this.bpvs = new byte[this.numBlocks];
            this.offsets = new long[this.numBlocks];
        }
    }

    /// <summary>
    /// Load metadata from the given <see cref="IndexInput"/>.
    /// </summary>
    /// <seealso cref="DirectMonotonicReader.GetInstance(Meta, IRandomAccessInput)"/>
    public static Meta LoadMeta(IndexInput metaIn, long numValues, int blockShift)
    {
        bool allValuesZero = true;
        Meta meta = new Meta(numValues, blockShift);
        for (int i = 0; i < meta.numBlocks; ++i)
        {
            long min = metaIn.ReadLong();
            meta.mins[i] = min;
            int avgInt = metaIn.ReadInt();
            meta.avgs[i] = FloatUtils.IntBitsToFloat(avgInt);
            meta.offsets[i] = metaIn.ReadLong();
            byte bpvs = metaIn.ReadByte();
            meta.bpvs[i] = bpvs;
            allValuesZero = allValuesZero && min == 0L && avgInt == 0 && bpvs == 0;
        }

        // save heap in case all values are zero
        return allValuesZero ? Meta.SingleZeroBlock : meta;
    }

    /// <summary>
    /// Retrieves a non-merging instance from the specified slice.
    /// </summary>
    public static DirectMonotonicReader GetInstance(Meta meta, IRandomAccessInput data)
    {
        return GetInstance(meta, data, false);
    }

    /// <summary>
    /// Retrieves an instance from the specified slice.
    /// </summary>
    public static DirectMonotonicReader GetInstance(Meta meta, IRandomAccessInput data, bool merging)
    {
        return GetInstance(meta, data, merging, false);
    }

    /// <summary>
    /// With <c>inOrder</c> for one reader alone who asks for values that lie close together: they come from the file by the block, see <see cref="DirectBlock.Reader"/>.
    /// </summary>
    internal static DirectMonotonicReader GetInstance(Meta meta, IRandomAccessInput data, bool merging, bool inOrder)
    {
        LongValues[] readers = new LongValues[meta.numBlocks];
        for (int i = 0; i < meta.numBlocks; ++i)
        {
            if (meta.bpvs[i] == 0)
            {
                readers[i] = LongValues.Zeroes;
            }
            else if (merging && i < meta.numBlocks - 1 && meta.blockShift >= DirectReader.MergeBufferShift)
            {
                readers[i] = DirectReader.GetMergeInstance(data, meta.bpvs[i], meta.offsets[i], 1L << meta.blockShift);
            }
            else if (inOrder)
            {
                readers[i] = new DirectBlock.Reader(data, meta.bpvs[i], meta.offsets[i]);
            }
            else
            {
                readers[i] = DirectReader.GetInstance(data, meta.bpvs[i], meta.offsets[i]);
            }
        }

        return new DirectMonotonicReader(meta.blockShift, readers, meta.mins, meta.avgs, meta.bpvs);
    }

    private readonly int blockShift;
    private readonly long blockMask;
    private readonly LongValues[] readers;
    private readonly long[] mins;
    private readonly float[] avgs;
    private readonly byte[] bpvs;
    private DirectMonotonicReader(int blockShift, LongValues[] readers, long[] mins, float[] avgs, byte[] bpvs)
    {
        this.blockShift = blockShift;
        this.blockMask = (1L << blockShift) - 1;
        this.readers = readers;
        this.mins = mins;
        this.avgs = avgs;
        this.bpvs = bpvs;
        if (readers.Length != mins.Length || readers.Length != avgs.Length || readers.Length != bpvs.Length)
        {
            throw new ArgumentException();
        }
    }

    public override long Get(long index)
    {
        int block = (int)(index >>> blockShift);
        long blockIndex = index & blockMask;
        long delta = readers[block][blockIndex];
        return mins[block] + (long)(avgs[block] * blockIndex) + delta;
    }

    /// <summary>
    /// Values that follow each other, as many as there is room for.
    /// </summary>
    internal void Get(long from, Span<long> values)
    {
        while (!values.IsEmpty)
        {
            int block = (int)(from >>> blockShift);
            long at = from & blockMask, min = mins[block];
            float avg = avgs[block];
            Span<long> some = values.Slice(0, (int)Math.Min(values.Length - 1, blockMask - at) + 1);
            int i = 0;
            // Eight products at once. As floats and integers of 32 bits they are the same as one by one, as long as they fit
            if (Vector256.IsHardwareAccelerated && at + some.Length <= 1 << 24 && avg * (at + some.Length) < 1 << 30)
            {
                Vector256<int> indexes = Vector256.Create((int)at) + Vector256<int>.Indices;
                Vector256<long> mins = Vector256.Create(min);
                for (; i <= some.Length - Vector256<int>.Count; i += Vector256<int>.Count)
                {
                    Vector256<int> products = Vector256.ConvertToInt32Native(Vector256.ConvertToSingle(indexes) * avg);
                    (Vector256.WidenLower(products) + mins).CopyTo(some.Slice(i));
                    (Vector256.WidenUpper(products) + mins).CopyTo(some.Slice(i + Vector256<long>.Count));
                    indexes += Vector256.Create(Vector256<int>.Count);
                }
            }

            for (; i < some.Length; i++)
            {
                some[i] = min + (long)(avg * (at + i));
            }

            if (bpvs[block] != 0)
            {
                Add(readers[block], at, some);
            }

            values = values.Slice(some.Length);
            from += some.Length;
        }
    }

    private static void Add(LongValues deltas, long from, Span<long> values)
    {
        for (int i = 0; i < values.Length;)
        {
            int first = (int)(from + i) & DirectBlock.Size - 1;
            ReadOnlySpan<long> block = deltas is DirectBlock.Reader reader ? reader.Block(from + i) : default;
            if (block.IsEmpty)
            {
                values[i] += deltas[from + i];
                i++;
                continue;
            }

            block = block.Slice(first, Math.Min(DirectBlock.Size - first, values.Length - i));
            for (int k = 0; k < block.Length; k++)
            {
                values[i + k] += block[k];
            }

            i += block.Length;
        }
    }

    /// <summary>
    /// Get lower/upper bounds for the value at a given index without hitting the direct reader.
    /// </summary>
    private (long, long) GetBounds(long index)
    {
        int block = checked((int)(index >>> blockShift));
        long blockIndex = index & blockMask;
        long lowerBound = mins[block] + (long)(avgs[block] * blockIndex);
        long upperBound = lowerBound + (1L << bpvs[block]) - 1;
        if (bpvs[block] == 64 || upperBound < lowerBound)
        {
            // overflow
            return
            (
                long.MinValue,
                long.MaxValue
            );
        }
        else
        {
            return
            (
                lowerBound,
                upperBound
            );
        }
    }

    /// <summary>
    /// Return the index of a key if it exists, or its insertion point otherwise like <c>Arrays.BinarySearch(long[], int, int, long)</c>.
    /// </summary>
    /// <remarks>See <c>Arrays.BinarySearch(long[], int, int, long)</c></remarks>
    public long BinarySearch(long fromIndex, long toIndex, long key)
    {
        if (fromIndex < 0 || fromIndex > toIndex)
        {
            throw new ArgumentException("fromIndex=" + fromIndex + ",toIndex=" + toIndex);
        }

        long lo = fromIndex;
        long hi = toIndex - 1;
        while (lo <= hi)
        {
            long mid = (lo + hi) >>> 1;
            // Try to run as many iterations of the binary search as possible without
            // hitting the direct readers, since they might hit a page fault.
            var (min, max) = GetBounds(mid);
            if (max < key)
            {
                lo = mid + 1;
            }
            else if (min > key)
            {
                hi = mid - 1;
            }
            else
            {
                long midVal = Get(mid);
                if (midVal < key)
                {
                    lo = mid + 1;
                }
                else if (midVal > key)
                {
                    hi = mid - 1;
                }
                else
                {
                    return mid;
                }
            }
        }

        return -1 - lo;
    }

    public new long this[long index]
    {
        get
        {
            return Get(index);
        }
    }
}
