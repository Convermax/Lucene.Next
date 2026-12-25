namespace Lucene.Util.Packed;

/// <summary>
/// <para>
/// Space optimized random access capable array of values with a fixed number of bits/value. Values
/// are packed contiguously.
/// </para>
/// <para>
/// The implementation strives to perform as fast as possible under the constraint of contiguous
/// bits, by avoiding expensive operations. This comes at the cost of code clarity.
/// </para>
/// <para>
/// Technical details: This implementation is a refinement of a non-branching version. The
/// non-branching get and set methods meant that 2 or 4 atomics in the underlying array were always
/// accessed, even for the cases where only 1 or 2 were needed. Even with caching, this had a
/// detrimental effect on performance. Related to this issue, the old implementation used lookup
/// tables for shifts and masks, which also proved to be a bit slower than calculating the shifts and
/// masks on the fly. See https://issues.apache.org/jira/browse/LUCENE-4062 for details.
/// </para>
/// </summary>
internal class Packed64 : PackedInts.MutableImpl
{
    // 32 = int, 64 = long
    internal static readonly int BLOCK_SIZE = 64;
    // The #bits representing BLOCK_SIZE
    internal static readonly int BLOCK_BITS = 6;
    // x % BLOCK_SIZE
    internal static readonly int MOD_MASK = BLOCK_SIZE - 1;
    /// <summary>
    /// Values are stores contiguously in the blocks array.
    /// </summary>
    private readonly long[] blocks;
    /// <summary>
    /// A right-aligned mask of width BitsPerValue used by <see cref="Get(int)"/>.
    /// </summary>
    private readonly long maskRight;
    /// <summary>
    /// Optimization: Saves one lookup in <see cref="Get(int)"/>.
    /// </summary>
    private readonly int bpvMinusBlockSize;
    /// <summary>
    /// Creates an array with the internal structures adjusted for the given limits and initialized to
    /// 0.
    /// </summary>
    /// <param name = "valueCount">the number of elements.</param>
    /// <param name = "bitsPerValue">the number of bits available for any given value.</param>
    public Packed64(int valueCount, int bitsPerValue) : base(valueCount, bitsPerValue)
    {
        PackedInts.Format format = PackedInts.Format.PACKED;
        int longCount = format.LongCount(PackedInts.VERSION_CURRENT, valueCount, bitsPerValue);
        this.blocks = new long[longCount];
        maskRight = ~0L << (BLOCK_SIZE - bitsPerValue) >>> (BLOCK_SIZE - bitsPerValue);
        bpvMinusBlockSize = bitsPerValue - BLOCK_SIZE;
    }

    /// <summary>
    /// </summary>
    /// <param name = "index">the position of the value.</param>
    /// <returns>the value at the given index.</returns>
    public override long Get(int index)
    {
        // The abstract index in a bit stream
        long majorBitPos = (long)index * bitsPerValue;
        // The index in the backing long-array
        int elementPos = (int)(majorBitPos >>> BLOCK_BITS);
        // The number of value-bits in the second long
        long endBits = (majorBitPos & MOD_MASK) + bpvMinusBlockSize;
        if (endBits <= 0)
        {
            // Single block
            return (blocks[elementPos] >>> -(int)endBits) & maskRight;
        }

        // Two blocks
        return ((blocks[elementPos] << (int)endBits) | (blocks[elementPos + 1] >>> (int)(BLOCK_SIZE - endBits))) & maskRight;
    }

    public override int Get(int index, long[] arr, int off, int len)
    {
        if (Asserts.Enabled && !(len > 0))
            throw new InvalidOperationException("len must be > 0 (got " + len + ")");
        if (Asserts.Enabled && !(index >= 0 && index < valueCount))
            throw new InvalidOperationException("index>=0&&index<valueCount");
        len = Math.Min(len, valueCount - index);
        if (Asserts.Enabled && !(off + len <= arr.Length))
            throw new InvalidOperationException("off+len<=arr.length");
        int originalIndex = index;
        PackedInts.IDecoder decoder = BulkOperation.Of(PackedInts.Format.PACKED, bitsPerValue);
        // go to the next block where the value does not span across two blocks
        int offsetInBlocks = index % decoder.LongValueCount();
        if (offsetInBlocks != 0)
        {
            for (int i = offsetInBlocks; i < decoder.LongValueCount() && len > 0; ++i)
            {
                arr[off++] = Get(index++);
                --len;
            }

            if (len == 0)
            {
                return index - originalIndex;
            }
        }

        // bulk get
        if (Asserts.Enabled && !(index % decoder.LongValueCount() == 0))
            throw new InvalidOperationException("index%decoder.LongValueCount()==0");
        int blockIndex = (int)(((long)index * bitsPerValue) >>> BLOCK_BITS);
        if (Asserts.Enabled && !((((long)index * bitsPerValue) & MOD_MASK) == 0))
            throw new InvalidOperationException("(((long)(index)*bitsPerValue)&MOD_MASK)==0");
        int iterations = len / decoder.LongValueCount();
        decoder.Decode(blocks, blockIndex, arr, off, iterations);
        int gotValues = iterations * decoder.LongValueCount();
        index += gotValues;
        len -= gotValues;
        if (Asserts.Enabled && !(len >= 0))
            throw new InvalidOperationException("len>=0");
        if (index > originalIndex)
        {
            // stay at the block boundary
            return index - originalIndex;
        }
        else
        {
            // no progress so far => already at a block boundary but no full block to get
            if (Asserts.Enabled && !(index == originalIndex))
                throw new InvalidOperationException("index==originalIndex");
            return base.Get(index, arr, off, len);
        }
    }

    public override void Set(int index, long value)
    {
        // The abstract index in a contiguous bit stream
        long majorBitPos = (long)index * bitsPerValue;
        // The index in the backing long-array
        // / BLOCK_SIZE
        int elementPos = (int)(majorBitPos >>> BLOCK_BITS);
        // The number of value-bits in the second long
        long endBits = (majorBitPos & MOD_MASK) + bpvMinusBlockSize;
        if (endBits <= 0)
        {
            // Single block
            blocks[elementPos] = blocks[elementPos] & ~(maskRight << -(int)endBits) | (value << -(int)endBits);
            return;
        }

        // Two blocks
        blocks[elementPos] = blocks[elementPos] & ~(maskRight >>> (int)endBits) | (value >>> (int)endBits);
        blocks[elementPos + 1] = blocks[elementPos + 1] & (~0L >>> (int)endBits) | (value << (int)(BLOCK_SIZE - endBits));
    }

    public override int Set(int index, long[] arr, int off, int len)
    {
        if (Asserts.Enabled && !(len > 0))
            throw new InvalidOperationException("len must be > 0 (got " + len + ")");
        if (Asserts.Enabled && !(index >= 0 && index < valueCount))
            throw new InvalidOperationException("index>=0&&index<valueCount");
        len = Math.Min(len, valueCount - index);
        if (Asserts.Enabled && !(off + len <= arr.Length))
            throw new InvalidOperationException("off+len<=arr.length");
        int originalIndex = index;
        PackedInts.IEncoder encoder = BulkOperation.Of(PackedInts.Format.PACKED, bitsPerValue);
        // go to the next block where the value does not span across two blocks
        int offsetInBlocks = index % encoder.LongValueCount();
        if (offsetInBlocks != 0)
        {
            for (int i = offsetInBlocks; i < encoder.LongValueCount() && len > 0; ++i)
            {
                Set(index++, arr[off++]);
                --len;
            }

            if (len == 0)
            {
                return index - originalIndex;
            }
        }

        // bulk set
        if (Asserts.Enabled && !(index % encoder.LongValueCount() == 0))
            throw new InvalidOperationException("index%encoder.LongValueCount()==0");
        int blockIndex = (int)(((long)index * bitsPerValue) >>> BLOCK_BITS);
        if (Asserts.Enabled && !((((long)index * bitsPerValue) & MOD_MASK) == 0))
            throw new InvalidOperationException("(((long)(index)*bitsPerValue)&MOD_MASK)==0");
        int iterations = len / encoder.LongValueCount();
        encoder.Encode(arr, off, blocks, blockIndex, iterations);
        int setValues = iterations * encoder.LongValueCount();
        index += setValues;
        len -= setValues;
        if (Asserts.Enabled && !(len >= 0))
            throw new InvalidOperationException("len>=0");
        if (index > originalIndex)
        {
            // stay at the block boundary
            return index - originalIndex;
        }
        else
        {
            // no progress so far => already at a block boundary but no full block to get
            if (Asserts.Enabled && !(index == originalIndex))
                throw new InvalidOperationException("index==originalIndex");
            return base.Set(index, arr, off, len);
        }
    }

    public override string ToString()
    {
        return "Packed64(bitsPerValue=" + bitsPerValue + ",size=" + Size() + ",blocks=" + blocks.Length + ")";
    }

    public override long RamBytesUsed()
    {
        return RamUsageEstimator.AlignObjectSize(RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + 3 * sizeof(int) + sizeof(long) + RamUsageEstimator.NUM_BYTES_OBJECT_REF) + RamUsageEstimator.SizeOf(blocks);
    }

    public override void Fill(int fromIndex, int toIndex, long val)
    {
        if (Asserts.Enabled && !(PackedInts.UnsignedBitsRequired(val) <= GetBitsPerValue()))
            throw new InvalidOperationException("PackedInts.UnsignedBitsRequired(val)<=GetBitsPerValue()");
        if (Asserts.Enabled && !(fromIndex <= toIndex))
            throw new InvalidOperationException("fromIndex<=toIndex");
        // minimum number of values that use an exact number of full blocks
        int nAlignedValues = 64 / Gcd(64, bitsPerValue);
        int span = toIndex - fromIndex;
        if (span <= 3 * nAlignedValues)
        {
            // there needs be at least 2 * nAlignedValues aligned values for the
            // block approach to be worth trying
            base.Fill(fromIndex, toIndex, val);
            return;
        }

        // fill the first values naively until the next block start
        int fromIndexModNAlignedValues = fromIndex % nAlignedValues;
        if (fromIndexModNAlignedValues != 0)
        {
            for (int i = fromIndexModNAlignedValues; i < nAlignedValues; ++i)
            {
                Set(fromIndex++, val);
            }
        }

        if (Asserts.Enabled && !(fromIndex % nAlignedValues == 0))
            throw new InvalidOperationException("fromIndex%nAlignedValues==0");
        // compute the long[] blocks for nAlignedValues consecutive values and
        // use them to set as many values as possible without applying any mask
        // or shift
        int nAlignedBlocks = (nAlignedValues * bitsPerValue) >> 6;
        long[] nAlignedValuesBlocks;
        {
            Packed64 values = new Packed64(nAlignedValues, bitsPerValue);
            for (int i = 0; i < nAlignedValues; ++i)
            {
                values[i] = val;
            }

            nAlignedValuesBlocks = values.blocks;
            if (Asserts.Enabled && !(nAlignedBlocks <= nAlignedValuesBlocks.Length))
                throw new InvalidOperationException("nAlignedBlocks<=nAlignedValuesBlocks.length");
        }

        int startBlock = (int)(((long)fromIndex * bitsPerValue) >>> 6);
        int endBlock = (int)(((long)toIndex * bitsPerValue) >>> 6);
        for (int block = startBlock; block < endBlock; ++block)
        {
            long blockValue = nAlignedValuesBlocks[block % nAlignedBlocks];
            blocks[block] = blockValue;
        }

        // fill the gap
        for (int i = (int)(((long)endBlock << 6) / bitsPerValue); i < toIndex; ++i)
        {
            Set(i, val);
        }
    }

    private static int Gcd(int a, int b)
    {
        if (a < b)
        {
            return Gcd(b, a);
        }
        else if (b == 0)
        {
            return a;
        }
        else
        {
            return Gcd(b, a % b);
        }
    }

    public override void Clear()
    {
        Arrays.Fill(blocks, 0L);
    }

    public new long this[int index]
    {
        get
        {
            return Get(index);
        }

        set
        {
            Set(index, value);
        }
    }
}
