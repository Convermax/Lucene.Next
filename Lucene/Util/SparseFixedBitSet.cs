using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// A bit set that only stores longs that have at least one bit which is set. The way it works is
/// that the space of bits is divided into blocks of 4096 bits, which is 64 longs. Then for each
/// block, we have:
///
/// <list type="bullet">
/// <item><description>a long[] which stores the non-zero longs for that block</description></item>
/// <item><description>a long so that bit <c>i</c> being set means that the <c>i-th</c> long of the
///       block is non-null, and its offset in the array of longs is the number of one bits on the
///       right of the <c>i-th</c> bit.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class SparseFixedBitSet : BitSet, IBits
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(SparseFixedBitSet));
    private static readonly long SINGLE_ELEMENT_ARRAY_BYTES_USED = RamUsageEstimator.SizeOf(new long[1]);
    private static readonly int MASK_4096 = (1 << 12) - 1;
    internal static int BlockCount(int length)
    {
        int blockCount = length >>> 12;
        if ((blockCount << 12) < length)
        {
            ++blockCount;
        }

        if (Asserts.Enabled && !(((long)blockCount << 12) >= length))
            throw new InvalidOperationException("((long)(blockCount)<<12)>=length");
        return blockCount;
    }

    internal readonly long[] indices;
    internal readonly long[][] bits;
    internal readonly int length;
    internal int nonZeroLongCount;
    internal long ramBytesUsed;
    /// <summary>
    /// Create a <see cref="SparseFixedBitSet"/> that can contain bits between <c>0</c> included and
    /// <c>length</c> excluded.
    /// </summary>
    public SparseFixedBitSet(int length)
    {
        if (length < 1)
        {
            throw new ArgumentException("length needs to be >= 1");
        }

        this.length = length;
        int blockCount = BlockCount(length);
        indices = new long[blockCount];
        bits = new long[blockCount][];
        ramBytesUsed = BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(indices) + RamUsageEstimator.ShallowSizeOf(bits);
    }

    public override void Clear()
    {
        Arrays.Fill(bits, null);
        Arrays.Fill(indices, 0L);
        nonZeroLongCount = 0;
        ramBytesUsed = BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(indices) + RamUsageEstimator.ShallowSizeOf(bits);
    }

    public override int Length()
    {
        return length;
    }

    private bool Consistent(int index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < length))
            throw new InvalidOperationException("index=" + index + ",length=" + length);
        return true;
    }

    public override int Cardinality()
    {
        int cardinality = 0;
        foreach (long[] bitArray in bits)
        {
            if (bitArray != null)
            {
                foreach (long bits in bitArray)
                {
                    cardinality += LongUtils.BitCount(bits);
                }
            }
        }

        return cardinality;
    }

    public override int ApproximateCardinality()
    {
        // we are assuming that bits are uniformly set and use the linear counting
        // algorithm to estimate the number of bits that are set based on the number
        // of longs that are different from zero
        // total number of longs in the space
        int totalLongs = (length + 63) >>> 6;
        if (Asserts.Enabled && !(totalLongs >= nonZeroLongCount))
            throw new InvalidOperationException("totalLongs>=nonZeroLongCount");
        // number of longs that are zeros
        int zeroLongs = totalLongs - nonZeroLongCount;
        // No need to guard against division by zero, it will return +Infinity and things will work as
        // expected
        long estimate = (long)MathUtils.Round(totalLongs * Math.Log((double)totalLongs / zeroLongs));
        return (int)Math.Min(length, estimate);
    }

    public override bool Get(int i)
    {
        if (Asserts.Enabled && !Consistent(i))
            throw new InvalidOperationException("Consistent(i)");
        int i4096 = i >>> 12;
        long index = indices[i4096];
        int i64 = i >>> 6;
        long i64bit = 1L << i64;
        // first check the index, if the i64-th bit is not set, then i is not set
        // note: this relies on the fact that shifts are mod 64 in java
        if ((index & i64bit) == 0)
        {
            return false;
        }

        // if it is set, then we count the number of bits that are set on the right
        // of i64, and that gives us the index of the long that stores the bits we
        // are interested in
        long bits = this.bits[i4096][LongUtils.BitCount(index & (i64bit - 1))];
        return (bits & (1L << i)) != 0;
    }

    public override bool GetAndSet(int i)
    {
        if (Asserts.Enabled && !Consistent(i))
            throw new InvalidOperationException("Consistent(i)");
        int i4096 = i >>> 12;
        long index = indices[i4096];
        int i64 = i >>> 6;
        long i64bit = 1L << i64;
        if ((index & i64bit) != 0)
        {
            // in that case the sub 64-bits block we are interested in already exists,
            // we just need to set a bit in an existing long: the number of ones on
            // the right of i64 gives us the index of the long we need to update
            int location = LongUtils.BitCount(index & (i64bit - 1));
            // shifts are mod 64 in java
            long bit = 1L << i;
            bool v = (bits[i4096][location] & bit) != 0;
            bits[i4096][location] |= bit;
            return v;
        }
        else if (index == 0)
        {
            // if the index is 0, it means that we just found a block of 4096 bits
            // that has no bit that is set yet. So let's initialize a new block:
            InsertBlock(i4096, i64bit, i);
            return false;
        }
        else
        {
            // in that case we found a block of 4096 bits that has some values, but
            // the sub-block of 64 bits that we are interested in has no value yet,
            // so we need to insert a new long
            InsertLong(i4096, i64bit, i, index);
            return false;
        }
    }

    private static int Oversize(int s)
    {
        int newSize = s + (s >>> 1);
        if (newSize > 50)
        {
            newSize = 64;
        }

        return newSize;
    }

    /// <summary>
    /// Set the bit at index <c>i</c>.
    /// </summary>
    public override void Set(int i)
    {
        if (Asserts.Enabled && !Consistent(i))
            throw new InvalidOperationException("Consistent(i)");
        int i4096 = i >>> 12;
        long index = indices[i4096];
        int i64 = i >>> 6;
        long i64bit = 1L << i64;
        if ((index & i64bit) != 0)
        {
            // in that case the sub 64-bits block we are interested in already exists,
            // we just need to set a bit in an existing long: the number of ones on
            // the right of i64 gives us the index of the long we need to update
            // shifts are mod 64 in java
            bits[i4096][LongUtils.BitCount(index & (i64bit - 1))] |= 1L << i;
        }
        else if (index == 0)
        {
            // if the index is 0, it means that we just found a block of 4096 bits
            // that has no bit that is set yet. So let's initialize a new block:
            InsertBlock(i4096, i64bit, i);
        }
        else
        {
            // in that case we found a block of 4096 bits that has some values, but
            // the sub-block of 64 bits that we are interested in has no value yet,
            // so we need to insert a new long
            InsertLong(i4096, i64bit, i, index);
        }
    }

    private void InsertBlock(int i4096, long i64bit, int i)
    {
        indices[i4096] = i64bit;
        if (Asserts.Enabled && !(bits[i4096] == null))
            throw new InvalidOperationException("bits[i4096]==null");
        // shifts are mod 64 in java
        bits[i4096] = new long[]
        {
            1L << i
        };
        ++nonZeroLongCount;
        ramBytesUsed += SINGLE_ELEMENT_ARRAY_BYTES_USED;
    }

    private void InsertLong(int i4096, long i64bit, int i, long index)
    {
        InsertLongValue(i4096, i64bit, 1L << i, index);
    }

    private void InsertLongValue(int i4096, long i64bit, long value, long index)
    {
        indices[i4096] |= i64bit;
        // we count the number of bits that are set on the right of i64
        // this gives us the index at which to perform the insertion
        int o = LongUtils.BitCount(index & (i64bit - 1));
        long[] bitArray = bits[i4096];
        if (bitArray[bitArray.Length - 1] == 0)
        {
            // since we only store non-zero longs, if the last value is 0, it means
            // that we already have extra space, make use of it
            Array.Copy(bitArray, o, bitArray, o + 1, bitArray.Length - o - 1);
            bitArray[o] = value;
        }
        else
        {
            // we don't have extra space so we need to resize to insert the new long
            int newSize = Oversize(bitArray.Length + 1);
            long[] newBitArray = new long[newSize];
            Array.Copy(bitArray, 0, newBitArray, 0, o);
            newBitArray[o] = value;
            Array.Copy(bitArray, o, newBitArray, o + 1, bitArray.Length - o);
            bits[i4096] = newBitArray;
            // we may slightly overestimate size here, but keep it cheap
            ramBytesUsed += (newBitArray.Length - bitArray.Length) << 3;
        }

        ++nonZeroLongCount;
    }

    /// <summary>
    /// Sets a range of bits
    /// </summary>
    /// <param name = "startIndex">lower index</param>
    /// <param name = "endIndex">one-past the last bit to set</param>
    public virtual void Set(int startIndex, int endIndex)
    {
        if (Asserts.Enabled && !(startIndex >= 0 && startIndex < length))
            throw new InvalidOperationException("startIndex=" + startIndex + ", length=" + length);
        if (Asserts.Enabled && !(endIndex >= 0 && endIndex <= length))
            throw new InvalidOperationException("endIndex=" + endIndex + ", length=" + length);
        if (endIndex <= startIndex)
        {
            return;
        }

        int firstBlock = startIndex >>> 12;
        int lastBlock = (endIndex - 1) >>> 12;
        if (firstBlock == lastBlock)
        {
            SetWithinBlock(firstBlock, startIndex & MASK_4096, (endIndex - 1) & MASK_4096);
        }
        else
        {
            SetWithinBlock(firstBlock, startIndex & MASK_4096, MASK_4096);
            for (int i = firstBlock + 1; i < lastBlock; ++i)
            {
                SetWithinBlock(i, 0, MASK_4096);
            }

            SetWithinBlock(lastBlock, 0, (endIndex - 1) & MASK_4096);
        }
    }

    /// <summary>
    /// Clear the bit at index <c>i</c>.
    /// </summary>
    public override void Clear(int i)
    {
        if (Asserts.Enabled && !Consistent(i))
            throw new InvalidOperationException("Consistent(i)");
        int i4096 = i >>> 12;
        int i64 = i >>> 6;
        And(i4096, i64, ~(1L << i));
    }

    private void And(int i4096, int i64, long mask)
    {
        long index = indices[i4096];
        if ((index & (1L << i64)) != 0)
        {
            // offset of the long bits we are interested in in the array
            int o = LongUtils.BitCount(index & ((1L << i64) - 1));
            long bits = this.bits[i4096][o] & mask;
            if (bits == 0)
            {
                RemoveLong(i4096, i64, index, o);
            }
            else
            {
                this.bits[i4096][o] = bits;
            }
        }
    }

    private void OrLong(int i4096, int i64, long newBits)
    {
        if (newBits == 0)
        {
            return;
        }

        long index = indices[i4096];
        long i64bit = 1L << i64;
        if ((index & i64bit) != 0)
        {
            int o = LongUtils.BitCount(index & (i64bit - 1));
            this.bits[i4096][o] |= newBits;
        }
        else if (index == 0)
        {
            indices[i4096] = i64bit;
            if (Asserts.Enabled && !(bits[i4096] == null))
                throw new InvalidOperationException("bits[i4096]==null");
            bits[i4096] = new long[]
            {
                newBits
            };
            ++nonZeroLongCount;
            ramBytesUsed += SINGLE_ELEMENT_ARRAY_BYTES_USED;
        }
        else
        {
            InsertLongValue(i4096, i64bit, newBits, index);
        }
    }

    private void RemoveLong(int i4096, int i64, long index, int o)
    {
        index &= ~(1L << i64);
        indices[i4096] = index;
        if (index == 0)
        {
            // release memory, there is nothing in this block anymore
            this.bits[i4096] = null;
        }
        else
        {
            int length = LongUtils.BitCount(index);
            long[] bitArray = bits[i4096];
            Array.Copy(bitArray, o + 1, bitArray, o, length - o);
            bitArray[length] = 0L;
        }

        nonZeroLongCount -= 1;
    }

    public override void Clear(int from, int to)
    {
        if (Asserts.Enabled && !(from >= 0))
            throw new InvalidOperationException("from>=0");
        if (Asserts.Enabled && !(to <= length))
            throw new InvalidOperationException("to<=length");
        if (from >= to)
        {
            return;
        }

        int firstBlock = from >>> 12;
        int lastBlock = (to - 1) >>> 12;
        if (firstBlock == lastBlock)
        {
            ClearWithinBlock(firstBlock, from & MASK_4096, (to - 1) & MASK_4096);
        }
        else
        {
            ClearWithinBlock(firstBlock, from & MASK_4096, MASK_4096);
            for (int i = firstBlock + 1; i < lastBlock; ++i)
            {
                nonZeroLongCount -= LongUtils.BitCount(indices[i]);
                indices[i] = 0;
                bits[i] = null;
            }

            ClearWithinBlock(lastBlock, 0, (to - 1) & MASK_4096);
        }
    }

    // create a long that has bits set to one between from and to
    private static long Mask(int from, int to)
    {
        return ((1L << (to - from) << 1) - 1) << from;
    }

    private void ClearWithinBlock(int i4096, int from, int to)
    {
        int firstLong = from >>> 6;
        int lastLong = to >>> 6;
        if (firstLong == lastLong)
        {
            And(i4096, firstLong, ~Mask(from, to));
        }
        else
        {
            if (Asserts.Enabled && !(firstLong < lastLong))
                throw new InvalidOperationException("firstLong<lastLong");
            And(i4096, lastLong, ~Mask(0, to));
            for (int i = lastLong - 1; i >= firstLong + 1; --i)
            {
                And(i4096, i, 0L);
            }

            And(i4096, firstLong, ~Mask(from, 63));
        }
    }

    private void SetWithinBlock(int i4096, int from, int to)
    {
        int firstLong = from >>> 6;
        int lastLong = to >>> 6;
        if (firstLong == lastLong)
        {
            OrLong(i4096, firstLong, Mask(from, to));
        }
        else
        {
            if (Asserts.Enabled && !(firstLong < lastLong))
                throw new InvalidOperationException("firstLong<lastLong");
            OrLong(i4096, lastLong, Mask(0, to));
            for (int i = firstLong + 1; i <= lastLong - 1; ++i)
            {
                OrLong(i4096, i, -1L);
            }

            OrLong(i4096, firstLong, Mask(from, 63));
        }
    }

    /// <summary>
    /// Return the first document that occurs on or after the provided block index.
    /// </summary>
    private int FirstDoc(int i4096, int i4096upper)
    {
        if (Asserts.Enabled && !(i4096upper <= indices.Length))
            throw new InvalidOperationException("i4096upper=" + i4096 + ", indices.length=" + indices.Length);
        long index = 0;
        while (i4096 < i4096upper)
        {
            index = indices[i4096];
            if (index != 0)
            {
                int i64 = LongUtils.NumberOfTrailingZeros(index);
                return (i4096 << 12) | (i64 << 6) | LongUtils.NumberOfTrailingZeros(bits[i4096][0]);
            }

            i4096 += 1;
        }

        return DocIdSetIterator.NO_MORE_DOCS;
    }

    public override int NextSetBit(int i)
    {
        // Override with a version that skips the bound check on the result since we know it will not
        // go OOB:
        return NextSetBitInRange(i, length);
    }

    public override int NextSetBit(int start, int upperBound)
    {
        int res = NextSetBitInRange(start, upperBound);
        return res < upperBound ? res : DocIdSetIterator.NO_MORE_DOCS;
    }

    public override int NextClearBit(int index)
    {
        int res = NextClearBitInRange(index, length);
        return res < length ? res : DocIdSetIterator.NO_MORE_DOCS;
    }

    public override int NextClearBit(int start, int upperBound)
    {
        int res = NextClearBitInRange(start, upperBound);
        return res < upperBound ? res : DocIdSetIterator.NO_MORE_DOCS;
    }

    /// <summary>
    /// First unset bit in <c>[fromGlobal, upperBound)</c> within block <c>i4096</c>, or <c>DocIdSetIterator.NO_MORE_DOCS</c> if none.
    /// </summary>
    private int FirstClearInBlock(int i4096, int fromGlobal, int upperBound)
    {
        int blockBase = i4096 << 12;
        int blockEnd = Math.Min(blockBase + 4096, length);
        int from = Math.Max(fromGlobal, blockBase);
        int blockCap = Math.Min(upperBound, blockEnd);
        if (from >= blockCap)
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }

        if (indices[i4096] == 0)
        {
            return from;
        }

        long index = indices[i4096];
        long[] bitArray = bits[i4096];
        int pos = from;
        while (pos < blockCap)
        {
            int i64 = pos >>> 6;
            long i64bit = 1L << i64;
            int wStart = i64 << 6;
            if (wStart >= blockEnd)
            {
                break;
            }

            if ((index & i64bit) == 0)
            {
                if (pos < blockCap)
                {
                    return pos;
                }

                pos = wStart + 64;
                continue;
            }

            int o = LongUtils.BitCount(index & (i64bit - 1));
            long wordBits = bitArray[o];
            int sub = pos - wStart;
            long tail = wordBits >>> sub;
            int span = 64 - sub;
            long spanMask = (sub == 0) ? -1L : ((1L << span) - 1);
            long inv = (~tail) & spanMask;
            if (inv != 0)
            {
                int cand = pos + LongUtils.NumberOfTrailingZeros(inv);
                if (cand < blockCap)
                {
                    return cand;
                }
            }

            pos = wStart + 64;
        }

        return DocIdSetIterator.NO_MORE_DOCS;
    }

    /// <summary>
    /// Returns the next unset bit in <c>[start, upperBound)</c>, or <c>DocIdSetIterator.NO_MORE_DOCS</c> if there is none.
    /// </summary>
    private int NextClearBitInRange(int start, int upperBound)
    {
        if (Asserts.Enabled && !(start < length))
            throw new InvalidOperationException("start<length");
        if (Asserts.Enabled && !(upperBound > start && upperBound <= length))
            throw new InvalidOperationException("upperBound=" + upperBound + ", start=" + start + ", length=" + length);
        int i4096 = start >>> 12;
        int i4096Upper = upperBound == length ? indices.Length : BlockCount(upperBound);
        int from = start;
        while (i4096 < i4096Upper)
        {
            int res = FirstClearInBlock(i4096, from, upperBound);
            if (res != DocIdSetIterator.NO_MORE_DOCS)
            {
                return res;
            }

            i4096++;
            from = i4096 << 12;
        }

        return DocIdSetIterator.NO_MORE_DOCS;
    }

    /// <summary>
    /// Returns the next set bit in the specified range, but treats `upperBound` as a best-effort hint
    /// rather than a hard requirement. Note that this may return a result that is >= upperBound in
    /// some cases, so callers must add their own check if `upperBound` is a hard requirement.
    /// </summary>
    private int NextSetBitInRange(int start, int upperBound)
    {
        if (Asserts.Enabled && !(start < length))
            throw new InvalidOperationException("start<length");
        if (Asserts.Enabled && !(upperBound > start && upperBound <= length))
            throw new InvalidOperationException("upperBound=" + upperBound + ", start=" + start + ", length=" + length);
        int i4096 = start >>> 12;
        long index = indices[i4096];
        long[] bitArray = this.bits[i4096];
        int i64 = start >>> 6;
        long i64bit = 1L << i64;
        int o = LongUtils.BitCount(index & (i64bit - 1));
        if ((index & i64bit) != 0)
        {
            // There is at least one bit that is set in the current long, check if
            // one of them is after i
            // shifts are mod 64
            long sbits = bitArray[o] >>> start;
            if (sbits != 0)
            {
                return start + LongUtils.NumberOfTrailingZeros(sbits);
            }

            o += 1;
        }

        long indexBits = index >>> i64 >>> 1;
        if (indexBits == 0)
        {
            // no more bits are set in the current block of 4096 bits, go to the next one
            int i4096upper = upperBound == length ? indices.Length : BlockCount(upperBound);
            return FirstDoc(i4096 + 1, i4096upper);
        }

        // there are still set bits
        i64 += 1 + LongUtils.NumberOfTrailingZeros(indexBits);
        long bits = bitArray[o];
        return (i64 << 6) | LongUtils.NumberOfTrailingZeros(bits);
    }

    /// <summary>
    /// Return the last document that occurs on or before the provided block index.
    /// </summary>
    private int LastDoc(int i4096)
    {
        long index;
        while (i4096 >= 0)
        {
            index = indices[i4096];
            if (index != 0)
            {
                int i64 = 63 - LongUtils.NumberOfLeadingZeros(index);
                long bits = this.bits[i4096][LongUtils.BitCount(index) - 1];
                return (i4096 << 12) | (i64 << 6) | (63 - LongUtils.NumberOfLeadingZeros(bits));
            }

            i4096 -= 1;
        }

        return -1;
    }

    public override int PrevSetBit(int i)
    {
        if (Asserts.Enabled && !(i >= 0))
            throw new InvalidOperationException("i>=0");
        int i4096 = i >>> 12;
        long index = indices[i4096];
        long[] bitArray = this.bits[i4096];
        int i64 = i >>> 6;
        long indexBits = index & ((1L << i64) - 1);
        int o = LongUtils.BitCount(indexBits);
        if ((index & (1L << i64)) != 0)
        {
            // There is at least one bit that is set in the same long, check if there
            // is one bit that is set that is lower than i
            long sbits = bitArray[o] & ((1L << i << 1) - 1);
            if (sbits != 0)
            {
                return (i64 << 6) | (63 - LongUtils.NumberOfLeadingZeros(sbits));
            }
        }

        if (indexBits == 0)
        {
            // no more bits are set in this block, go find the last bit in the
            // previous block
            return LastDoc(i4096 - 1);
        }

        // go to the previous long
        i64 = 63 - LongUtils.NumberOfLeadingZeros(indexBits);
        long bits = bitArray[o - 1];
        return (i4096 << 12) | (i64 << 6) | (63 - LongUtils.NumberOfLeadingZeros(bits));
    }

    /// <summary>
    /// Return the long bits at the given <c>i64</c> index.
    /// </summary>
    private long LongBits(long index, long[] bits, int i64)
    {
        if ((index & (1L << i64)) == 0)
        {
            return 0L;
        }
        else
        {
            return bits[LongUtils.BitCount(index & ((1L << i64) - 1))];
        }
    }

    private void Or(int i4096, long index, long[] bits, int nonZeroLongCount)
    {
        if (Asserts.Enabled && !(LongUtils.BitCount(index) == nonZeroLongCount))
            throw new InvalidOperationException("Long.BitCount(index)==nonZeroLongCount");
        long currentIndex = indices[i4096];
        if (currentIndex == 0)
        {
            // fast path: if we currently have nothing in the block, just copy the data
            // this especially happens all the time if you call OR on an empty set
            indices[i4096] = index;
            long[] cnewBits = ArrayUtil.CopyOfSubArray(bits, 0, nonZeroLongCount);
            this.bits[i4096] = cnewBits;
            // we may slightly overestimate size here, but keep it cheap
            this.ramBytesUsed += SINGLE_ELEMENT_ARRAY_BYTES_USED + ((long)cnewBits.Length - 1L << 3);
            this.nonZeroLongCount += nonZeroLongCount;
            return;
        }

        long[] currentBits = this.bits[i4096];
        long[] newBits;
        long newIndex = currentIndex | index;
        int requiredCapacity = LongUtils.BitCount(newIndex);
        if (currentBits.Length >= requiredCapacity)
        {
            newBits = currentBits;
        }
        else
        {
            newBits = new long[Oversize(requiredCapacity)];
            // we may slightly overestimate size here, but keep it cheap
            this.ramBytesUsed += (long)(newBits.Length - currentBits.Length) << 3;
        }

        // we iterate backwards in order to not override data we might need on the next iteration if the
        // array is reused
        for (int i = LongUtils.NumberOfLeadingZeros(newIndex), newO = LongUtils.BitCount(newIndex) - 1; i < 64; i += 1 + LongUtils.NumberOfLeadingZeros(newIndex << (i + 1)), newO -= 1)
        {
            // bitIndex is the index of a bit which is set in newIndex and newO is the number of 1 bits on
            // its right
            int bitIndex = 63 - i;
            if (Asserts.Enabled && !(newO == LongUtils.BitCount(newIndex & ((1L << bitIndex) - 1))))
                throw new InvalidOperationException("newO==Long.BitCount(newIndex&((1L<<bitIndex)-1))");
            newBits[newO] = LongBits(currentIndex, currentBits, bitIndex) | LongBits(index, bits, bitIndex);
        }

        indices[i4096] = newIndex;
        this.bits[i4096] = newBits;
        this.nonZeroLongCount += nonZeroLongCount - LongUtils.BitCount(currentIndex & index);
    }

    private void Or(SparseFixedBitSet other)
    {
        for (int i = 0; i < other.indices.Length; ++i)
        {
            long index = other.indices[i];
            if (index != 0)
            {
                Or(i, index, other.bits[i], LongUtils.BitCount(index));
            }
        }
    }

    /// <summary>
    /// <see cref="Or(DocIdSetIterator)"/> impl that works best when <c>it</c> is dense
    /// </summary>
    private void OrDense(DocIdSetIterator it)
    {
        CheckUnpositioned(it);
        // The goal here is to try to take advantage of the ordering of documents
        // to build the data-structure more efficiently
        // NOTE: this heavily relies on the fact that shifts are mod 64
        int firstDoc = it.NextDoc();
        if (firstDoc == DocIdSetIterator.NO_MORE_DOCS)
        {
            return;
        }

        int i4096 = firstDoc >>> 12;
        int i64 = firstDoc >>> 6;
        long index = 1L << i64;
        long currentLong = 1L << firstDoc;
        // we store at most 64 longs per block so preallocate in order never to have to resize
        long[] longs = new long[64];
        int numLongs = 0;
        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.NextDoc())
        {
            int doc64 = doc >>> 6;
            if (doc64 == i64)
            {
                // still in the same long, just set the bit
                currentLong |= 1L << doc;
            }
            else
            {
                longs[numLongs++] = currentLong;
                int doc4096 = doc >>> 12;
                if (doc4096 == i4096)
                {
                    index |= 1L << doc64;
                }
                else
                {
                    // we are on a new block, flush what we buffered
                    Or(i4096, index, longs, numLongs);
                    // and reset state for the new block
                    i4096 = doc4096;
                    index = 1L << doc64;
                    numLongs = 0;
                }

                // we are on a new long, reset state
                i64 = doc64;
                currentLong = 1L << doc;
            }
        }

        // flush
        longs[numLongs++] = currentLong;
        Or(i4096, index, longs, numLongs);
    }

    public override void Or(DocIdSetIterator it)
    {
        {
            // specialize union with another SparseFixedBitSet
            SparseFixedBitSet other = BitSetIterator.GetSparseFixedBitSetOrNull(it);
            if (other != null)
            {
                CheckUnpositioned(it);
                Or(other);
                return;
            }
        }

        if (it.Cost() < indices.Length)
        {
            // the default impl is good for sparse iterators
            base.Or(it);
        }
        else
        {
            OrDense(it);
        }
    }

    /// <summary>
    /// <para>
    /// Clears bits of <c>dest</c> wherever <c>source</c> has a set bit, for <c>length</c> aligned
    /// indices starting at <c>sourceFrom</c> in <c>source</c> and <c>destFrom</c> in <c>dest</c>:
    /// for each <c>j</c> in <c>[0, length)</c>, <c>dest.clear(destFrom + j)</c> is performed when
    /// <c>source.get(sourceFrom + j)</c> is set; other bits of <c>dest</c> are unchanged. Only
    /// <c>dest</c> is modified.
    /// </para>
    /// <para>
    /// Only non-zero longs of <c>source</c> overlapping the range are visited, so cost is bounded
    /// by <c>length / 64</c> and does not depend on how many bits of <c>dest</c> are set. This is
    /// the AND-NOT counterpart of <see cref="FixedBitSet.AndRange"/>.
    /// </para>
    /// </summary>
    /// <exception cref="IndexOutOfRangeException">if <c>sourceFrom + length</c> exceeds <c>source.length()</c> or <c>destFrom + length</c> exceeds <c>dest.length()</c></exception>
    public static void AndNotRange(SparseFixedBitSet source, int sourceFrom, FixedBitSet dest, int destFrom, int length)
    {
        if (Asserts.Enabled && !(length >= 0))
            throw new InvalidOperationException(JavaText.Format(length));
        Objects.CheckFromIndexSize(sourceFrom, length, source.Length());
        Objects.CheckFromIndexSize(destFrom, length, dest.Length());

        if (length == 0)
        {
            return;
        }

        long[] destBits = dest.GetBits();
        int sourceTo = sourceFrom + length;
        int firstLong = sourceFrom >>> 6;
        int lastLong = (sourceTo - 1) >>> 6;
        int firstBlock = sourceFrom >>> 12;
        int lastBlock = (sourceTo - 1) >>> 12;
        // The long of source that holds bit i64<<6 maps to the bits of dest that start at
        // (i64<<6) + delta, that is to dest longs i64 + (delta >> 6) and the one after it, with the
        // bits shifted left by delta modulo 64.
        int delta = destFrom - sourceFrom;
        int destLongDelta = delta >> 6;
        int shift = delta & 0x3F;

        for (int i4096 = firstBlock; i4096 <= lastBlock; ++i4096)
        {
            long index = source.indices[i4096];
            if (index == 0)
            {
                continue;
            }

            long[] bitArray = source.bits[i4096];
            // Restrict the index to the longs of this block that overlap with [sourceFrom, sourceTo).
            long inRange = index;
            if (i4096 == firstBlock)
            {
                inRange &= -1L << firstLong; // shifts are mod 64
            }

            if (i4096 == lastBlock)
            {
                inRange &= -1L >>> -(lastLong + 1); // shifts are mod 64
            }

            for (long remaining = inRange; remaining != 0; remaining &= remaining - 1)
            {
                int i = Long.NumberOfTrailingZeros(remaining);
                int i64 = (i4096 << 6) | i;
                long word = bitArray[Long.BitCount(index & ((1L << i) - 1))];
                if (i64 == firstLong)
                {
                    word &= -1L << sourceFrom; // shifts are mod 64
                }

                if (i64 == lastLong)
                {
                    word &= -1L >>> -sourceTo; // shifts are mod 64
                }

                if (word == 0)
                {
                    continue;
                }

                int destLong = i64 + destLongDelta;
                if (Asserts.Enabled && !(destLong < destBits.Length))
                    throw new InvalidOperationException("destLong<destBits.Length");
                long lowBits = word << shift;
                if (destLong >= 0)
                {
                    destBits[destLong] &= ~lowBits;
                }
                else
                {
                    // The first long of the range starts before the first long of dest, so it may only
                    // contribute to the long after it.
                    if (Asserts.Enabled && !(lowBits == 0))
                        throw new InvalidOperationException("lowBits==0");
                }

                if (shift != 0)
                {
                    long highBits = word >>> -shift;
                    if (destLong + 1 < destBits.Length)
                    {
                        destBits[destLong + 1] &= ~highBits;
                    }
                    else
                    {
                        // The last long of the range ends after the last long of dest, so it may only
                        // contribute to the long before it.
                        if (Asserts.Enabled && !(highBits == 0))
                            throw new InvalidOperationException("highBits==0");
                    }
                }
            }
        }
    }

    public override long RamBytesUsed()
    {
        return ramBytesUsed;
    }

    public override string ToString()
    {
        return "SparseFixedBitSet(size=" + length + ",cardinality=~" + ApproximateCardinality();
    }

    public new bool this[int i]
    {
        get
        {
            return Get(i);
        }
    }
}
