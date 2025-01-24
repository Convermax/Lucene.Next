using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Util;
public class SparseFixedBitSet : Org.Apache.Lucene.Util.BitSet
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(SparseFixedBitSet));
    private static readonly long SINGLE_ELEMENT_ARRAY_BYTES_USED = RamUsageEstimator.SizeOf(new long[1]);
    private static readonly int MASK_4096 = (1 << 12) - 1;
    private static int BlockCount(int length)
    {
        int blockCount = length >>> 12;
        if ((blockCount << 12) < length)
        {
            ++blockCount;
        }

        if (!((blockCount << 12) >= length))
            throw new InvalidOperationException();
        return blockCount;
    }

    internal readonly long[] indices;
    internal readonly long[][] bits;
    internal readonly int length;
    internal int nonZeroLongCount;
    internal long ramBytesUsed;
    /// <summary>
    /// Create a {@link SparseFixedBitSet} that can contain bits between <code>0</code> included and
    /// <code>length</code> excluded.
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
        DummyArrays.Fill(bits, null);
        DummyArrays.Fill(indices, 0);
        nonZeroLongCount = 0;
        ramBytesUsed = BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(indices) + RamUsageEstimator.ShallowSizeOf(bits);
    }

    public override int Length()
    {
        return length;
    }

    private bool Consistent(int index)
    {
        if (!(index >= 0 && index < length))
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
                    cardinality += Long.BitCount(bits);
                }
            }
        }

        return cardinality;
    }

    public override int ApproximateCardinality()
    {
        // total number of longs in the space
        int totalLongs = (length + 63) >>> 6;
        if (!(totalLongs >= nonZeroLongCount))
            throw new InvalidOperationException();
        // number of longs that are zeros
        int zeroLongs = totalLongs - nonZeroLongCount;
        // expected
        long estimate = Math.Round(totalLongs * Math.Log((double)(totalLongs) / zeroLongs));
        return (int)(Math.Min(length, estimate));
    }

    public override bool Get(int i)
    {
        if (!(Consistent(i)))
            throw new InvalidOperationException();
        int i4096 = i >>> 12;
        long index = indices[i4096];
        int i64 = i >>> 6;
        long i64bit = 1 << i64;
        // note: this relies on the fact that shifts are mod 64 in java
        if ((index & i64bit) == 0)
        {
            return false;
        }

        // are interested in
        long bits = this.bits[i4096][Long.BitCount(index & (i64bit - 1))];
        return (bits & (1 << i)) != 0;
    }

    public override bool GetAndSet(int i)
    {
        if (!(Consistent(i)))
            throw new InvalidOperationException();
        int i4096 = i >>> 12;
        long index = indices[i4096];
        int i64 = i >>> 6;
        long i64bit = 1 << i64;
        if ((index & i64bit) != 0)
        {
            // the right of i64 gives us the index of the long we need to update
            int location = Long.BitCount(index & (i64bit - 1));
            // shifts are mod 64 in java
            long bit = 1 << i;
            bool v = (bits[i4096][location] & bit) != 0;
            bits[i4096][location] |= bit;
            return v;
        }
        else if (index == 0)
        {
            // that has no bit that is set yet. So let's initialize a new block:
            InsertBlock(i4096, i64bit, i);
            return false;
        }
        else
        {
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
    /// Set the bit at index <code>i</code>.
    /// </summary>
    public override void Set(int i)
    {
        if (!(Consistent(i)))
            throw new InvalidOperationException();
        int i4096 = i >>> 12;
        long index = indices[i4096];
        int i64 = i >>> 6;
        long i64bit = 1 << i64;
        if ((index & i64bit) != 0)
        {
            // shifts are mod 64 in java
            bits[i4096][Long.BitCount(index & (i64bit - 1))] |= 1 << i;
        }
        else if (index == 0)
        {
            // that has no bit that is set yet. So let's initialize a new block:
            InsertBlock(i4096, i64bit, i);
        }
        else
        {
            // so we need to insert a new long
            InsertLong(i4096, i64bit, i, index);
        }
    }

    private void InsertBlock(int i4096, long i64bit, int i)
    {
        indices[i4096] = i64bit;
        if (!(bits[i4096] == null))
            throw new InvalidOperationException();
        // shifts are mod 64 in java
        bits[i4096] = new long[]
        {
            1 << i
        };
        ++nonZeroLongCount;
        ramBytesUsed += SINGLE_ELEMENT_ARRAY_BYTES_USED;
    }

    private void InsertLong(int i4096, long i64bit, int i, long index)
    {
        indices[i4096] |= i64bit;
        // this gives us the index at which to perform the insertion
        int o = Long.BitCount(index & (i64bit - 1));
        long[] bitArray = bits[i4096];
        if (bitArray[bitArray.Length - 1] == 0)
        {
            // that we already have extra space, make use of it
            Array.Copy(bitArray, o, bitArray, o + 1, bitArray.Length - o - 1);
            bitArray[o] = 1 << i;
        }
        else
        {
            // we don't have extra space so we need to resize to insert the new long
            int newSize = Oversize(bitArray.Length + 1);
            long[] newBitArray = new long[newSize];
            Array.Copy(bitArray, 0, newBitArray, 0, o);
            newBitArray[o] = 1 << i;
            Array.Copy(bitArray, o, newBitArray, o + 1, bitArray.Length - o);
            bits[i4096] = newBitArray;
            // we may slightly overestimate size here, but keep it cheap
            ramBytesUsed += (newBitArray.Length - bitArray.Length) << 3;
        }

        ++nonZeroLongCount;
    }

    /// <summary>
    /// Clear the bit at index <code>i</code>.
    /// </summary>
    public override void Clear(int i)
    {
        if (!(Consistent(i)))
            throw new InvalidOperationException();
        int i4096 = i >>> 12;
        int i64 = i >>> 6;
        And(i4096, i64, ~(1 << i));
    }

    private void And(int i4096, int i64, long mask)
    {
        long index = indices[i4096];
        if ((index & (1 << i64)) != 0)
        {
            // offset of the long bits we are interested in in the array
            int o = Long.BitCount(index & ((1 << i64) - 1));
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

    private void RemoveLong(int i4096, int i64, long index, int o)
    {
        index &= ~(1 << i64);
        indices[i4096] = index;
        if (index == 0)
        {
            // release memory, there is nothing in this block anymore
            this.bits[i4096] = null;
        }
        else
        {
            int length = Long.BitCount(index);
            long[] bitArray = bits[i4096];
            Array.Copy(bitArray, o + 1, bitArray, o, length - o);
            bitArray[length] = 0;
        }

        nonZeroLongCount -= 1;
    }

    public override void Clear(int from, int to)
    {
        if (!(from >= 0))
            throw new InvalidOperationException();
        if (!(to <= length))
            throw new InvalidOperationException();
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
                nonZeroLongCount -= Long.BitCount(indices[i]);
                indices[i] = 0;
                bits[i] = null;
            }

            ClearWithinBlock(lastBlock, 0, (to - 1) & MASK_4096);
        }
    }

    // create a long that has bits set to one between from and to
    private static long Mask(int from, int to)
    {
        return ((1 << (to - from) << 1) - 1) << from;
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
            if (!(firstLong < lastLong))
                throw new InvalidOperationException();
            And(i4096, lastLong, ~Mask(0, to));
            for (int i = lastLong - 1; i >= firstLong + 1; --i)
            {
                And(i4096, i, 0);
            }

            And(i4096, firstLong, ~Mask(from, 63));
        }
    }

    /// <summary>
    /// Return the first document that occurs on or after the provided block index.
    /// </summary>
    private int FirstDoc(int i4096, int i4096upper)
    {
        if (!(i4096upper <= indices.Length))
            throw new InvalidOperationException("i4096upper=" + i4096 + ", indices.length=" + indices.Length);
        long index = 0;
        while (i4096 < i4096upper)
        {
            index = indices[i4096];
            if (index != 0)
            {
                int i64 = Long.NumberOfTrailingZeros(index);
                return (i4096 << 12) | (i64 << 6) | Long.NumberOfTrailingZeros(bits[i4096][0]);
            }

            i4096 += 1;
        }

        return DocIdSetIterator.NO_MORE_DOCS;
    }

    public override int NextSetBit(int i)
    {
        // go OOB:
        return NextSetBitInRange(i, length);
    }

    public override int NextSetBit(int start, int upperBound)
    {
        int res = NextSetBitInRange(start, upperBound);
        return res < upperBound ? res : DocIdSetIterator.NO_MORE_DOCS;
    }

    /// <summary>
    /// Returns the next set bit in the specified range, but treats `upperBound` as a best-effort hint
    /// rather than a hard requirement. Note that this may return a result that is >= upperBound in
    /// some cases, so callers must add their own check if `upperBound` is a hard requirement.
    /// </summary>
    private int NextSetBitInRange(int start, int upperBound)
    {
        if (!(start < length))
            throw new InvalidOperationException();
        if (!(upperBound > start && upperBound <= length))
            throw new InvalidOperationException("upperBound=" + upperBound + ", start=" + start + ", length=" + length);
        int i4096 = start >>> 12;
        long index = indices[i4096];
        long[] bitArray = this.bits[i4096];
        int i64 = start >>> 6;
        long i64bit = 1 << i64;
        int o = Long.BitCount(index & (i64bit - 1));
        if ((index & i64bit) != 0)
        {
            // shifts are mod 64
            long bits = bitArray[o] >>> start;
            if (bits != 0)
            {
                return start + Long.NumberOfTrailingZeros(bits);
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
        i64 += 1 + Long.NumberOfTrailingZeros(indexBits);
        long bits = bitArray[o];
        return (i64 << 6) | Long.NumberOfTrailingZeros(bits);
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
                int i64 = 63 - Long.NumberOfLeadingZeros(index);
                long bits = this.bits[i4096][Long.BitCount(index) - 1];
                return (i4096 << 12) | (i64 << 6) | (63 - Long.NumberOfLeadingZeros(bits));
            }

            i4096 -= 1;
        }

        return -1;
    }

    public override int PrevSetBit(int i)
    {
        if (!(i >= 0))
            throw new InvalidOperationException();
        int i4096 = i >>> 12;
        long index = indices[i4096];
        long[] bitArray = this.bits[i4096];
        int i64 = i >>> 6;
        long indexBits = index & ((1 << i64) - 1);
        int o = Long.BitCount(indexBits);
        if ((index & (1 << i64)) != 0)
        {
            // is one bit that is set that is lower than i
            long bits = bitArray[o] & ((1 << i << 1) - 1);
            if (bits != 0)
            {
                return (i64 << 6) | (63 - Long.NumberOfLeadingZeros(bits));
            }
        }

        if (indexBits == 0)
        {
            // previous block
            return LastDoc(i4096 - 1);
        }

        // go to the previous long
        i64 = 63 - Long.NumberOfLeadingZeros(indexBits);
        long bits = bitArray[o - 1];
        return (i4096 << 12) | (i64 << 6) | (63 - Long.NumberOfLeadingZeros(bits));
    }

    /// <summary>
    /// Return the long bits at the given <code>i64</code> index.
    /// </summary>
    private long LongBits(long index, long[] bits, int i64)
    {
        if ((index & (1 << i64)) == 0)
        {
            return 0;
        }
        else
        {
            return bits[Long.BitCount(index & ((1 << i64) - 1))];
        }
    }

    private void Or(int i4096, long index, long[] bits, int nonZeroLongCount)
    {
        if (!(Long.BitCount(index) == nonZeroLongCount))
            throw new InvalidOperationException();
        long currentIndex = indices[i4096];
        if (currentIndex == 0)
        {
            // this especially happens all the time if you call OR on an empty set
            indices[i4096] = index;
            long[] newBits = ArrayUtil.CopyOfSubArray(bits, 0, nonZeroLongCount);
            this.bits[i4096] = newBits;
            // we may slightly overestimate size here, but keep it cheap
            this.ramBytesUsed += SINGLE_ELEMENT_ARRAY_BYTES_USED + ((long)(newBits.Length) - 1 << 3);
            this.nonZeroLongCount += nonZeroLongCount;
            return;
        }

        long[] currentBits = this.bits[i4096];
        long[] newBits;
        long newIndex = currentIndex | index;
        int requiredCapacity = Long.BitCount(newIndex);
        if (currentBits.Length >= requiredCapacity)
        {
            newBits = currentBits;
        }
        else
        {
            newBits = new long[Oversize(requiredCapacity)];
            // we may slightly overestimate size here, but keep it cheap
            this.ramBytesUsed += (long)((newBits.Length - currentBits.Length)) << 3;
        }

        // array is reused
        for (int i = Long.NumberOfLeadingZeros(newIndex), newO = Long.BitCount(newIndex) - 1; i < 64; i += 1 + Long.NumberOfLeadingZeros(newIndex << (i + 1)), newO -= 1)
        {
            // its right
            int bitIndex = 63 - i;
            if (!(newO == Long.BitCount(newIndex & ((1 << bitIndex) - 1))))
                throw new InvalidOperationException();
            newBits[newO] = LongBits(currentIndex, currentBits, bitIndex) | LongBits(index, bits, bitIndex);
        }

        indices[i4096] = newIndex;
        this.bits[i4096] = newBits;
        this.nonZeroLongCount += nonZeroLongCount - Long.BitCount(currentIndex & index);
    }

    private void Or(SparseFixedBitSet other)
    {
        for (int i = 0; i < other.indices.Length; ++i)
        {
            long index = other.indices[i];
            if (index != 0)
            {
                Or(i, index, other.bits[i], Long.BitCount(index));
            }
        }
    }

    /// <summary>
    /// {@link #or(DocIdSetIterator)} impl that works best when <code>it</code> is dense
    /// </summary>
    private void OrDense(DocIdSetIterator it)
    {
        CheckUnpositioned(it);
        // NOTE: this heavily relies on the fact that shifts are mod 64
        int firstDoc = it.NextDoc();
        if (firstDoc == DocIdSetIterator.NO_MORE_DOCS)
        {
            return;
        }

        int i4096 = firstDoc >>> 12;
        int i64 = firstDoc >>> 6;
        long index = 1 << i64;
        long currentLong = 1 << firstDoc;
        // we store at most 64 longs per block so preallocate in order never to have to resize
        long[] longs = new long[64];
        int numLongs = 0;
        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.NextDoc())
        {
            int doc64 = doc >>> 6;
            if (doc64 == i64)
            {
                // still in the same long, just set the bit
                currentLong |= 1 << doc;
            }
            else
            {
                longs[numLongs++] = currentLong;
                int doc4096 = doc >>> 12;
                if (doc4096 == i4096)
                {
                    index |= 1 << doc64;
                }
                else
                {
                    // we are on a new block, flush what we buffered
                    Or(i4096, index, longs, numLongs);
                    // and reset state for the new block
                    i4096 = doc4096;
                    index = 1 << doc64;
                    numLongs = 0;
                }

                // we are on a new long, reset state
                i64 = doc64;
                currentLong = 1 << doc;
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

    public override long RamBytesUsed()
    {
        return ramBytesUsed;
    }

    public override string ToString()
    {
        return "SparseFixedBitSet(size=" + length + ",cardinality=~" + ApproximateCardinality();
    }
}