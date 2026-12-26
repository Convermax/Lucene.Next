using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// BitSet of fixed length (numBits), backed by accessible (<c>GetBits</c>) long[], accessed with
/// an int index, implementing <see cref="BitSet"/>. If you need to manage more than 2.1B bits, use <see cref="LongBitSet"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class FixedBitSet : BitSet, IBits
{
    private static readonly long BaseRamBytesUsed = RamUsageEstimator.ShallowSizeOfInstance(typeof(FixedBitSet));
    // An array that is small enough to use reasonable amounts of RAM and large enough to allow
    // Arrays#mismatch to use SIMD instructions and multiple registers under the hood.
    private static readonly long[] Zeroes = new long[32];
    // Array of longs holding the bits
    private readonly long[] bits;
    // The number of bits in use
    private readonly int numBits;
    // The exact number of longs needed to hold numBits (<= bits.length)
    private readonly int numWords;
    /// <summary>
    /// Ensure the given `bits` can store a value at `desiredBit` index. If the current [#length()] is
    /// sufficient, `bits` is simply returned. Otherwise, a new, larger bitset is allocated, with
    /// contents of `bits` copied.
    /// </summary>
    /// <seealso cref="EnsureCapacityAndClear(FixedBitSet, int)"/>
    public static FixedBitSet EnsureCapacity(FixedBitSet bits, int desiredBit)
    {
        return EnsureCapacityInternal(bits, desiredBit, true);
    }

    /// <summary>
    /// Clear the given `bits` and ensure it can store a value at `desiredBit` index. If the current
    /// [#length()] is sufficient, `bits` is simply cleared and returned. Otherwise, a new, larger
    /// bitset is allocated.
    /// </summary>
    /// <seealso cref="EnsureCapacity(FixedBitSet, int)"/>
    public static FixedBitSet EnsureCapacityAndClear(FixedBitSet bits, int desiredBit)
    {
        return EnsureCapacityInternal(bits, desiredBit, false);
    }

    private static FixedBitSet EnsureCapacityInternal(FixedBitSet bits, int desiredBit, bool preserveData)
    {
        if (desiredBit < bits.numBits)
        {
            if (!preserveData)
            {
                bits.Clear();
            }

            return bits;
        }
        else
        {
            // Depends on the ghost bits being clear!
            // (Otherwise, they may become visible in the new instance)
            int numWords = Bits2words(desiredBit);
            long[] arr = bits.Bits;
            if (numWords >= arr.Length)
            {
                if (preserveData)
                {
                    arr = ArrayUtil.Grow(arr, numWords + 1);
                }
                else
                {
                    arr = new long[ArrayUtil.Oversize(numWords + 1, sizeof(long))];
                }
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
            tot += LongUtils.BitCount(a.bits[i] & b.bits[i]);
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
            tot += LongUtils.BitCount(a.bits[i] | b.bits[i]);
        }

        for (int i = numCommonWords; i < a.numWords; ++i)
        {
            tot += LongUtils.BitCount(a.bits[i]);
        }

        for (int i = numCommonWords; i < b.numWords; ++i)
        {
            tot += LongUtils.BitCount(b.bits[i]);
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
            tot += LongUtils.BitCount(a.bits[i] & ~b.bits[i]);
        }

        for (int i = numCommonWords; i < a.numWords; ++i)
        {
            tot += LongUtils.BitCount(a.bits[i]);
        }

        return tot;
    }

    /// <summary>
    /// Creates a new FixedBitSet. The internally allocated long array will be exactly the size needed
    /// to accommodate the numBits specified.
    /// </summary>
    /// <param name="numBits">the number of bits needed</param>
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
    /// <param name="storedBits">the array to use as backing store</param>
    /// <param name="numBits">the number of bits actually needed</param>
    public FixedBitSet(long[] storedBits, int numBits)
    {
        this.numWords = Bits2words(numBits);
        if (numWords > storedBits.Length)
        {
            throw new ArgumentException("The given long array is too small  to hold " + numBits + " bits");
        }

        this.numBits = numBits;
        this.bits = storedBits;
        if (Asserts.Enabled && !VerifyGhostBitsClear())
            throw new InvalidOperationException("VerifyGhostBitsClear()");
    }

    public override void Clear()
    {
        Arrays.Fill(bits, 0L);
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
        return (bits[numWords - 1] & mask) == 0L;
    }

    public override int Length => numBits;

    public override long RamBytesUsed => BaseRamBytesUsed + RamUsageEstimator.SizeOf(bits);

    /// <summary>
    /// Expert.
    /// </summary>
    public long[] Bits => bits;

    /// <summary>
    /// Returns number of set bits. NOTE: this visits every long in the backing bits array, and the
    /// result is not internally cached!
    /// </summary>
    public override int Cardinality()
    {
        // Depends on the ghost bits being clear!
        return checked((int)BitCount(bits.AsSpan(0, numWords)));
    }

    /// <summary>
    /// Return the number of set bits between indexes <c>from</c> inclusive and <c>to</c> exclusive.
    /// </summary>
    public int Cardinality(int from, int to)
    {
        Objects.CheckFromToIndex(from, to, Length);
        int cardinality = 0;
        // First, align `from` with a word start, ie. a multiple of (sizeof(long) * 8) (64)
        if ((from & 0x3F) != 0)
        {
            long bits = this.bits[from >> 6] >>> from;
            int numBitsTilNextWord = -from & 0x3F;
            if (to - from < numBitsTilNextWord)
            {
                bits &= (1L << (to - from)) - 1L;
                return LongUtils.BitCount(bits);
            }

            cardinality += LongUtils.BitCount(bits);
            from += numBitsTilNextWord;
            if (Asserts.Enabled && !((from & 0x3F) == 0))
                throw new InvalidOperationException("(from&0x3F)==0");
        }

        cardinality += (int)BitCount(bits.AsSpan(from >> 6, (to >> 6) - (from >> 6)));

        // Now handle bits between the last complete word and to
        if ((to & 0x3F) != 0)
        {
            long bits = this.bits[to >> 6] << -to;
            cardinality += LongUtils.BitCount(bits);
        }

        return cardinality;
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
                popCount += LongUtils.BitCount(bits[maxWord + i]);
            }
        }

        popCount *= (interval / rangeLength) * numWords / maxWord;
        return (int)popCount;
    }

    public override bool Get(int index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + ", numBits=" + numBits);
        // div 64
        int i = index >> 6;
        // signed shift will keep a negative index and force an
        // array-index-out-of-bounds-exception, removing the need for an explicit check.
        long bitmask = 1L << index;
        return (bits[i] & bitmask) != 0;
    }

    public override void Set(int index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + ", numBits=" + numBits);
        // div 64
        int wordNum = index >> 6;
        long bitmask = 1L << index;
        bits[wordNum] |= bitmask;
    }

    /// <summary>
    /// ORs a small mask of consecutive bits starting at <c>startBit</c>. The mask must have at most
    /// <c>maskLen</c> significant bits. This is useful for bulk-setting bits from a SIMD comparison
    /// result without per-bit extraction.
    /// </summary>
    /// <param name="startBit">the first bit position to set (inclusive)</param>
    /// <param name="mask">the bitmask to OR in, where bit 0 corresponds to startBit</param>
    /// <param name="maskLen">the number of significant bits in the mask (e.g., 2, 4, or 8)</param>
    public void OrMask(int startBit, long mask, int maskLen)
    {
        if (Asserts.Enabled && !(startBit >= 0 && startBit + maskLen <= numBits))
            throw new InvalidOperationException("startBit=" + startBit + ", maskLen=" + maskLen + ", numBits=" + numBits);
        int wordIndex = startBit >> 6;
        int bitOffset = startBit & 63;
        if (bitOffset + maskLen <= 64)
        {
            bits[wordIndex] |= mask << bitOffset;
        }
        else
        {
            bits[wordIndex] |= mask << bitOffset;
            bits[wordIndex + 1] |= mask >>> (64 - bitOffset);
        }
    }

    /// <summary>
    /// Sets bits in any order.
    /// </summary>
    internal void Set(ReadOnlySpan<int> indexes)
    {
        // HotSpot reads the field once, .NET for each bit
        long[] all = bits;
        foreach (int index in indexes)
        {
            SetBit(all, index);
        }
    }

    /// <summary>
    /// How many bits lie together in what <see cref="SetInOrder"/> gets, at least, for it to set them by the vector: a quarter as many words.
    /// </summary>
    private const int PerWord = 4;

    /// <summary>
    /// Sets the bits <c>indexes[i] - offset</c>, which are in order. Java sets one after the other, and many go into the word of the one before: the
    /// processor can only read a word again when it has been written.
    /// </summary>
    /// <param name="marks">room that is made when it is needed, and all zero between the calls</param>
    internal void SetInOrder(ReadOnlySpan<int> indexes, int offset, ref byte[] marks)
    {
        if (indexes.IsEmpty)
        {
            return;
        }

        int firstWord = (indexes[0] - offset) >> 6, words = ((indexes[^1] - offset) >> 6) - firstWord + 1;
        if (Vector256.IsHardwareAccelerated && words <= indexes.Length / PerWord && indexes.Length <= 256 && AreWithin(indexes, indexes[0], indexes[^1]))
        {
            SetMarked(indexes, offset + (firstWord << 6), bits.AsSpan(firstWord, words), marks ??= new byte[256 / PerWord * 64]);
            return;
        }

        // Four parts in turn: they are in different words
        int part = indexes.Length / 4;
        ReadOnlySpan<int> second = indexes.Slice(part, part), third = indexes.Slice(2 * part, part), fourth = indexes.Slice(3 * part, part);
        long[] all = bits;
        for (int i = 0; i < second.Length; i++)
        {
            SetBit(all, indexes[i] - offset);
            SetBit(all, second[i] - offset);
            SetBit(all, third[i] - offset);
            SetBit(all, fourth[i] - offset);
        }

        for (int i = 4 * part; i < indexes.Length; i++)
        {
            SetBit(all, indexes[i] - offset);
        }
    }

    /// <summary>
    /// They are, but in a damaged file.
    /// </summary>
    private static bool AreWithin(ReadOnlySpan<int> indexes, int first, int last)
    {
        Vector256<uint> outside = Vector256<uint>.Zero, range = Vector256.Create((uint)(last - first));
        int i = 0;
        for (; i <= indexes.Length - Vector256<int>.Count; i += Vector256<int>.Count)
        {
            outside |= Vector256.GreaterThan((Vector256.Create(indexes.Slice(i)) - Vector256.Create(first)).AsUInt32(), range);
        }

        bool within = outside == Vector256<uint>.Zero;
        for (; i < indexes.Length; i++)
        {
            within &= (uint)(indexes[i] - first) <= (uint)(last - first);
        }

        return within;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void SetBit(long[] bits, int index)
    {
        bits[index >> 6] |= 1L << index;
    }

    /// <summary>
    /// Each bit first gets a byte of its own, which nobody has to read before. Then a vector makes the words.
    /// </summary>
    private static void SetMarked(ReadOnlySpan<int> indexes, int offset, Span<long> words, byte[] marks)
    {
        ref byte mark = ref MemoryMarshal.GetArrayDataReference(marks);
        foreach (int index in indexes)
        {
            Unsafe.Add(ref mark, (nuint)(uint)(index - offset)) = 0xFF;
        }

        for (int i = 0; i < words.Length; i++)
        {
            ref byte ofWord = ref Unsafe.Add(ref mark, i * 64);
            ulong lower = Vector256.LoadUnsafe(ref ofWord).ExtractMostSignificantBits(), upper = Vector256.LoadUnsafe(ref ofWord, 32).ExtractMostSignificantBits();
            Vector256<byte>.Zero.StoreUnsafe(ref ofWord);
            Vector256<byte>.Zero.StoreUnsafe(ref ofWord, 32);
            words[i] |= (long)(lower | upper << 32);
        }
    }

    /// <summary>
    /// Sets the bits that are set in <c>words</c>, the first of which begins at <c>startBit</c>. That may lie before this set, by less than a word, and the
    /// last word may end behind it, as long as no bit is set there.
    /// </summary>
    internal void OrWords(int startBit, ReadOnlySpan<ulong> words)
    {
        long[] bits = this.bits;
        int wordIndex = startBit >> 6;
        int bitOffset = startBit & 63;
        foreach (ulong word in words)
        {
            ulong low = word << bitOffset;
            if (low != 0)
            {
                bits[wordIndex] |= (long)low;
            }

            wordIndex++;
            if (bitOffset != 0 && word >>> (64 - bitOffset) is not 0 and ulong high)
            {
                bits[wordIndex] |= (long)high;
            }
        }
    }

    public override bool GetAndSet(int index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + ", numBits=" + numBits);
        // div 64
        int wordNum = index >> 6;
        long bitmask = 1L << index;
        bool val = (bits[wordNum] & bitmask) != 0;
        bits[wordNum] |= bitmask;
        return val;
    }

    public override void Clear(int index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + ", numBits=" + numBits);
        int wordNum = index >> 6;
        long bitmask = 1L << index;
        bits[wordNum] &= ~bitmask;
    }

    public bool GetAndClear(int index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + ", numBits=" + numBits);
        // div 64
        int wordNum = index >> 6;
        long bitmask = 1L << index;
        bool val = (bits[wordNum] & bitmask) != 0;
        bits[wordNum] &= ~bitmask;
        return val;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override int NextSetBit(int index)
    {
        // HotSpot inlines the whole search, .NET only what has no loop. Mostly the next bit is in the same word.
        long word = bits[index >> 6] >>> index;
        if (word != 0)
        {
            return index + LongUtils.NumberOfTrailingZeros(word);
        }

        // Override with a version that skips the bound check on the result since we know it will not
        // go OOB:
        return NextSetBitInRange(index, numBits);
    }

    public override int NextSetBit(int start, int upperBound)
    {
        int res = NextSetBitInRange(start, upperBound);
        return res < upperBound ? res : DocIdSetIterator.NoMoreDocs;
    }

    public override int NextClearBit(int index)
    {
        int res = NextClearBitInRange(index, numBits);
        // Ghost bits past {@link #length()} read as clear; cap the result like {@link
        // #nextUnsetBit(int, int)}.
        return res < numBits ? res : DocIdSetIterator.NoMoreDocs;
    }

    public override int NextClearBit(int start, int upperBound)
    {
        int res = NextClearBitInRange(start, upperBound);
        return res < upperBound ? res : DocIdSetIterator.NoMoreDocs;
    }

    /// <summary>
    /// Returns the next unset bit in the specified range, but treats `upperBound` as a best-effort
    /// hint rather than a hard requirement. Note that this may return a result that is >= upperBound
    /// in some cases, so callers must add their own check if `upperBound` is a hard requirement.
    /// </summary>
    private int NextClearBitInRange(int start, int upperBound)
    {
        // Depends on the ghost bits being clear!
        if (Asserts.Enabled && !(start >= 0 && start < numBits))
            throw new InvalidOperationException("index=" + start + ", numBits=" + numBits);
        if (Asserts.Enabled && !(start < upperBound))
            throw new InvalidOperationException("index=" + start + ", upperBound=" + upperBound);
        if (Asserts.Enabled && !(upperBound <= numBits))
            throw new InvalidOperationException("upperBound=" + upperBound + ", numBits=" + numBits);
        int i = start >> 6;
        long word = ~(bits[i] >> start);
        if (word != 0)
        {
            return start + LongUtils.NumberOfTrailingZeros(word);
        }

        int limit = upperBound == numBits ? numWords : Bits2words(upperBound);
        while (++i < limit)
        {
            word = ~bits[i];
            if (word != 0)
            {
                return (i << 6) + LongUtils.NumberOfTrailingZeros(word);
            }
        }

        return DocIdSetIterator.NoMoreDocs;
    }

    /// <summary>
    /// Returns the next set bit in the specified range, but treats `upperBound` as a best-effort hint
    /// rather than a hard requirement. Note that this may return a result that is >= upperBound in
    /// some cases, so callers must add their own check if `upperBound` is a hard requirement.
    /// </summary>
    private int NextSetBitInRange(int start, int upperBound)
    {
        // Depends on the ghost bits being clear!
        if (Asserts.Enabled && !(start >= 0 && start < numBits))
            throw new InvalidOperationException("index=" + start + ", numBits=" + numBits);
        if (Asserts.Enabled && !(start < upperBound))
            throw new InvalidOperationException("index=" + start + ", upperBound=" + upperBound);
        if (Asserts.Enabled && !(upperBound <= numBits))
            throw new InvalidOperationException("upperBound=" + upperBound + ", numBits=" + numBits);
        int i = start >> 6;
        // skip all the bits to the right of index
        long word = bits[i] >> start;
        if (word != 0)
        {
            return start + LongUtils.NumberOfTrailingZeros(word);
        }

        int limit = upperBound == numBits ? numWords : Bits2words(upperBound);
        while (++i < limit)
        {
            word = bits[i];
            if (word != 0)
            {
                return (i << 6) + LongUtils.NumberOfTrailingZeros(word);
            }
        }

        return DocIdSetIterator.NoMoreDocs;
    }

    public override int PrevSetBit(int index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + " numBits=" + numBits);
        int i = index >> 6;
        // index within the word
        int subIndex = index & 0x3f;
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

    public override void Or(DocIdSetIterator iter)
    {
        CheckUnpositioned(iter);
        iter.NextDoc();
        iter.IntoBitSet(DocIdSetIterator.NoMoreDocs, this, 0);
    }

    /// <summary>
    /// Read <c>numBits</c> (between 1 and 63) bits from <c>bitSet</c> at <c>from</c>.
    /// </summary>
    private static long ReadNBits(long[] bitSet, int from, int numBits)
    {
        if (Asserts.Enabled && !(numBits > 0 && numBits < (sizeof(long) * 8)))
            throw new InvalidOperationException("numBits>0&&numBits<(sizeof(long) * 8)");
        long bits = bitSet[from >> 6] >>> from;
        int numBitsSoFar = (sizeof(long) * 8) - (from & 0x3F);
        if (numBitsSoFar < numBits)
        {
            bits |= bitSet[(from >> 6) + 1] << -from;
        }

        return bits & ((1L << numBits) - 1);
    }

    // HotSpot makes vectors of the plain loops that Java has here, .NET does not

    private interface IBitwise
    {
        static abstract Vector256<long> Of(Vector256<long> dest, Vector256<long> source);
        static abstract long Of(long dest, long source);
    }

    private readonly struct BitwiseOr : IBitwise
    {
        public static Vector256<long> Of(Vector256<long> dest, Vector256<long> source) => dest | source;
        public static long Of(long dest, long source) => dest | source;
    }

    private readonly struct BitwiseAnd : IBitwise
    {
        public static Vector256<long> Of(Vector256<long> dest, Vector256<long> source) => dest & source;
        public static long Of(long dest, long source) => dest & source;
    }

    private readonly struct BitwiseAndNot : IBitwise
    {
        public static Vector256<long> Of(Vector256<long> dest, Vector256<long> source) => Vector256.AndNot(dest, source);
        public static long Of(long dest, long source) => dest & ~source;
    }

    private readonly struct BitwiseXor : IBitwise
    {
        public static Vector256<long> Of(Vector256<long> dest, Vector256<long> source) => dest ^ source;
        public static long Of(long dest, long source) => dest ^ source;
    }

    private static void Combine<T>(ReadOnlySpan<long> source, Span<long> dest)
        where T : struct, IBitwise
    {
        int i = 0;
        if (Vector256.IsHardwareAccelerated)
        {
            for (; i <= dest.Length - Vector256<long>.Count; i += Vector256<long>.Count)
            {
                T.Of(Vector256.Create((ReadOnlySpan<long>)dest.Slice(i)), Vector256.Create(source.Slice(i))).CopyTo(dest.Slice(i));
            }
        }

        for (; i < dest.Length; i++)
        {
            dest[i] = T.Of(dest[i], source[i]);
        }
    }

    /// <summary>
    /// The words that begin <c>shift</c> bits, 1 to 63, after those of <c>source</c>, which has one more than <c>dest</c>.
    /// </summary>
    private static void CombineShifted<T>(ReadOnlySpan<long> source, int shift, Span<long> dest)
        where T : struct, IBitwise
    {
        int i = 0;
        if (Vector256.IsHardwareAccelerated)
        {
            for (; i <= dest.Length - Vector256<long>.Count; i += Vector256<long>.Count)
            {
                Vector256<long> words = Vector256.Create(source.Slice(i)) >>> shift | Vector256.Create(source.Slice(i + 1)) << (64 - shift);
                T.Of(Vector256.Create((ReadOnlySpan<long>)dest.Slice(i)), words).CopyTo(dest.Slice(i));
            }
        }

        for (; i < dest.Length; i++)
        {
            dest[i] = T.Of(dest[i], source[i] >>> shift | source[i + 1] << -shift);
        }
    }

    private static long BitCount(ReadOnlySpan<long> words)
    {
        // the processor counts the bits of several words at a time, if the sums do not wait for each other
        long count = 0, second = 0, third = 0, fourth = 0;
        for (; words.Length >= 4; words = words.Slice(4))
        {
            count += LongUtils.BitCount(words[0]);
            second += LongUtils.BitCount(words[1]);
            third += LongUtils.BitCount(words[2]);
            fourth += LongUtils.BitCount(words[3]);
        }

        foreach (long word in words)
        {
            count += LongUtils.BitCount(word);
        }

        return count + second + third + fourth;
    }

    /// <summary>
    /// Or <c>length</c> bits starting at <c>sourceFrom</c> from <c>source</c> into <c>dest</c>
    /// starting at <c>destFrom</c>.
    /// </summary>
    public static void OrRange(FixedBitSet source, int sourceFrom, FixedBitSet dest, int destFrom, int length)
    {
        if (Asserts.Enabled && !(length >= 0))
            throw new InvalidOperationException("length>=0");
        Objects.CheckFromIndexSize(sourceFrom, length, source.Length);
        Objects.CheckFromIndexSize(destFrom, length, dest.Length);
        if (length == 0)
        {
            return;
        }

        long[] sourceBits = source.Bits;
        long[] destBits = dest.Bits;
        // First, align `destFrom` with a word start, ie. a multiple of (sizeof(long) * 8) (64)
        if ((destFrom & 0x3F) != 0)
        {
            int numBitsNeeded = Math.Min(-destFrom & 0x3F, length);
            long bits = ReadNBits(sourceBits, sourceFrom, numBitsNeeded) << destFrom;
            destBits[destFrom >> 6] |= bits;
            sourceFrom += numBitsNeeded;
            destFrom += numBitsNeeded;
            length -= numBitsNeeded;
        }

        if (length == 0)
        {
            return;
        }

        if (Asserts.Enabled && !((destFrom & 0x3F) == 0))
            throw new InvalidOperationException("(destFrom&0x3F)==0");
        // Now OR at the word level
        int numFullWords = length >> 6;
        int sourceWordFrom = sourceFrom >> 6;
        int destWordFrom = destFrom >> 6;
        if ((sourceFrom & 0x3F) == 0)
        {
            // sourceFrom and destFrom are both aligned with a long[]
            Combine<BitwiseOr>(sourceBits.AsSpan(sourceWordFrom, numFullWords), destBits.AsSpan(destWordFrom, numFullWords));
        }
        else
        {
            CombineShifted<BitwiseOr>(sourceBits.AsSpan(sourceWordFrom, numFullWords + 1), sourceFrom & 0x3F, destBits.AsSpan(destWordFrom, numFullWords));
        }

        sourceFrom += numFullWords << 6;
        destFrom += numFullWords << 6;
        length -= numFullWords << 6;
        // Finally handle tail bits
        if (length > 0)
        {
            long bits = ReadNBits(sourceBits, sourceFrom, length);
            destBits[destFrom >> 6] |= bits;
        }
    }

    /// <summary>
    /// And <c>length</c> bits starting at <c>sourceFrom</c> from <c>source</c> into <c>dest</c>
    /// starting at <c>destFrom</c>.
    /// </summary>
    public static void AndRange(FixedBitSet source, int sourceFrom, FixedBitSet dest, int destFrom, int length)
    {
        if (Asserts.Enabled && !(length >= 0))
            throw new InvalidOperationException(length.ToString(CultureInfo.InvariantCulture));
        Objects.CheckFromIndexSize(sourceFrom, length, source.Length);
        Objects.CheckFromIndexSize(destFrom, length, dest.Length);
        if (length == 0)
        {
            return;
        }

        long[] sourceBits = source.Bits;
        long[] destBits = dest.Bits;
        // First, align `destFrom` with a word start, ie. a multiple of (sizeof(long) * 8) (64)
        if ((destFrom & 0x3F) != 0)
        {
            int numBitsNeeded = Math.Min(-destFrom & 0x3F, length);
            long bits = ReadNBits(sourceBits, sourceFrom, numBitsNeeded) << destFrom;
            bits |= ~(((1L << numBitsNeeded) - 1) << destFrom);
            destBits[destFrom >> 6] &= bits;
            sourceFrom += numBitsNeeded;
            destFrom += numBitsNeeded;
            length -= numBitsNeeded;
        }

        if (length == 0)
        {
            return;
        }

        if (Asserts.Enabled && !((destFrom & 0x3F) == 0))
            throw new InvalidOperationException("(destFrom&0x3F)==0");
        // Now AND at the word level
        int numFullWords = length >> 6;
        int sourceWordFrom = sourceFrom >> 6;
        int destWordFrom = destFrom >> 6;
        if ((sourceFrom & 0x3F) == 0)
        {
            Combine<BitwiseAnd>(sourceBits.AsSpan(sourceWordFrom, numFullWords), destBits.AsSpan(destWordFrom, numFullWords));
        }
        else
        {
            CombineShifted<BitwiseAnd>(sourceBits.AsSpan(sourceWordFrom, numFullWords + 1), sourceFrom & 0x3F, destBits.AsSpan(destWordFrom, numFullWords));
        }

        sourceFrom += numFullWords << 6;
        destFrom += numFullWords << 6;
        length -= numFullWords << 6;
        // Finally handle tail bits
        if (length > 0)
        {
            long bits = ReadNBits(sourceBits, sourceFrom, length);
            bits |= (~0L << length);
            destBits[destFrom >> 6] &= bits;
        }
    }

    /// <summary>
    /// this = this OR other
    /// </summary>
    public void Or(FixedBitSet other)
    {
        OrRange(other, 0, this, 0, other.Length);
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
        if (Asserts.Enabled && !(otherNumWords <= numWords))
            throw new InvalidOperationException("numWords=" + numWords + ", other.numWords=" + otherNumWords);
        int pos = Math.Min(numWords, otherNumWords);
        Combine<BitwiseXor>(otherBits.AsSpan(0, pos), bits.AsSpan(0, pos));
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
        Combine<BitwiseAnd>(otherArr.AsSpan(0, pos), thisArr.AsSpan(0, pos));

        if (this.numWords > otherNumWords)
        {
            Arrays.Fill(thisArr, otherNumWords, this.numWords, 0L);
        }
    }

    public void AndNot(DocIdSetIterator iter)
    {
        if (BitSetIterator.GetFixedBitSetOrNull(iter) != null)
        {
            CheckUnpositioned(iter);
            FixedBitSet bits = BitSetIterator.GetFixedBitSetOrNull(iter);
            if (Asserts.Enabled && !(bits != null))
                throw new InvalidOperationException("bits!=null");
            AndNot(bits);
        }
        else if (iter is DocBaseBitSetIterator baseIter)
        {
            CheckUnpositioned(iter);
            AndNot(baseIter.DocBase >> 6, baseIter.BitSet);
        }
        else
        {
            CheckUnpositioned(iter);
            for (int doc = iter.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = iter.NextDoc())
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
        Combine<BitwiseAndNot>(otherArr.AsSpan(0, pos), bits.AsSpan(otherOffsetWords, pos));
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
        for (int i = 0; i < count; i += Zeroes.Length)
        {
            int cmpLen = Math.Min(Zeroes.Length, bits.Length - i);
            if (Arrays.Equals(bits, i, i + cmpLen, Zeroes, 0, cmpLen) == false)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Flips a range of bits
    /// </summary>
    /// <param name="startIndex">lower index</param>
    /// <param name="endIndex">one-past the last bit to flip</param>
    public void Flip(int startIndex, int endIndex)
    {
        if (Asserts.Enabled && !(startIndex >= 0 && startIndex < numBits))
            throw new InvalidOperationException("startIndex>=0&&startIndex<numBits");
        if (Asserts.Enabled && !(endIndex >= 0 && endIndex <= numBits))
            throw new InvalidOperationException("endIndex>=0&&endIndex<=numBits");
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
        if (Asserts.Enabled && !(index >= 0 && index < numBits))
            throw new InvalidOperationException("index=" + index + " numBits=" + numBits);
        // div 64
        int wordNum = index >> 6;
        // mod 64 is implicit
        long bitmask = 1L << index;
        bits[wordNum] ^= bitmask;
    }

    /// <summary>
    /// Sets a range of bits
    /// </summary>
    /// <param name="startIndex">lower index</param>
    /// <param name="endIndex">one-past the last bit to set</param>
    public void Set(int startIndex, int endIndex)
    {
        if (Asserts.Enabled && !(startIndex >= 0 && startIndex < numBits))
            throw new InvalidOperationException("startIndex=" + startIndex + ", numBits=" + numBits);
        if (Asserts.Enabled && !(endIndex >= 0 && endIndex <= numBits))
            throw new InvalidOperationException("endIndex=" + endIndex + ", numBits=" + numBits);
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
        Arrays.Fill(bits, startWord + 1, endWord, -1L);
        bits[endWord] |= endmask;
    }

    public override void Clear(int startIndex, int endIndex)
    {
        if (Asserts.Enabled && !(startIndex >= 0 && startIndex < numBits))
            throw new InvalidOperationException("startIndex=" + startIndex + ", numBits=" + numBits);
        if (Asserts.Enabled && !(endIndex >= 0 && endIndex <= numBits))
            throw new InvalidOperationException("endIndex=" + endIndex + ", numBits=" + numBits);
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
        Arrays.Fill(bits, startWord + 1, endWord, 0L);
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

        if (!(o is FixedBitSet other))
        {
            return false;
        }

        if (numBits != other.numBits)
        {
            return false;
        }

        // Depends on the ghost bits being clear!
        return Arrays.Equals(bits, other.bits);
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
        return (int)((h >> 32) ^ h) + unchecked((int)0x98761234);
    }

    /// <summary>
    /// Make a copy of the given bits.
    /// </summary>
    public static FixedBitSet CopyOf(IBits bits)
    {
        if (bits is FixedBits fixedBits)
        {
            // restore the original FixedBitSet
            bits = fixedBits.bitSet;
        }

        if (bits is FixedBitSet fbs)
        {
            return fbs.Clone();
        }
        else
        {
            int length = bits.Length;
            FixedBitSet bitSet = new FixedBitSet(length);
            bitSet.Set(0, length);
            if (bits is ILiveDocs)
            {
                bits.ApplyMask(bitSet, 0);
            }
            else
            {
                // The default Bits#applyMask calls nextSetBit per set bit, which is several times slower
                // than this loop on a fully set bit set.
                for (int i = 0; i < length; ++i)
                {
                    if (bits[i] == false)
                    {
                        bitSet.Clear(i);
                    }
                }
            }

            return bitSet;
        }
    }

    /// <summary>
    /// Convert this instance to read-only <see cref="IBits"/>. This is useful in the case that this <see cref="FixedBitSet"/> is returned as a <see cref="IBits"/> instance, to make sure that consumers may not get
    /// write access back by casting to a <see cref="FixedBitSet"/>. NOTE: Changes to this <see cref="FixedBitSet"/> will be reflected on the returned <see cref="IBits"/>.
    /// </summary>
    public IBits AsReadOnlyBits()
    {
        return new FixedBits(bits, numBits);
    }

    public void ApplyMask(FixedBitSet bitSet, int offset)
    {
        // Note: Some scorers don't track maxDoc and may thus call this method with an offset that is
        // beyond bitSet.length()
        int length = Math.Min(bitSet.Length, Length - offset);
        if (length >= 0)
        {
            AndRange(this, offset, bitSet, 0, length);
        }

        if (length < bitSet.Length && bitSet.NextSetBit(Math.Max(0, length)) != DocIdSetIterator.NoMoreDocs)
        {
            throw new ArgumentException("Some bits are set beyond the end of live docs");
        }
    }

    /// <summary>
    /// For each set bit from <c>from</c> inclusive to <c>to</c> exclusive, add <c>base</c> to the
    /// bit index and call <c>consumer</c> on it. This is internally used by queries that use bit sets
    /// as intermediate representations of their matches.
    /// </summary>
    public void ForEach(int from, int to, int @base, IOIntConsumer consumer)
    {
        Objects.CheckFromToIndex(from, to, Length);
        // First, align `from` with a word start, ie. a multiple of (sizeof(long) * 8) (64)
        if ((from & 0x3F) != 0)
        {
            long bits = this.bits[from >> 6] >>> from;
            int numBitsTilNextWord = -from & 0x3F;
            if (to - from < numBitsTilNextWord)
            {
                // All bits are in a single word
                bits &= (1L << (to - from)) - 1L;
                ForEach(bits, from + @base, consumer);
                return;
            }

            ForEach(bits, from + @base, consumer);
            from += numBitsTilNextWord;
            if (Asserts.Enabled && !((from & 0x3F) == 0))
                throw new InvalidOperationException("(from&0x3F)==0");
        }

        for (int i = from >> 6, end = to >> 6; i < end; ++i)
        {
            ForEach(bits[i], @base + (i << 6), consumer);
        }

        // Now handle remaining bits in the last partial word
        if ((to & 0x3F) != 0)
        {
            long bits = this.bits[to >> 6] & ((1L << to) - 1);
            ForEach(bits, @base + (to & ~0x3F), consumer);
        }
    }

    private static void ForEach(long bits, int @base, IOIntConsumer consumer)
    {
        while (bits != 0L)
        {
            int ntz = LongUtils.NumberOfTrailingZeros(bits);
            consumer(@base + ntz);
            bits ^= 1L << ntz;
        }
    }

    /// <summary>
    /// <para>
    /// Converts set bits in this bitset to an array of document IDs. Only processes bits from index
    /// <c>from</c> (inclusive) to <c>to</c> (exclusive) and returns the number of bits copied.
    /// </para>
    /// <para>
    /// Each set bit's position is converted to a document ID by adding the <c>base</c> value and
    /// stored in the provided <c>array</c>. This method stops when there are no more set bits before
    /// <c>to</c> or when there is no capacity left in the given <c>array</c>, whichever comes first.
    /// </para>
    /// </summary>
    public int IntoArray(int from, int to, int @base, int[] array)
    {
        Objects.CheckFromToIndex(from, to, Length);
        int offset = 0;
        // First, align `from` with a word start, ie. a multiple of (sizeof(long) * 8) (64)
        if ((from & 0x3F) != 0)
        {
            long word = bits[from >> 6] >>> from;
            int numBitsTilNextWord = -from & 0x3F;
            if (to - from < numBitsTilNextWord)
            {
                // All bits are in a single word
                word &= (1L << (to - from)) - 1L;
                return Word2Array(word, from + @base, array, offset);
            }

            offset = Word2Array(word, from + @base, array, offset);
            from += numBitsTilNextWord;
            if (Asserts.Enabled && !((from & 0x3F) == 0))
                throw new InvalidOperationException("(from&0x3F)==0");
        }

        for (int i = from >> 6, end = to >> 6; i < end; ++i)
        {
            long word = bits[i];
            offset = Word2Array(word, @base + (i << 6), array, offset);
        }

        // Now handle remaining bits in the last partial word
        if ((to & 0x3F) != 0)
        {
            long word = bits[to >> 6] & ((1L << to) - 1);
            offset = Word2Array(word, @base + (to & ~0x3F), array, offset);
        }

        return offset;
    }

    private static int Word2Array(long word, int @base, int[] docs, int offset)
    {
        int bitCount = LongUtils.BitCount(word);
        if (Avx2.IsSupported && bitCount >= FewBits && docs.Length - offset >= sizeof(long) * 8 + Vector256<int>.Count)
        {
            return Avx512Vbmi2.IsSupported ? Word2ArrayByVector(word, @base, docs, offset, bitCount) : Word2ArrayByByte((ulong)word, @base, docs, offset);
        }

        if (bitCount >= 32 && docs.Length - offset > bitCount)
        {
            return DenseWord2Array(word, @base, docs, offset);
        }

        int numBitsToCopy = Math.Min(bitCount, docs.Length - offset);
        for (int i = 0; i < numBitsToCopy; i++)
        {
            int ntz = LongUtils.NumberOfTrailingZeros(word);
            docs[offset + i] = @base + ntz;
            word ^= 1L << ntz;
        }

        return offset + numBitsToCopy;
    }

    private const int FewBits = 6;

    // for each byte the places of its bits
    private static readonly byte[] PlacesOfBits = MakePlacesOfBits();

    private static byte[] MakePlacesOfBits()
    {
        byte[] places = new byte[256 * 8];
        for (int b = 0; b < 256; b++)
        {
            for (int bits = b, i = b * 8; bits != 0; bits &= bits - 1)
            {
                places[i++] = (byte)BitOperations.TrailingZeroCount(bits);
            }
        }

        return places;
    }

    /// <summary>
    /// Eight numbers are written for each byte, of which as many count as it has bits. How often a loop over the bits goes round is what the processor
    /// guesses wrong once for every word.
    /// </summary>
    private static int Word2ArrayByByte(ulong word, int @base, int[] docs, int offset)
    {
        ref byte places = ref MemoryMarshal.GetArrayDataReference(PlacesOfBits);
        Vector256<int> bases = Vector256.Create(@base), step = Vector256.Create(8);
        for (int i = 0; i < sizeof(ulong); i++)
        {
            byte bits = (byte)word;
            Vector256<int> eight = Avx2.ConvertToVector256Int32(Vector128.CreateScalarUnsafe(Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref places, bits * 8))).AsByte());
            (eight + bases).CopyTo(docs, offset);
            offset += BitOperations.PopCount((uint)bits);
            bases += step;
            word >>= 8;
        }

        return offset;
    }

    /// <summary>
    /// The same for the whole word: the places of all 64 bits, of which those that are set move together.
    /// </summary>
    private static int Word2ArrayByVector(long word, int @base, int[] docs, int offset, int bitCount)
    {
        Vector512<byte> bit = Vector512.Create(0x8040201008040201UL).AsByte();
        Vector512<byte> byteOfBit = Vector512.Create(
            Vector256.Create(0x0000000000000000UL, 0x0101010101010101UL, 0x0202020202020202UL, 0x0303030303030303UL),
            Vector256.Create(0x0404040404040404UL, 0x0505050505050505UL, 0x0606060606060606UL, 0x0707070707070707UL)).AsByte();
        Vector512<byte> isSet = Vector512.Equals(Avx512BW.Shuffle(Vector512.Create(word).AsByte(), byteOfBit) & bit, bit);
        Vector512<byte> places = Avx512Vbmi2.Compress(Vector512<byte>.Zero, isSet, Vector512<byte>.Indices);
        Vector512<int> bases = Vector512.Create(@base);
        (Avx512F.ConvertToVector512Int32(places.GetLower().GetLower()) + bases).CopyTo(docs, offset);
        (Avx512F.ConvertToVector512Int32(places.GetLower().GetUpper()) + bases).CopyTo(docs, offset + 16);
        if (bitCount > 32)
        {
            (Avx512F.ConvertToVector512Int32(places.GetUpper().GetLower()) + bases).CopyTo(docs, offset + 32);
            (Avx512F.ConvertToVector512Int32(places.GetUpper().GetUpper()) + bases).CopyTo(docs, offset + 48);
        }

        return offset + bitCount;
    }

    private static int DenseWord2Array(long word, int @base, int[] docs, int offset)
    {
        if (Asserts.Enabled && !(docs.Length - offset >= LongUtils.BitCount(word) + 1))
            throw new InvalidOperationException("docs.length-offset>=Long.BitCount(word)+1");
        int lWord = (int)word;
        int hWord = (int)(word >>> 32);
        int offset32 = offset + Integer.BitCount(lWord);
        int hOffset = offset32;
        for (int i = 0; i < 32; i++)
        {
            docs[offset] = @base + i;
            docs[hOffset] = @base + i + 32;
            offset += (lWord >>> i) & 1;
            hOffset += (hWord >>> i) & 1;
        }

        docs[offset32] = @base + 32 + Integer.NumberOfTrailingZeros(hWord);
        return hOffset;
    }

    public new bool this[int index]
    {
        get
        {
            return Get(index);
        }
    }
}
