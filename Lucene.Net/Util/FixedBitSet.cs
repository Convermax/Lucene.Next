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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public sealed class FixedBitSet : Org.Apache.Lucene.Util.BitSet
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(FixedBitSet));
    // Array of longs holding the bits
    private readonly long[] bits;
    // The number of bits in use
    private readonly int numBits;
    // The exact number of longs needed to hold numBits (<= bits.length)
    private readonly int numWords;
    /// <summary>
    /// If the given {@link FixedBitSet} is large enough to hold {@code numBits+1}, returns the given
    /// bits, otherwise returns a new {@link FixedBitSet} which can hold the requested number of bits.
    /// 
    /// <p><b>NOTE:</b> the returned bitset reuses the underlying {@code long[]} of the given {@code
    /// bits} if possible. Also, calling {@link #length()} on the returned bits may return a value
    /// greater than {@code numBits}.
    /// </summary>
    public static FixedBitSet EnsureCapacity(FixedBitSet bits, int numBits)
    {
        if (numBits < bits.numBits)
        {
            return bits;
        }
        else
        {
            // Depends on the ghost bits being clear!
            // (Otherwise, they may become visible in the new instance)
            int numWords = Bits2words(numBits);
            long[] arr = bits.GetBits();
            if (numWords >= arr.Length)
            {
                arr = ArrayUtil.Grow(arr, numWords + 1);
            }

            return new FixedBitSet(arr, arr.Length << 6);
        }
    }

    /// <summary>
    /// returns the number of 64 bit words it would take to hold numBits
    /// </summary>
    public static int Bits2words(int numBits)
    {
        // I.e.: get the word-offset of the last bit and add one (make sure to use >> so 0
        // returns 0!)
        return ((numBits - 1) >> 6) + 1;
    }

    /// <summary>
    /// Returns the popcount or cardinality of the intersection of the two sets. Neither set is
    /// modified.
    /// </summary>
    public static long IntersectionCount(FixedBitSet a, FixedBitSet b)
    {
        // Depends on the ghost bits being clear!
        long tot = 0;
        int numCommonWords = Math.Min(a.numWords, b.numWords);
        for (int i = 0; i < numCommonWords; ++i)
        {
            tot += Long.BitCount(a.bits[i] & b.bits[i]);
        }

        return tot;
    }

    /// <summary>
    /// Returns the popcount or cardinality of the union of the two sets. Neither set is modified.
    /// </summary>
    public static long UnionCount(FixedBitSet a, FixedBitSet b)
    {
        // Depends on the ghost bits being clear!
        long tot = 0;
        int numCommonWords = Math.Min(a.numWords, b.numWords);
        for (int i = 0; i < numCommonWords; ++i)
        {
            tot += Long.BitCount(a.bits[i] | b.bits[i]);
        }

        for (int i = numCommonWords; i < a.numWords; ++i)
        {
            tot += Long.BitCount(a.bits[i]);
        }

        for (int i = numCommonWords; i < b.numWords; ++i)
        {
            tot += Long.BitCount(b.bits[i]);
        }

        return tot;
    }

    /// <summary>
    /// Returns the popcount or cardinality of "a and not b" or "intersection(a, not(b))". Neither set
    /// is modified.
    /// </summary>
    public static long AndNotCount(FixedBitSet a, FixedBitSet b)
    {
        // Depends on the ghost bits being clear!
        long tot = 0;
        int numCommonWords = Math.Min(a.numWords, b.numWords);
        for (int i = 0; i < numCommonWords; ++i)
        {
            tot += Long.BitCount(a.bits[i] & ~b.bits[i]);
        }

        for (int i = numCommonWords; i < a.numWords; ++i)
        {
            tot += Long.BitCount(a.bits[i]);
        }

        return tot;
    }

    /// <summary>
    /// Creates a new FixedBitSet. The internally allocated long array will be exactly the size needed
    /// to accommodate the numBits specified.
    /// </summary>
    /// <param name = "numBits">the number of bits needed</param>
    public FixedBitSet(int numBits)
    {
        this.numBits = numBits;
        bits = new long[Bits2words(numBits)];
        numWords = bits.Length;
    }

    /// <summary>
    /// Creates a new FixedBitSet using the provided long[] array as backing store. The storedBits
    /// array must be large enough to accommodate the numBits specified, but may be larger. In that
    /// case the 'extra' or 'ghost' bits must be clear (or they may provoke spurious side-effects)
    /// </summary>
    /// <param name = "storedBits">the array to use as backing store</param>
    /// <param name = "numBits">the number of bits actually needed</param>
    public FixedBitSet(long[] storedBits, int numBits)
    {
        this.numWords = Bits2words(numBits);
        if (numWords > storedBits.Length)
        {
            throw new ArgumentException("The given long array is too small  to hold " + numBits + " bits");
        }

        this.numBits = numBits;
        this.bits = storedBits;
        if (!(VerifyGhostBitsClear()))
            Debug.Fail("VerifyGhostBitsClear()");
    }

    public override void Clear()
    {
        DummyArrays.Fill(bits, 0L);
    }

    /// <summary>
    /// Checks if the bits past numBits are clear. Some methods rely on this implicit assumption:
    /// search for "Depends on the ghost bits being clear!"
    /// </summary>
    /// <returns>true if the bits past numBits are clear.</returns>
    private bool VerifyGhostBitsClear()
    {
        for (int i = numWords; i < bits.Length; i++)
        {
            if (bits[i] != 0)
                return false;
        }

        if ((numBits & 0x3f) == 0)
            return true;
        long mask = -1L << numBits;
        return (bits[numWords - 1] & mask) == 0;
    }

    public override int Length()
    {
        return numBits;
    }

    public override long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(bits);
    }

    /// <summary>
    /// Expert.
    /// </summary>
    public long[] GetBits()
    {
        return bits;
    }

    /// <summary>
    /// Returns number of set bits. NOTE: this visits every long in the backing bits array, and the
    /// result is not internally cached!
    /// </summary>
    public override int Cardinality()
    {
        // Depends on the ghost bits being clear!
        long tot = 0;
        for (int i = 0; i < numWords; ++i)
        {
            tot += Long.BitCount(bits[i]);
        }

        return Math.ToIntExact(tot);
    }

    public override int ApproximateCardinality()
    {
        int rangeLength = 16;
        int interval = 1024;
        if (numWords <= interval)
        {
            return Cardinality();
        }

        long popCount = 0;
        int maxWord;
        for (maxWord = 0; maxWord + interval < numWords; maxWord += interval)
        {
            for (int i = 0; i < rangeLength; ++i)
            {
                popCount += Long.BitCount(bits[maxWord + i]);
            }
        }

        popCount *= (interval / rangeLength) * numWords / maxWord;
        return (int)(popCount);
    }

    public override bool Get(int index)
    {
        if (!(index >= 0 && index < numBits))
            Debug.Fail("index=" + index + ", numBits=" + numBits);
        // div 64
        int i = index >> 6;
        // signed shift will keep a negative index and force an
        // array-index-out-of-bounds-exception, removing the need for an explicit check.
        long bitmask = 1L << index;
        return (bits[i] & bitmask) != 0;
    }

    public override void Set(int index)
    {
        if (!(index >= 0 && index < numBits))
            Debug.Fail("index=" + index + ", numBits=" + numBits);
        // div 64
        int wordNum = index >> 6;
        long bitmask = 1L << index;
        bits[wordNum] |= bitmask;
    }

    public override bool GetAndSet(int index)
    {
        if (!(index >= 0 && index < numBits))
            Debug.Fail("index=" + index + ", numBits=" + numBits);
        // div 64
        int wordNum = index >> 6;
        long bitmask = 1L << index;
        bool val = (bits[wordNum] & bitmask) != 0;
        bits[wordNum] |= bitmask;
        return val;
    }

    public override void Clear(int index)
    {
        if (!(index >= 0 && index < numBits))
            Debug.Fail("index=" + index + ", numBits=" + numBits);
        int wordNum = index >> 6;
        long bitmask = 1L << index;
        bits[wordNum] &= ~bitmask;
    }

    public bool GetAndClear(int index)
    {
        if (!(index >= 0 && index < numBits))
            Debug.Fail("index=" + index + ", numBits=" + numBits);
        // div 64
        int wordNum = index >> 6;
        long bitmask = 1L << index;
        bool val = (bits[wordNum] & bitmask) != 0;
        bits[wordNum] &= ~bitmask;
        return val;
    }

    public override int NextSetBit(int index)
    {
        // Override with a version that skips the bound check on the result since we know it will not
        // go OOB:
        return NextSetBitInRange(index, numBits);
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
        // Depends on the ghost bits being clear!
        if (!(start >= 0 && start < numBits))
            Debug.Fail("index=" + start + ", numBits=" + numBits);
        if (!(start < upperBound))
            Debug.Fail("index=" + start + ", upperBound=" + upperBound);
        if (!(upperBound <= numBits))
            Debug.Fail("upperBound=" + upperBound + ", numBits=" + numBits);
        int i = start >> 6;
        // skip all the bits to the right of index
        long word = bits[i] >> start;
        if (word != 0)
        {
            return start + Long.NumberOfTrailingZeros(word);
        }

        int limit = upperBound == numBits ? numWords : Bits2words(upperBound);
        while (++i < limit)
        {
            word = bits[i];
            if (word != 0)
            {
                return (i << 6) + Long.NumberOfTrailingZeros(word);
            }
        }

        return DocIdSetIterator.NO_MORE_DOCS;
    }

    public override int PrevSetBit(int index)
    {
        if (!(index >= 0 && index < numBits))
            Debug.Fail("index=" + index + " numBits=" + numBits);
        int i = index >> 6;
        // index within the word
        int subIndex = index & 0x3f;
        // skip all the bits to the left of index
        long word = (bits[i] << (63 - subIndex));
        if (word != 0)
        {
            // See LUCENE-3197
            return (i << 6) + subIndex - Long.NumberOfLeadingZeros(word);
        }

        while (--i >= 0)
        {
            word = bits[i];
            if (word != 0)
            {
                return (i << 6) + 63 - Long.NumberOfLeadingZeros(word);
            }
        }

        return -1;
    }

    public override void Or(DocIdSetIterator iter)
    {
        if (BitSetIterator.GetFixedBitSetOrNull(iter) != null)
        {
            CheckUnpositioned(iter);
            FixedBitSet bits = BitSetIterator.GetFixedBitSetOrNull(iter);
            Or(bits);
        }
        else if (iter is DocBaseBitSetIterator)
        {
            CheckUnpositioned(iter);
            DocBaseBitSetIterator baseIter = (DocBaseBitSetIterator)(iter);
            Or(baseIter.GetDocBase() >> 6, baseIter.GetBitSet());
        }
        else
        {
            base.Or(iter);
        }
    }

    /// <summary>
    /// this = this OR other
    /// </summary>
    public void Or(FixedBitSet other)
    {
        Or(0, other.bits, other.numWords);
    }

    private void Or(int otherOffsetWords, FixedBitSet other)
    {
        Or(otherOffsetWords, other.bits, other.numWords);
    }

    private void Or(int otherOffsetWords, long[] otherArr, int otherNumWords)
    {
        if (!(otherNumWords + otherOffsetWords <= numWords))
            Debug.Fail("numWords=" + numWords + ", otherNumWords=" + otherNumWords);
        int pos = Math.Min(numWords - otherOffsetWords, otherNumWords);
        long[] thisArr = this.bits;
        while (--pos >= 0)
        {
            thisArr[pos + otherOffsetWords] |= otherArr[pos];
        }
    }

    /// <summary>
    /// this = this XOR other
    /// </summary>
    public void Xor(FixedBitSet other)
    {
        Xor(other.bits, other.numWords);
    }

    /// <summary>
    /// Does in-place XOR of the bits provided by the iterator.
    /// </summary>
    public void Xor(DocIdSetIterator iter)
    {
        CheckUnpositioned(iter);
        if (BitSetIterator.GetFixedBitSetOrNull(iter) != null)
        {
            FixedBitSet bits = BitSetIterator.GetFixedBitSetOrNull(iter);
            Xor(bits);
        }
        else
        {
            int doc;
            while ((doc = iter.NextDoc()) < numBits)
            {
                Flip(doc);
            }
        }
    }

    private void Xor(long[] otherBits, int otherNumWords)
    {
        if (!(otherNumWords <= numWords))
            Debug.Fail("numWords=" + numWords + ", other.numWords=" + otherNumWords);
        long[] thisBits = this.bits;
        int pos = Math.Min(numWords, otherNumWords);
        while (--pos >= 0)
        {
            thisBits[pos] ^= otherBits[pos];
        }
    }

    /// <summary>
    /// returns true if the sets have any elements in common
    /// </summary>
    public bool Intersects(FixedBitSet other)
    {
        // Depends on the ghost bits being clear!
        int pos = Math.Min(numWords, other.numWords);
        while (--pos >= 0)
        {
            if ((bits[pos] & other.bits[pos]) != 0)
                return true;
        }

        return false;
    }

    /// <summary>
    /// this = this AND other
    /// </summary>
    public void And(FixedBitSet other)
    {
        And(other.bits, other.numWords);
    }

    private void And(long[] otherArr, int otherNumWords)
    {
        long[] thisArr = this.bits;
        int pos = Math.Min(this.numWords, otherNumWords);
        while (--pos >= 0)
        {
            thisArr[pos] &= otherArr[pos];
        }

        if (this.numWords > otherNumWords)
        {
            DummyArrays.Fill(thisArr, otherNumWords, this.numWords, 0L);
        }
    }

    public void AndNot(DocIdSetIterator iter)
    {
        if (BitSetIterator.GetFixedBitSetOrNull(iter) != null)
        {
            CheckUnpositioned(iter);
            FixedBitSet bits = BitSetIterator.GetFixedBitSetOrNull(iter);
            if (!(bits != null))
                Debug.Fail("bits!=null");
            AndNot(bits);
        }
        else if (iter is DocBaseBitSetIterator)
        {
            CheckUnpositioned(iter);
            DocBaseBitSetIterator baseIter = (DocBaseBitSetIterator)(iter);
            AndNot(baseIter.GetDocBase() >> 6, baseIter.GetBitSet());
        }
        else
        {
            CheckUnpositioned(iter);
            for (int doc = iter.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iter.NextDoc())
            {
                Clear(doc);
            }
        }
    }

    /// <summary>
    /// this = this AND NOT other
    /// </summary>
    public void AndNot(FixedBitSet other)
    {
        AndNot(0, other.bits, other.numWords);
    }

    private void AndNot(int otherOffsetWords, FixedBitSet other)
    {
        AndNot(otherOffsetWords, other.bits, other.numWords);
    }

    private void AndNot(int otherOffsetWords, long[] otherArr, int otherNumWords)
    {
        int pos = Math.Min(numWords - otherOffsetWords, otherNumWords);
        long[] thisArr = this.bits;
        while (--pos >= 0)
        {
            thisArr[pos + otherOffsetWords] &= ~otherArr[pos];
        }
    }

    /// <summary>
    /// Scans the backing store to check if all bits are clear. The method is deliberately not called
    /// "isEmpty" to emphasize it is not low cost (as isEmpty usually is).
    /// </summary>
    /// <returns>true if all bits are clear.</returns>
    public bool ScanIsEmpty()
    {
        // This 'slow' implementation is still faster than any external one could be
        // (e.g.: (bitSet.length() == 0 || bitSet.nextSetBit(0) == -1))
        // especially for small BitSets
        // Depends on the ghost bits being clear!
        int count = numWords;
        for (int i = 0; i < count; i++)
        {
            if (bits[i] != 0)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Flips a range of bits
    /// </summary>
    /// <param name = "startIndex">lower index</param>
    /// <param name = "endIndex">one-past the last bit to flip</param>
    public void Flip(int startIndex, int endIndex)
    {
        if (!(startIndex >= 0 && startIndex < numBits))
            Debug.Fail("startIndex>=0&&startIndex<numBits");
        if (!(endIndex >= 0 && endIndex <= numBits))
            Debug.Fail("endIndex>=0&&endIndex<=numBits");
        if (endIndex <= startIndex)
        {
            return;
        }

        int startWord = startIndex >> 6;
        int endWord = (endIndex - 1) >> 6;
        long startmask = -1L << startIndex;
        long endmask = -1L >>> -endIndex;
        if (startWord == endWord)
        {
            bits[startWord] ^= (startmask & endmask);
            return;
        }

        bits[startWord] ^= startmask;
        for (int i = startWord + 1; i < endWord; i++)
        {
            bits[i] = ~bits[i];
        }

        bits[endWord] ^= endmask;
    }

    /// <summary>
    /// Flip the bit at the provided index.
    /// </summary>
    public void Flip(int index)
    {
        if (!(index >= 0 && index < numBits))
            Debug.Fail("index=" + index + " numBits=" + numBits);
        // div 64
        int wordNum = index >> 6;
        // mod 64 is implicit
        long bitmask = 1L << index;
        bits[wordNum] ^= bitmask;
    }

    /// <summary>
    /// Sets a range of bits
    /// </summary>
    /// <param name = "startIndex">lower index</param>
    /// <param name = "endIndex">one-past the last bit to set</param>
    public void Set(int startIndex, int endIndex)
    {
        if (!(startIndex >= 0 && startIndex < numBits))
            Debug.Fail("startIndex=" + startIndex + ", numBits=" + numBits);
        if (!(endIndex >= 0 && endIndex <= numBits))
            Debug.Fail("endIndex=" + endIndex + ", numBits=" + numBits);
        if (endIndex <= startIndex)
        {
            return;
        }

        int startWord = startIndex >> 6;
        int endWord = (endIndex - 1) >> 6;
        long startmask = -1L << startIndex;
        long endmask = -1L >>> -endIndex;
        if (startWord == endWord)
        {
            bits[startWord] |= (startmask & endmask);
            return;
        }

        bits[startWord] |= startmask;
        DummyArrays.Fill(bits, startWord + 1, endWord, -1L);
        bits[endWord] |= endmask;
    }

    public override void Clear(int startIndex, int endIndex)
    {
        if (!(startIndex >= 0 && startIndex < numBits))
            Debug.Fail("startIndex=" + startIndex + ", numBits=" + numBits);
        if (!(endIndex >= 0 && endIndex <= numBits))
            Debug.Fail("endIndex=" + endIndex + ", numBits=" + numBits);
        if (endIndex <= startIndex)
        {
            return;
        }

        int startWord = startIndex >> 6;
        int endWord = (endIndex - 1) >> 6;
        long startmask = -1L << startIndex;
        long endmask = -1L >>> -endIndex;
        // invert masks since we are clearing
        startmask = ~startmask;
        endmask = ~endmask;
        if (startWord == endWord)
        {
            bits[startWord] &= (startmask | endmask);
            return;
        }

        bits[startWord] &= startmask;
        DummyArrays.Fill(bits, startWord + 1, endWord, 0L);
        bits[endWord] &= endmask;
    }

    public FixedBitSet Clone()
    {
        long[] bits = new long[this.bits.Length];
        Array.Copy(this.bits, 0, bits, 0, numWords);
        return new FixedBitSet(bits, numBits);
    }

    public override bool Equals(object o)
    {
        if (this == o)
        {
            return true;
        }

        if (!(o is FixedBitSet))
        {
            return false;
        }

        FixedBitSet other = (FixedBitSet)(o);
        if (numBits != other.numBits)
        {
            return false;
        }

        // Depends on the ghost bits being clear!
        return DummyArrays.Equals(bits, other.bits);
    }

    public override int GetHashCode()
    {
        // Depends on the ghost bits being clear!
        long h = 0;
        for (int i = numWords; --i >= 0;)
        {
            h ^= bits[i];
            // rotate left
            h = (h << 1) | (h >>> 63);
        }

        // fold leftmost bits into right and add a constant to prevent
        // empty sets from returning 0, which is too common.
        return (int)(((h >> 32) ^ h)) + 0x98761234;
    }

    /// <summary>
    /// Make a copy of the given bits.
    /// </summary>
    public static FixedBitSet CopyOf(Bits bits)
    {
        if (bits is FixedBits)
        {
            // restore the original FixedBitSet
            FixedBits fixedBits = (FixedBits)(bits);
            bits = new FixedBitSet(fixedBits.bits, fixedBits.length);
        }

        if (bits is FixedBitSet)
        {
            return ((FixedBitSet)(bits)).Clone();
        }
        else
        {
            int length = bits.Length();
            FixedBitSet bitSet = new FixedBitSet(length);
            bitSet[0] = length;
            for (int i = 0; i < length; ++i)
            {
                if (bits[i] == false)
                {
                    bitSet.Clear(i);
                }
            }

            return bitSet;
        }
    }

    /// <summary>
    /// Convert this instance to read-only {@link Bits}. This is useful in the case that this {@link
    /// FixedBitSet} is returned as a {@link Bits} instance, to make sure that consumers may not get
    /// write access back by casting to a {@link FixedBitSet}. NOTE: Changes to this {@link
    /// FixedBitSet} will be reflected on the returned {@link Bits}.
    /// </summary>
    public Bits AsReadOnlyBits()
    {
        return new FixedBits(bits, numBits);
    }

    public bool this[int index]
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