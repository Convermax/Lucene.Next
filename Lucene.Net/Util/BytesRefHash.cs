using static Org.Apache.Lucene.Util.ByteBlockPool;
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
    private int count;
    private int lastCount = -1;
    private int[] ids;
    private readonly Org.Apache.Lucene.Util.BytesRefHash.BytesStartArray bytesStartArray;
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
    public BytesRefHash(ByteBlockPool pool) : this(pool, DEFAULT_CAPACITY, new Org.Apache.Lucene.Util.BytesRefHash.DirectBytesStartArray(DEFAULT_CAPACITY))
    {
    }

    /// <summary>
    /// Creates a new {@link BytesRefHash}
    /// </summary>
    public BytesRefHash(ByteBlockPool pool, int capacity, Org.Apache.Lucene.Util.BytesRefHash.BytesStartArray bytesStartArray)
    {
        hashSize = capacity;
        hashHalfSize = hashSize >> 1;
        hashMask = hashSize - 1;
        this.pool = new BytesRefBlockPool(pool);
        ids = new int[hashSize];
        DummyArrays.Fill(ids, -1);
        this.bytesStartArray = bytesStartArray;
        bytesStart = bytesStartArray.Init();
        Counter bytesUsed = bytesStartArray.BytesUsed();
        this.bytesUsed = bytesUsed == null ? Counter.NewCounter() : bytesUsed;
        bytesUsed.AddAndGet(hashSize * (long)(sizeof(int)));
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
            Debug.Fail("bytesStart is null - not initialized");
        if (!(bytesID < bytesStart.Length))
            Debug.Fail("bytesID exceeds byteStart len: " + bytesStart.Length);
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
            Debug.Fail("bytesStart is null - not initialized");
        int upto = 0;
        for (int i = 0; i < hashSize; i++)
        {
            if (ids[i] != -1)
            {
                if (upto < i)
                {
                    ids[upto] = ids[i];
                    ids[i] = -1;
                }

                upto++;
            }
        }

        if (!(upto == count))
            Debug.Fail("upto==count");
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
            Debug.Fail("We need load factor <= 0.5f to speed up this sort");
        int tmpOffset = count;
        new AnonymousStringSorter(BytesRefComparator.NATURAL, this, compact).Sort(0, count);
        DummyArrays.Fill(compact, tmpOffset, compact.Length, -1);
        return compact;
    }

    private sealed class AnonymousMSBStringRadixSorter : MSBStringRadixSorter
    {
        private int k;
        protected void BuildHistogram(int prefixCommonBucket, int prefixCommonLen, int from, int to, int k, int[] histogram)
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

        protected bool ShouldFallback(int from, int to, int l)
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

        protected void Reorder(int from, int to, int[] startOffsets, int[] endOffsets, int k)
        {
            if (!(this.k == k))
                Debug.Fail("this.k==k");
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
        protected override Org.Apache.Lucene.Index.Sorter RadixSorter(BytesRefComparator cmp)
        {
            return new AnonymousMSBStringRadixSorter(cmp);
        }

        protected void Swap(int i, int j)
        {
            int tmp = compact[i];
            compact[i] = compact[j];
            compact[j] = tmp;
        }

        protected override void Get(BytesRefBuilder builder, BytesRef result, int i)
        {
            this.pclass.pool.FillBytesRef(result, this.pclass.bytesStart[compact[i]]);
        }

        private readonly System.Collections.Generic.IComparer<Org.Apache.Lucene.Util.BytesRef> cmp;
        private readonly BytesRefHash pclass;
        private readonly int[] compact;
        public AnonymousStringSorter(System.Collections.Generic.IComparer<Org.Apache.Lucene.Util.BytesRef> cmp, BytesRefHash pclass, int[] compact) : base(cmp)
        {
            this.pclass = pclass;
            this.compact = compact;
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
            Debug.Fail("Bytesstart is null - not initialized");
        // final position
        int hashPos = FindHash(bytes);
        int e = ids[hashPos];
        if (e == -1)
        {
            // new entry
            if (count >= bytesStart.Length)
            {
                bytesStart = bytesStartArray.Grow();
                if (!(count < bytesStart.Length + 1))
                    Debug.Fail("count: " + count + " len: " + bytesStart.Length);
            }

            bytesStart[count] = pool.AddBytesRef(bytes);
            e = count++;
            if (!(ids[hashPos] == -1))
                Debug.Fail("ids[hashPos]==-1");
            ids[hashPos] = e;
            if (count == hashHalfSize)
            {
                Rehash(2 * hashSize, true);
            }

            return e;
        }

        return -(e + 1);
    }

    /// <summary>
    /// Returns the id of the given {@link BytesRef}.
    /// </summary>
    /// <param name = "bytes">the bytes to look for</param>
    /// <returns>the id of the given bytes, or {@code -1} if there is no mapping for the given bytes.</returns>
    public int Find(BytesRef bytes)
    {
        return ids[FindHash(bytes)];
    }

    private int FindHash(BytesRef bytes)
    {
        if (!(bytesStart != null))
            Debug.Fail("bytesStart is null - not initialized");
        int code = DoHash(bytes.bytes, bytes.offset, bytes.length);
        // final position
        int hashPos = code & hashMask;
        int e = ids[hashPos];
        if (e != -1 && pool.Equals(bytesStart[e], bytes) == false)
        {
            // Conflict; use linear probe to find an open slot
            // (see LUCENE-5604):
            do
            {
                code++;
                hashPos = code & hashMask;
                e = ids[hashPos];
            }
            while (e != -1 && pool.Equals(bytesStart[e], bytes) == false);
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
            Debug.Fail("Bytesstart is null - not initialized");
        // final position
        int code = offset;
        int hashPos = offset & hashMask;
        int e = ids[hashPos];
        if (e != -1 && bytesStart[e] != offset)
        {
            // Conflict; use linear probe to find an open slot
            // (see LUCENE-5604):
            do
            {
                code++;
                hashPos = code & hashMask;
                e = ids[hashPos];
            }
            while (e != -1 && bytesStart[e] != offset);
        }

        if (e == -1)
        {
            // new entry
            if (count >= bytesStart.Length)
            {
                bytesStart = bytesStartArray.Grow();
                if (!(count < bytesStart.Length + 1))
                    Debug.Fail("count: " + count + " len: " + bytesStart.Length);
            }

            e = count++;
            bytesStart[e] = offset;
            if (!(ids[hashPos] == -1))
                Debug.Fail("ids[hashPos]==-1");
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
        bytesUsed.AddAndGet(sizeof(int) * (long)(newSize));
        int[] newHash = new int[newSize];
        DummyArrays.Fill(newHash, -1);
        for (int i = 0; i < hashSize; i++)
        {
            int e0 = ids[i];
            if (e0 != -1)
            {
                int code;
                if (hashOnData)
                {
                    code = pool.Hash(bytesStart[e0]);
                }
                else
                {
                    code = bytesStart[e0];
                }

                int hashPos = code & newMask;
                if (!(hashPos >= 0))
                    Debug.Fail("hashPos>=0");
                if (newHash[hashPos] != -1)
                {
                    // Conflict; use linear probe to find an open slot
                    // (see LUCENE-5604):
                    do
                    {
                        code++;
                        hashPos = code & newMask;
                    }
                    while (newHash[hashPos] != -1);
                }

                newHash[hashPos] = e0;
            }
        }

        hashMask = newMask;
        bytesUsed.AddAndGet(sizeof(int) * (long)(-ids.Length));
        ids = newHash;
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
            Debug.Fail("bytesStart is null - not initialized");
        if (!(bytesID >= 0 && bytesID < count))
            Debug.Fail(bytesID);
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
    public class DirectBytesStartArray : Org.Apache.Lucene.Util.BytesRefHash.BytesStartArray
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
                Debug.Fail("bytesStart!=null");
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