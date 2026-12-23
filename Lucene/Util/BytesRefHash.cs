using static Lucene.Util.ByteBlockPool;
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
using System.Globalization;

namespace Lucene.Util;
public sealed class BytesRefHash : Accountable
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(BytesRefHash)) + RamUsageEstimator.primitiveSizes[typeof(long)];
    public static readonly int DEFAULT_CAPACITY = 16;
    // the following fields are needed by comparator,
    // so package private to prevent access$-methods:
    internal readonly BytesRefBlockPool pool;
    internal int[] bytesStart;
    private int hashSize;
    private int hashHalfSize;
    private int hashMask;
    // This mask is used to extract the high bits from a hashcode
    private int highMask;
    private int count;
    private int lastCount = -1;
    /// <summary>
    /// The <code>ids</code> array serves a dual purpose:
    /// 
    /// <ol>
    ///   <li>When the value is <code>-1</code>, it indicates an empty slot in the hash table.
    ///   <li>When the value is not <code>-1</code>, it stores:
    ///       <ul>
    ///         <li>The actual index into the <code>bytesStart</code> array (low bits, masked by <code>
    ///             hashMask</code>).
    ///         <li>The high bits of the original hashcode (high bits, masked by <code>highMask</code>
    ///             ).
    ///       </ul>
    /// </ol>
    /// 
    /// <p>This "trick" allows us to store both the index and part of the hashcode in a single int,
    /// which speeds up hash collisions by quickly rejecting non-matching entries without having to
    /// compare the actual byte values. During lookups, we can immediately check if the high bits match
    /// before doing the more expensive byte comparison.
    /// 
    /// <p><b>Example:</b>
    /// 
    /// <ul>
    ///   <li>hashSize = 16, therefore <code>hashMask = 15</code> (<code>0x0000000F</code>)
    ///   <li><code>highMask = ~hashMask = 0xFFFFFFF0</code>
    /// </ul>
    /// 
    /// <p>When storing the value 7 with hashcode <code>0x12345678</code>:
    /// 
    /// <ul>
    ///   <li>The low bits (index) are 7 (<code>0x00000007</code>)
    ///   <li>The high bits of hashcode are <code>0x12345670</code>
    ///   <li>The stored value becomes: <code>0x12345677</code>
    /// </ul>
    /// 
    /// <p><b>During lookup:</b>
    /// 
    /// <ol>
    ///   <li>We compute the hashcode and find the slot.
    ///   <li>We extract the stored value's high bits (<code>& highMask</code>).
    ///   <li>If they match the lookup hashcode's high bits, we proceed to comparing actual bytes.
    ///   <li>Otherwise, we immediately know it's not a match and continue probing.
    /// </ol>
    /// 
    /// <p>This significantly improves performance for hash lookups, especially with many collisions.
    /// </summary>
    private int[] ids;
    private readonly Lucene.Util.BytesRefHash.BytesStartArray bytesStartArray;
    private readonly Counter bytesUsed;
    /// <summary>
    /// Creates a new {@link BytesRefHash} with a {@link ByteBlockPool} using a {@link
    /// DirectAllocator}.
    /// </summary>
    public BytesRefHash() : this(new ByteBlockPool(new DirectAllocator()))
    {
    }

    /// <summary>
    /// Creates a new {@link BytesRefHash}
    /// </summary>
    public BytesRefHash(ByteBlockPool pool) : this(pool, DEFAULT_CAPACITY, new Lucene.Util.BytesRefHash.DirectBytesStartArray(DEFAULT_CAPACITY))
    {
    }

    /// <summary>
    /// Creates a new {@link BytesRefHash}
    /// </summary>
    public BytesRefHash(ByteBlockPool pool, int capacity, Lucene.Util.BytesRefHash.BytesStartArray bytesStartArray)
    {
        if (capacity <= 0)
        {
            throw new ArgumentException("capacity must be greater than 0");
        }

        if (BitUtil.IsZeroOrPowerOfTwo(capacity) == false)
        {
            throw new ArgumentException("capacity must be a power of two, got " + capacity);
        }

        hashSize = capacity;
        hashHalfSize = hashSize >> 1;
        hashMask = hashSize - 1;
        highMask = ~hashMask;
        this.pool = new BytesRefBlockPool(pool);
        ids = new int[hashSize];
        DummyArrays.Fill(ids, -1);
        this.bytesStartArray = bytesStartArray;
        bytesStart = bytesStartArray.Init();
        Counter bytesUsed = bytesStartArray.BytesUsed();
        this.bytesUsed = bytesUsed == null ? Counter.NewCounter() : bytesUsed;
        this.bytesUsed.AddAndGet(hashSize * (long)(sizeof(int)));
    }

    /// <summary>
    /// Returns the number of {@link BytesRef} values in this {@link BytesRefHash}.
    /// </summary>
    /// <returns>the number of {@link BytesRef} values in this {@link BytesRefHash}.</returns>
    public int Size()
    {
        return count;
    }

    /// <summary>
    /// Populates and returns a {@link BytesRef} with the bytes for the given bytesID.
    /// 
    /// <p>Note: the given bytesID must be a positive integer less than the current size ({@link
    /// #size()})
    /// </summary>
    /// <param name = "bytesID">the id</param>
    /// <param name = "ref">the {@link BytesRef} to populate</param>
    /// <returns>the given BytesRef instance populated with the bytes for the given bytesID</returns>
    public BytesRef Get(int bytesID, BytesRef @ref)
    {
        if (!(bytesStart != null))
            throw new InvalidOperationException("bytesStart is null - not initialized");
        if (!(bytesID < bytesStart.Length))
            throw new InvalidOperationException("bytesID exceeds byteStart len: " + bytesStart.Length);
        pool.FillBytesRef(@ref, bytesStart[bytesID]);
        return @ref;
    }

    /// <summary>
    /// Returns the ids array in arbitrary order. Valid ids start at offset of 0 and end at a limit of
    /// {@link #size()} - 1
    /// 
    /// <p>Note: This is a destructive operation. {@link #clear()} must be called in order to reuse
    /// this {@link BytesRefHash} instance.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public int[] Compact()
    {
        if (!(bytesStart != null))
            throw new InvalidOperationException("bytesStart is null - not initialized");
        // id is the sequence number when bytes added to the pool
        for (int i = 0; i < count; i++)
        {
            ids[i] = i;
        }

        DummyArrays.Fill(ids, count, hashSize, -1);
        lastCount = count;
        return ids;
    }

    /// <summary>
    /// Returns the values array sorted by the referenced byte values.
    /// 
    /// <p>Note: This is a destructive operation. {@link #clear()} must be called in order to reuse
    /// this {@link BytesRefHash} instance.
    /// </summary>
    public int[] Sort()
    {
        int[] compact = Compact();
        if (!(count * 2 <= compact.Length))
            throw new InvalidOperationException("We need load factor <= 0.5f to speed up this sort");
        int tmpOffset = count;
        new AnonymousStringSorter(BytesRefComparator.NATURAL, this, compact, tmpOffset).Sort(0, count);
        DummyArrays.Fill(compact, tmpOffset, compact.Length, -1);
        return compact;
    }

    private sealed class AnonymousMSBStringRadixSorter : StringSorter.MSBStringRadixSorter
    {
        private int k;
        private readonly int[] compact;
        private readonly int tmpOffset;

        public AnonymousMSBStringRadixSorter(BytesRefComparator cmp, int[] compact, int tmpOffset, AnonymousStringSorter aclass) : base(cmp, aclass)
        {
            this.compact = compact;
            this.tmpOffset = tmpOffset;
        }
        protected override void BuildHistogram(int prefixCommonBucket, int prefixCommonLen, int from, int to, int k, int[] histogram)
        {
            this.k = k;
            histogram[prefixCommonBucket] = prefixCommonLen;
            DummyArrays.Fill(compact, tmpOffset + from - prefixCommonLen, tmpOffset + from, prefixCommonBucket);
            for (int i = from; i < to; ++i)
            {
                int b = GetBucket(i, k);
                compact[tmpOffset + i] = b;
                histogram[b]++;
            }
        }

        protected override bool ShouldFallback(int from, int to, int l)
        {
            // We lower the fallback threshold because the bucket cache speeds up the reorder
            return to - from <= LENGTH_THRESHOLD / 2 || l >= LEVEL_THRESHOLD;
        }

        private void SwapBucketCache(int i, int j)
        {
            Swap(i, j);
            int tmp = compact[tmpOffset + i];
            compact[tmpOffset + i] = compact[tmpOffset + j];
            compact[tmpOffset + j] = tmp;
        }

        protected override void Reorder(int from, int to, int[] startOffsets, int[] endOffsets, int k)
        {
            if (!(this.k == k))
                throw new InvalidOperationException("this.k==k");
            for (int i = 0; i < HISTOGRAM_SIZE; ++i)
            {
                int limit = endOffsets[i];
                for (int h1 = startOffsets[i]; h1 < limit; h1 = startOffsets[i])
                {
                    int b = compact[tmpOffset + from + h1];
                    int h2 = startOffsets[b]++;
                    SwapBucketCache(from + h1, from + h2);
                }
            }
        }
    }

    private sealed class AnonymousStringSorter : StringSorter
    {
        protected override Lucene.Util.Sorter RadixSorter(BytesRefComparator cmp)
        {
            return new AnonymousMSBStringRadixSorter(cmp, compact, tmpOffset, this);
        }

        protected override void Swap(int i, int j)
        {
            int tmp = compact[i];
            compact[i] = compact[j];
            compact[j] = tmp;
        }

        protected override void Get(BytesRefBuilder builder, BytesRef result, int i)
        {
            this.pclass.pool.FillBytesRef(result, this.pclass.bytesStart[compact[i]]);
        }

        private readonly System.Collections.Generic.IComparer<Lucene.Util.BytesRef> cmp;
        private readonly BytesRefHash pclass;
        private readonly int[] compact;
        private readonly int tmpOffset;

        public AnonymousStringSorter(System.Collections.Generic.IComparer<Lucene.Util.BytesRef> cmp, BytesRefHash pclass, int[] compact, int tmpOffset) : base(cmp)
        {
            this.pclass = pclass;
            this.compact = compact;
            this.tmpOffset = tmpOffset;
        }
    }

    private bool Shrink(int targetSize)
    {
        // Cannot use ArrayUtil.shrink because we require power
        // of 2:
        int newSize = hashSize;
        while (newSize >= 8 && newSize / 4 > targetSize)
        {
            newSize /= 2;
        }

        if (newSize != hashSize)
        {
            bytesUsed.AddAndGet(sizeof(int) * (long)(-(hashSize - newSize)));
            hashSize = newSize;
            ids = new int[hashSize];
            DummyArrays.Fill(ids, -1);
            hashHalfSize = newSize / 2;
            hashMask = newSize - 1;
            highMask = ~hashMask;
            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// Clears the {@link BytesRef} which maps to the given {@link BytesRef}
    /// </summary>
    public void Clear(bool resetPool)
    {
        lastCount = count;
        count = 0;
        if (resetPool)
        {
            pool.Reset();
        }

        bytesStart = bytesStartArray.Clear();
        if (lastCount != -1 && Shrink(lastCount))
        {
            // shrink clears the hash entries
            return;
        }

        DummyArrays.Fill(ids, -1);
    }

    public void Clear()
    {
        Clear(true);
    }

    /// <summary>
    /// Closes the BytesRefHash and releases all internally used memory
    /// </summary>
    public void Dispose()
    {
        Clear(true);
        ids = null;
        bytesUsed.AddAndGet(sizeof(int) * (long)(-hashSize));
    }

    /// <summary>
    /// Adds a new {@link BytesRef}
    /// </summary>
    /// <param name = "bytes">the bytes to hash</param>
    /// <returns>the id the given bytes are hashed if there was no mapping for the given bytes,
    ///     otherwise <code>(-(id)-1)</code>. This guarantees that the return value will always be
    ///     &gt;= 0 if the given bytes haven't been hashed before.</returns>
    /// <exception cref = "MaxBytesLengthExceededException">if the given bytes are {@code > 2 +} {@link
    ///     ByteBlockPool#BYTE_BLOCK_SIZE}</exception>
    public int Add(BytesRef bytes)
    {
        if (!(bytesStart != null))
            throw new InvalidOperationException("bytesStart is null - not initialized");
        int hashcode = DoHash(bytes.bytes, bytes.offset, bytes.length);
        // final position
        int hashPos = FindHash(bytes, hashcode);
        int e = ids[hashPos];
        if (e == -1)
        {
            // new entry
            if (count >= bytesStart.Length)
            {
                bytesStart = bytesStartArray.Grow();
                if (!(count < bytesStart.Length + 1))
                    throw new InvalidOperationException("count: " + count + " len: " + bytesStart.Length);
            }

            bytesStart[count] = pool.AddBytesRef(bytes);
            e = count++;
            if (!(ids[hashPos] == -1))
                throw new InvalidOperationException("ids[hashPos]==-1");
            ids[hashPos] = e | (hashcode & highMask);
            if (count == hashHalfSize)
            {
                Rehash(2 * hashSize, true);
            }

            return e;
        }

        e = e & hashMask;
        return -(e + 1);
    }

    /// <summary>
    /// Returns the id of the given {@link BytesRef}.
    /// </summary>
    /// <param name = "bytes">the bytes to look for</param>
    /// <returns>the id of the given bytes, or {@code -1} if there is no mapping for the given bytes.</returns>
    public int Find(BytesRef bytes)
    {
        int hashcode = DoHash(bytes.bytes, bytes.offset, bytes.length);
        int id = ids[FindHash(bytes, hashcode)];
        return id == -1 ? -1 : id & hashMask;
    }

    private int FindHash(BytesRef bytes, int hashcode)
    {
        if (!(bytesStart != null))
            throw new InvalidOperationException("bytesStart is null - not initialized");
        if (!(hashcode == DoHash(bytes.bytes, bytes.offset, bytes.length)))
            throw new InvalidOperationException("hashcode==DoHash(bytes.bytes,bytes.offset,bytes.length)");
        int code = hashcode;
        // final position
        int hashPos = code & hashMask;
        int e = ids[hashPos];
        int highBits = hashcode & highMask;
        // Conflict; use linear probe to find an open slot
        // (see LUCENE-5604):
        while (e != -1 && ((e & highMask) != highBits || pool.Equals(bytesStart[e & hashMask], bytes) == false))
        {
            code++;
            hashPos = code & hashMask;
            e = ids[hashPos];
        }

        return hashPos;
    }

    /// <summary>
    /// Adds a "arbitrary" int offset instead of a BytesRef term. This is used in the indexer to hold
    /// the hash for term vectors, because they do not redundantly store the byte[] term directly and
    /// instead reference the byte[] term already stored by the postings BytesRefHash. See add(int
    /// textStart) in TermsHashPerField.
    /// </summary>
    public int AddByPoolOffset(int offset)
    {
        if (!(bytesStart != null))
            throw new InvalidOperationException("bytesStart is null - not initialized");
        // final position
        int code = offset;
        int hashPos = offset & hashMask;
        int e = ids[hashPos];
        // Conflict; use linear probe to find an open slot
        // (see LUCENE-5604):
        while (e != -1 && bytesStart[e] != offset)
        {
            code++;
            hashPos = code & hashMask;
            e = ids[hashPos];
        }

        if (e == -1)
        {
            // new entry
            if (count >= bytesStart.Length)
            {
                bytesStart = bytesStartArray.Grow();
                if (!(count < bytesStart.Length + 1))
                    throw new InvalidOperationException("count: " + count + " len: " + bytesStart.Length);
            }

            e = count++;
            bytesStart[e] = offset;
            if (!(ids[hashPos] == -1))
                throw new InvalidOperationException("ids[hashPos]==-1");
            ids[hashPos] = e;
            if (count == hashHalfSize)
            {
                Rehash(2 * hashSize, false);
            }

            return e;
        }

        return -(e + 1);
    }

    /// <summary>
    /// Called when hash is too small ({@code > 50%} occupied) or too large ({@code < 2 0 % } occupied ) .
    /// </summary>
    private void Rehash(int newSize, bool hashOnData)
    {
        int newMask = newSize - 1;
        int newHighMask = ~newMask;
        bytesUsed.AddAndGet(sizeof(int) * (long)((newSize - ids.Length)));
        ids = new int[newSize];
        DummyArrays.Fill(ids, -1);
        // rebuild ids from terms in pool pointed by bytesStart
        for (int id = 0; id < count; id++)
        {
            int hashcode;
            int code;
            if (hashOnData)
            {
                hashcode = code = pool.Hash(bytesStart[id]);
            }
            else
            {
                code = bytesStart[id];
                hashcode = 0;
            }

            int hashPos = code & newMask;
            if (!(hashPos >= 0))
                throw new InvalidOperationException("hashPos>=0");
            // Conflict; use linear probe to find an open slot
            // (see LUCENE-5604):
            while (ids[hashPos] != -1)
            {
                code++;
                hashPos = code & newMask;
            }

            ids[hashPos] = id | (hashcode & newHighMask);
        }

        hashMask = newMask;
        highMask = newHighMask;
        hashSize = newSize;
        hashHalfSize = newSize / 2;
    }

    // TODO: maybe use long?  But our keys are typically short...
    internal static int DoHash(byte[] bytes, int offset, int length)
    {
        return StringHelper.Murmurhash3_x86_32(bytes, offset, length, StringHelper.GOOD_FAST_HASH_SEED);
    }

    /// <summary>
    /// reinitializes the {@link BytesRefHash} after a previous {@link #clear()} call. If {@link
    /// #clear()} has not been called previously this method has no effect.
    /// </summary>
    public void Reinit()
    {
        if (bytesStart == null)
        {
            bytesStart = bytesStartArray.Init();
        }

        if (ids == null)
        {
            ids = new int[hashSize];
            bytesUsed.AddAndGet(sizeof(int) * (long)(hashSize));
        }
    }

    /// <summary>
    /// Returns the bytesStart offset into the internally used {@link ByteBlockPool} for the given
    /// bytesID
    /// </summary>
    /// <param name = "bytesID">the id to look up</param>
    /// <returns>the bytesStart offset into the internally used {@link ByteBlockPool} for the given id</returns>
    public int ByteStart(int bytesID)
    {
        if (!(bytesStart != null))
            throw new InvalidOperationException("bytesStart is null - not initialized");
        if (!(bytesID >= 0 && bytesID < count))
            throw new InvalidOperationException(Convert.ToString(bytesID, CultureInfo.InvariantCulture));
        return bytesStart[bytesID];
    }

    public long RamBytesUsed()
    {
        long size = BASE_RAM_BYTES + RamUsageEstimator.SizeOfObject(bytesStart) + RamUsageEstimator.SizeOfObject(ids) + RamUsageEstimator.SizeOfObject(pool);
        return size;
    }

    /// <summary>
    /// Thrown if a {@link BytesRef} exceeds the {@link BytesRefHash} limit of {@link
    /// ByteBlockPool#BYTE_BLOCK_SIZE}-2.
    /// </summary>
    public class MaxBytesLengthExceededException : Exception
    {
        internal MaxBytesLengthExceededException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// Manages allocation of the per-term addresses.
    /// </summary>
    public abstract class BytesStartArray
    {
        /// <summary>
        /// Initializes the BytesStartArray. This call will allocate memory
        /// </summary>
        /// <returns>the initialized bytes start array</returns>
        public abstract int[] Init();
        /// <summary>
        /// Grows the {@link BytesStartArray}
        /// </summary>
        /// <returns>the grown array</returns>
        public abstract int[] Grow();
        /// <summary>
        /// clears the {@link BytesStartArray} and returns the cleared instance.
        /// </summary>
        /// <returns>the cleared instance, this might be <code>null</code></returns>
        public abstract int[] Clear();
        /// <summary>
        /// A {@link Counter} reference holding the number of bytes used by this {@link BytesStartArray}.
        /// The {@link BytesRefHash} uses this reference to track it memory usage
        /// </summary>
        /// <returns>a {@link AtomicLong} reference holding the number of bytes used by this {@link
        ///     BytesStartArray}.</returns>
        public abstract Counter BytesUsed();
    }

    /// <summary>
    /// A simple {@link BytesStartArray} that tracks memory allocation using a private {@link Counter}
    /// instance.
    /// </summary>
    public class DirectBytesStartArray : Lucene.Util.BytesRefHash.BytesStartArray
    {
        protected readonly int initSize;
        private int[] bytesStart;
        private readonly Counter bytesUsed;
        public DirectBytesStartArray(int initSize, Counter counter)
        {
            this.bytesUsed = counter;
            this.initSize = initSize;
        }

        public DirectBytesStartArray(int initSize) : this(initSize, Counter.NewCounter())
        {
        }

        public override int[] Clear()
        {
            return bytesStart = null;
        }

        public override int[] Grow()
        {
            if (!(bytesStart != null))
                throw new InvalidOperationException("bytesStart!=null");
            return bytesStart = ArrayUtil.Grow(bytesStart, bytesStart.Length + 1);
        }

        public override int[] Init()
        {
            return bytesStart = new int[ArrayUtil.Oversize(initSize, sizeof(int))];
        }

        public override Counter BytesUsed()
        {
            return bytesUsed;
        }
    }
}