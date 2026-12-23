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

namespace Lucene.Util;
public sealed class LongBitSet : Accountable
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(LongBitSet));
    // Array of longs holding the bits
    private readonly long[] bits;
    // The number of bits in use
    private readonly long numBits;
    // The exact number of longs needed to hold numBits (<= bits.length)
    private readonly int numWords;
    /// <summary>
    /// If the given {@link LongBitSet} is large enough to hold {@code numBits+1}, returns the given
    /// bits, otherwise returns a new {@link LongBitSet} which can hold the requested number of bits.
    /// 
    /// <p><b>NOTE:</b> the returned bitset reuses the underlying {@code long[]} of the given {@code
    /// bits} if possible. Also, calling {@link #length()} on the returned bits may return a value
    /// greater than {@code numBits}.
    /// </summary>
    public static LongBitSet EnsureCapacity(LongBitSet bits, long numBits)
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

            return new LongBitSet(arr, (long)(arr.Length) << 6);
        }
    }

    /// <summary>
    /// The maximum {@code numBits} supported.
    /// </summary>
    public static readonly long MAX_NUM_BITS = 64 * (long)(ArrayUtil.MAX_ARRAY_LENGTH);
    /// <summary>
    /// Returns the number of 64 bit words it would take to hold numBits
    /// </summary>
    public static int Bits2words(long numBits)
    {
        if (numBits < 0 || numBits > MAX_NUM_BITS)
        {
            throw new ArgumentException("numBits must be 0 .. " + MAX_NUM_BITS + "; got: " + numBits);
        }

        // I.e.: get the word-offset of the last bit and add one (make sure to use >> so 0
        // returns 0!)
        return (int)(((numBits - 1) >> 6)) + 1;
    }

    /// <summary>
    /// Creates a new LongBitSet. The internally allocated long array will be exactly the size needed
    /// to accommodate the numBits specified.
    /// </summary>
    /// <param name = "numBits">the number of bits needed</param>
    public LongBitSet(long numBits)
    {
        this.numBits = numBits;
        bits = new long[Bits2words(numBits)];
        numWords = bits.Length;
    }

    /// <summary>
    /// Creates a new LongBitSet using the provided long[] array as backing store. The storedBits array
    /// must be large enough to accommodate the numBits specified, but may be larger. In that case the
    /// 'extra' or 'ghost' bits must be clear (or they may provoke spurious side-effects)
    /// </summary>
    /// <param name = "storedBits">the array to use as backing store</param>
    /// <param name = "numBits">the number of bits actually needed</param>
    public LongBitSet(long[] storedBits, long numBits)
    {
        this.numWords = Bits2words(numBits);
        if (numWords > storedBits.Length)
        {
            throw new ArgumentException("The given long array is too small  to hold " + numBits + " bits");
        }

        this.numBits = numBits;
        this.bits = storedBits;
        if (Asserts.Enabled && !(VerifyGhostBitsClear()))
            throw new InvalidOperationException("VerifyGhostBitsClear()");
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
        long mask = -1L << (int)numBits;
        return (bits[numWords - 1] & mask) == 0;
    }

    /// <summary>
    /// Returns the number of bits stored in this bitset.
    /// </summary>
    public long Length()
    {
        return numBits;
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
    public long Cardinality()
    {
        // Depends on the ghost bits being clear!
        long tot = 0;
        for (int i = 0; i < numWords; ++i)
        {
            tot += LongUtils.BitCount(bits[i]);
        }

        return tot;
    }

    public bool Get(long index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + ", numBits=" + numBits);
        // div 64
        int i = (int)((index >> 6));
        // signed shift will keep a negative index and force an
        // array-index-out-of-bounds-exception, removing the need for an explicit check.
        long bitmask = 1L << (int)index;
        return (bits[i] & bitmask) != 0;
    }

    public void Set(long index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + " numBits=" + numBits);
        // div 64
        int wordNum = (int)((index >> 6));
        long bitmask = 1L << (int)index;
        bits[wordNum] |= bitmask;
    }

    public bool GetAndSet(long index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + ", numBits=" + numBits);
        // div 64
        int wordNum = (int)((index >> 6));
        long bitmask = 1L << (int)index;
        bool val = (bits[wordNum] & bitmask) != 0;
        bits[wordNum] |= bitmask;
        return val;
    }

    public void Clear(long index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + ", numBits=" + numBits);
        int wordNum = (int)((index >> 6));
        long bitmask = 1L << (int)index;
        bits[wordNum] &= ~bitmask;
    }

    public bool GetAndClear(long index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + ", numBits=" + numBits);
        // div 64
        int wordNum = (int)((index >> 6));
        long bitmask = 1L << (int)index;
        bool val = (bits[wordNum] & bitmask) != 0;
        bits[wordNum] &= ~bitmask;
        return val;
    }

    /// <summary>
    /// Returns the index of the first set bit starting at the index specified. -1 is returned if there
    /// are no more set bits.
    /// </summary>
    public long NextSetBit(long index)
    {
        // Depends on the ghost bits being clear!
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + ", numBits=" + numBits);
        int i = (int)((index >> 6));
        // skip all the bits to the right of index
        long word = bits[i] >> (int)index;
        if (word != 0)
        {
            return index + LongUtils.NumberOfTrailingZeros(word);
        }

        while (++i < numWords)
        {
            word = bits[i];
            if (word != 0)
            {
                return (i << 6) + LongUtils.NumberOfTrailingZeros(word);
            }
        }

        return -1;
    }

    /// <summary>
    /// Returns the index of the last set bit before or on the index specified. -1 is returned if there
    /// are no more set bits.
    /// </summary>
    public long PrevSetBit(long index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + " numBits=" + numBits);
        int i = (int)((index >> 6));
        // index within the word
        int subIndex = (int)((index & 0x3f));
        // skip all the bits to the left of index
        long word = (bits[i] << (63 - subIndex));
        if (word != 0)
        {
            // See LUCENE-3197
            return (i << 6) + subIndex - LongUtils.NumberOfLeadingZeros(word);
        }

        while (--i >= 0)
        {
            word = bits[i];
            if (word != 0)
            {
                return (i << 6) + 63 - LongUtils.NumberOfLeadingZeros(word);
            }
        }

        return -1;
    }

    /// <summary>
    /// this = this OR other
    /// </summary>
    public void Or(LongBitSet other)
    {
        if (Asserts.Enabled && !(other.numWords <= numWords))
            throw new InvalidOperationException("numWords=" + numWords + ", other.numWords=" + other.numWords);
        int pos = Math.Min(numWords, other.numWords);
        while (--pos >= 0)
        {
            bits[pos] |= other.bits[pos];
        }
    }

    /// <summary>
    /// this = this XOR other
    /// </summary>
    public void Xor(LongBitSet other)
    {
        if (Asserts.Enabled && !(other.numWords <= numWords))
            throw new InvalidOperationException("numWords=" + numWords + ", other.numWords=" + other.numWords);
        int pos = Math.Min(numWords, other.numWords);
        while (--pos >= 0)
        {
            bits[pos] ^= other.bits[pos];
        }
    }

    /// <summary>
    /// returns true if the sets have any elements in common
    /// </summary>
    public bool Intersects(LongBitSet other)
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
    public void And(LongBitSet other)
    {
        int pos = Math.Min(numWords, other.numWords);
        while (--pos >= 0)
        {
            bits[pos] &= other.bits[pos];
        }

        if (numWords > other.numWords)
        {
            DummyArrays.Fill(bits, other.numWords, numWords, 0L);
        }
    }

    /// <summary>
    /// this = this AND NOT other
    /// </summary>
    public void AndNot(LongBitSet other)
    {
        int pos = Math.Min(numWords, other.numWords);
        while (--pos >= 0)
        {
            bits[pos] &= ~other.bits[pos];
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
    public void Flip(long startIndex, long endIndex)
    {
        if (Asserts.Enabled && !(startIndex >= 0 && startIndex < numBits))
            throw new InvalidOperationException("startIndex>=0&&startIndex<numBits");
        if (Asserts.Enabled && !(endIndex >= 0 && endIndex <= numBits))
            throw new InvalidOperationException("endIndex>=0&&endIndex<=numBits");
        if (endIndex <= startIndex)
        {
            return;
        }

        int startWord = (int)((startIndex >> 6));
        int endWord = (int)(((endIndex - 1) >> 6));
        long startmask = -1L << (int)startIndex;
        // 64-(endIndex&0x3f) is the same as -endIndex since only the lowest 6 bits are used
        long endmask = -1L >>> (int)-endIndex;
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
    public void Flip(long index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + " numBits=" + numBits);
        // div 64
        int wordNum = (int)((index >> 6));
        // mod 64 is implicit
        long bitmask = 1L << (int)index;
        bits[wordNum] ^= bitmask;
    }

    /// <summary>
    /// Sets a range of bits
    /// </summary>
    /// <param name = "startIndex">lower index</param>
    /// <param name = "endIndex">one-past the last bit to set</param>
    public void Set(long startIndex, long endIndex)
    {
        if (Asserts.Enabled && !(startIndex >= 0 && startIndex < numBits))
            throw new InvalidOperationException("startIndex=" + startIndex + ", numBits=" + numBits);
        if (Asserts.Enabled && !(endIndex >= 0 && endIndex <= numBits))
            throw new InvalidOperationException("endIndex=" + endIndex + ", numBits=" + numBits);
        if (endIndex <= startIndex)
        {
            return;
        }

        int startWord = (int)((startIndex >> 6));
        int endWord = (int)(((endIndex - 1) >> 6));
        long startmask = -1L << (int)startIndex;
        // 64-(endIndex&0x3f) is the same as -endIndex since only the lowest 6 bits are used
        long endmask = -1L >>> (int)-endIndex;
        if (startWord == endWord)
        {
            bits[startWord] |= (startmask & endmask);
            return;
        }

        bits[startWord] |= startmask;
        DummyArrays.Fill(bits, startWord + 1, endWord, -1L);
        bits[endWord] |= endmask;
    }

    /// <summary>
    /// Clears a range of bits.
    /// </summary>
    /// <param name = "startIndex">lower index</param>
    /// <param name = "endIndex">one-past the last bit to clear</param>
    public void Clear(long startIndex, long endIndex)
    {
        if (Asserts.Enabled && !(startIndex >= 0 && startIndex < numBits))
            throw new InvalidOperationException("startIndex=" + startIndex + ", numBits=" + numBits);
        if (Asserts.Enabled && !(endIndex >= 0 && endIndex <= numBits))
            throw new InvalidOperationException("endIndex=" + endIndex + ", numBits=" + numBits);
        if (endIndex <= startIndex)
        {
            return;
        }

        int startWord = (int)((startIndex >> 6));
        int endWord = (int)(((endIndex - 1) >> 6));
        long startmask = -1L << (int)startIndex;
        long endmask = -1L >>> (int)-endIndex;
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

    public LongBitSet Clone()
    {
        long[] bits = new long[this.bits.Length];
        Array.Copy(this.bits, 0, bits, 0, numWords);
        return new LongBitSet(bits, numBits);
    }

    /// <summary>
    /// returns true if both sets have the same bits set
    /// </summary>
    public override bool Equals(object o)
    {
        if (this == o)
        {
            return true;
        }

        if (!(o is LongBitSet other))
        {
            return false;
        }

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
        return (int)(((h >> 32) ^ h)) + unchecked((int)0x98761234);
    }

    public long RamBytesUsed()
    {
        return BASE_RAM_BYTES + RamUsageEstimator.SizeOfObject(bits);
    }

    public bool this[long index]
    {
        get
        {
            return Get(index);
        }
    }
}