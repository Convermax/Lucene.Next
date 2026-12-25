using System.Globalization;
using static Lucene.Util.ByteBlockPool;

namespace Lucene.Util;

/// <summary>
/// <para>
/// <see cref="BytesRefHash"/> is a special purpose hash-map like data-structure optimized for <see cref="BytesRef"/> instances. BytesRefHash maintains mappings of byte arrays to ids
/// (Map&lt;BytesRef,int&gt;) storing the hashed bytes efficiently in continuous storage. The mapping
/// to the id is encapsulated inside <see cref="BytesRefHash"/> and is guaranteed to be increased for each
/// added <see cref="BytesRef"/>.
/// </para>
/// <para>
/// Note: The maximum capacity <see cref="BytesRef"/> instance passed to <c>Add(BytesRef)</c> must not
/// be longer than <see cref="ByteBlockPool.BYTE_BLOCK_SIZE"/>-2. The internal storage is limited to 2GB
/// total byte storage.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class BytesRefHash : IAccountable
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
    /// <summary>
    /// <para>
    /// The <c>ids</c> array serves a dual purpose:
    /// </para>
    /// <list type="number">
    /// <item><description>When the value is <c>-1</c>, it indicates an empty slot in the hash table.</description></item>
    /// <item><description>When the value is not <c>-1</c>, it stores:
    ///       <list type="bullet">
    /// <item><description>The actual index into the <c>bytesStart</c> array (low bits, masked by <c>hashMask</c>).</description></item>
    /// <item><description>The high bits of the original hashcode (high bits, masked by <c>highMask</c>
    ///             ).</description></item>
    /// </list>
    /// <para>
    /// </para></description></item>
    /// </list>
    ///
    /// <para>
    /// This "trick" allows us to store both the index and part of the hashcode in a single int,
    /// which speeds up hash collisions by quickly rejecting non-matching entries without having to
    /// compare the actual byte values. During lookups, we can immediately check if the high bits match
    /// before doing the more expensive byte comparison.
    /// </para>
    /// <para>
    /// <b>Example:</b>
    /// </para>
    /// <list type="bullet">
    /// <item><description>hashSize = 16, therefore <c>hashMask = 15</c> (<c>0x0000000F</c>)</description></item>
    /// <item><description><c>highMask = ~hashMask = 0xFFFFFFF0</c></description></item>
    /// </list>
    /// <para>
    /// When storing the value 7 with hashcode <c>0x12345678</c>:
    /// </para>
    /// <list type="bullet">
    /// <item><description>The low bits (index) are 7 (<c>0x00000007</c>)</description></item>
    /// <item><description>The high bits of hashcode are <c>0x12345670</c></description></item>
    /// <item><description>The stored value becomes: <c>0x12345677</c></description></item>
    /// </list>
    /// <para>
    /// <b>During lookup:</b>
    /// </para>
    /// <list type="number">
    /// <item><description>We compute the hashcode and find the slot.</description></item>
    /// <item><description>We extract the stored value's high bits (<c>&amp; highMask</c>).</description></item>
    /// <item><description>If they match the lookup hashcode's high bits, we proceed to comparing actual bytes.</description></item>
    /// <item><description>Otherwise, we immediately know it's not a match and continue probing.</description></item>
    /// </list>
    /// <para>
    /// This significantly improves performance for hash lookups, especially with many collisions.
    /// </para>
    /// </summary>
    private int[] ids;
    private readonly BytesRefHash.BytesStartArray bytesStartArray;
    private readonly Counter bytesUsed;
    /// <summary>
    /// Creates a new <see cref="Lucene.Util.BytesRefHash"/> with a <see cref="ByteBlockPool"/> using a <see cref="DirectAllocator"/>.
    /// </summary>
    public BytesRefHash() : this(new ByteBlockPool(new DirectAllocator()))
    {
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Util.BytesRefHash"/>
    /// </summary>
    public BytesRefHash(ByteBlockPool pool) : this(pool, DEFAULT_CAPACITY, new BytesRefHash.DirectBytesStartArray(DEFAULT_CAPACITY))
    {
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Util.BytesRefHash"/>
    /// </summary>
    public BytesRefHash(ByteBlockPool pool, int capacity, BytesRefHash.BytesStartArray bytesStartArray)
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
        Arrays.Fill(ids, -1);
        this.bytesStartArray = bytesStartArray;
        bytesStart = bytesStartArray.Init();
        Counter bytesUsed = bytesStartArray.BytesUsed();
        this.bytesUsed = bytesUsed == null ? Counter.NewCounter() : bytesUsed;
        this.bytesUsed.AddAndGet(hashSize * (long)sizeof(int));
    }

    /// <summary>
    /// Returns the number of <see cref="BytesRef"/> values in this <see cref="Lucene.Util.BytesRefHash"/>.
    /// </summary>
    /// <returns>the number of <see cref="BytesRef"/> values in this <see cref="Lucene.Util.BytesRefHash"/>.</returns>
    public int Size()
    {
        return count;
    }

    /// <summary>
    /// <para>
    /// Populates and returns a <see cref="BytesRef"/> with the bytes for the given bytesID.
    /// </para>
    /// <para>
    /// Note: the given bytesID must be a non-negative integer less than the current size (<see cref="Size()"/>)
    /// </para>
    /// </summary>
    /// <param name="bytesID">the id</param>
    /// <param name="ref">the <see cref="BytesRef"/> to populate</param>
    /// <returns>the given BytesRef instance populated with the bytes for the given bytesID</returns>
    public BytesRef Get(int bytesID, BytesRef @ref)
    {
        if (Asserts.Enabled && !(bytesStart != null))
            throw new InvalidOperationException("bytesStart is null - not initialized");
        if (Asserts.Enabled && !(bytesID < bytesStart.Length))
            throw new InvalidOperationException("bytesID exceeds byteStart len: " + bytesStart.Length);
        pool.FillBytesRef(@ref, bytesStart[bytesID]);
        return @ref;
    }

    /// <summary>
    /// <para>
    /// Returns the ids array in arbitrary order. Valid ids start at offset of 0 and end at a limit of
    /// <see cref="Size()"/> - 1
    /// </para>
    /// <para>
    /// Note: This is a destructive operation. <see cref="Clear()"/> must be called in order to reuse
    /// this <see cref="Lucene.Util.BytesRefHash"/> instance.
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public int[] Compact()
    {
        if (Asserts.Enabled && !(bytesStart != null))
            throw new InvalidOperationException("bytesStart is null - not initialized");
        // id is the sequence number when bytes added to the pool
        for (int i = 0; i < count; i++)
        {
            ids[i] = i;
        }

        Arrays.Fill(ids, count, hashSize, -1);
        return ids;
    }

    /// <summary>
    /// <para>
    /// Returns the values array sorted by the referenced byte values.
    /// </para>
    /// <para>
    /// Note: This is a destructive operation. <see cref="Clear()"/> must be called in order to reuse
    /// this <see cref="Lucene.Util.BytesRefHash"/> instance.
    /// </para>
    /// </summary>
    public int[] Sort()
    {
        int[] compact = Compact();
        if (Asserts.Enabled && !(count * 2 <= compact.Length))
            throw new InvalidOperationException("We need load factor <= 0.5f to speed up this sort");
        int tmpOffset = count;
        new AnonymousStringSorter(BytesRefComparator.NATURAL, this, compact, tmpOffset).Sort(0, count);
        Arrays.Fill(compact, tmpOffset, compact.Length, -1);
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
            Arrays.Fill(compact, tmpOffset + from - prefixCommonLen, tmpOffset + from, prefixCommonBucket);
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
            if (Asserts.Enabled && !(this.k == k))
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
        protected override Sorter RadixSorter(BytesRefComparator cmp)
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

        private readonly BytesRefHash pclass;
        private readonly int[] compact;
        private readonly int tmpOffset;

        public AnonymousStringSorter(IComparer<BytesRef> cmp, BytesRefHash pclass, int[] compact, int tmpOffset) : base(cmp)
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
            bytesUsed.AddAndGet(sizeof(int) * (long)-(hashSize - newSize));
            hashSize = newSize;
            ids = new int[hashSize];
            Arrays.Fill(ids, -1);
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
    /// Clears the <see cref="BytesRef"/> which maps to the given <see cref="BytesRef"/>
    /// </summary>
    public void Clear(bool resetPool)
    {
        if (resetPool)
        {
            pool.Reset();
        }

        bytesStart = bytesStartArray.Clear();
        bool shrunk = Shrink(count);
        count = 0;
        if (shrunk == false)
        {
            // shrink already cleared the hash entries; otherwise clear them here
            Arrays.Fill(ids, -1);
        }
    }

    public void Clear()
    {
        Clear(true);
    }

    /// <summary>
    /// Adds a new <see cref="BytesRef"/>
    /// </summary>
    /// <param name="bytes">the bytes to hash</param>
    /// <returns>the id the given bytes are hashed if there was no mapping for the given bytes,
    ///     otherwise <c>(-(id)-1)</c>. This guarantees that the return value will always be
    ///     &gt;= 0 if the given bytes haven't been hashed before.</returns>
    /// <exception cref="MaxBytesLengthExceededException">if the given bytes are <c>&gt; 2 +</c> <see cref="ByteBlockPool.BYTE_BLOCK_SIZE"/></exception>
    public int Add(BytesRef bytes)
    {
        if (Asserts.Enabled && !(bytesStart != null))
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
                if (Asserts.Enabled && !(count < bytesStart.Length + 1))
                    throw new InvalidOperationException("count: " + count + " len: " + bytesStart.Length);
            }

            bytesStart[count] = pool.AddBytesRef(bytes);
            e = count++;
            if (Asserts.Enabled && !(ids[hashPos] == -1))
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
    /// Returns the id of the given <see cref="BytesRef"/>.
    /// </summary>
    /// <param name="bytes">the bytes to look for</param>
    /// <returns>the id of the given bytes, or <c>-1</c> if there is no mapping for the given bytes.</returns>
    public int Find(BytesRef bytes)
    {
        int hashcode = DoHash(bytes.bytes, bytes.offset, bytes.length);
        int id = ids[FindHash(bytes, hashcode)];
        return id == -1 ? -1 : id & hashMask;
    }

    private int FindHash(BytesRef bytes, int hashcode)
    {
        if (Asserts.Enabled && !(bytesStart != null))
            throw new InvalidOperationException("bytesStart is null - not initialized");
        if (Asserts.Enabled && !(hashcode == DoHash(bytes.bytes, bytes.offset, bytes.length)))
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
        if (Asserts.Enabled && !(bytesStart != null))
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
                if (Asserts.Enabled && !(count < bytesStart.Length + 1))
                    throw new InvalidOperationException("count: " + count + " len: " + bytesStart.Length);
            }

            e = count++;
            bytesStart[e] = offset;
            if (Asserts.Enabled && !(ids[hashPos] == -1))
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
    /// Called when hash reaches <c>50%</c> occupancy.
    /// </summary>
    private void Rehash(int newSize, bool hashOnData)
    {
        int newMask = newSize - 1;
        int newHighMask = ~newMask;
        bytesUsed.AddAndGet(sizeof(int) * (long)(newSize - ids.Length));
        ids = new int[newSize];
        Arrays.Fill(ids, -1);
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
            if (Asserts.Enabled && !(hashPos >= 0))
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
    /// reinitializes the <see cref="Lucene.Util.BytesRefHash"/> after a previous <see cref="Clear()"/> call. If <see cref="Clear()"/> has not been called previously this method has no effect.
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
            bytesUsed.AddAndGet(sizeof(int) * (long)hashSize);
        }
    }

    /// <summary>
    /// Returns the bytesStart offset into the internally used <see cref="ByteBlockPool"/> for the given
    /// bytesID
    /// </summary>
    /// <param name="bytesID">the id to look up</param>
    /// <returns>the bytesStart offset into the internally used <see cref="ByteBlockPool"/> for the given id</returns>
    public int ByteStart(int bytesID)
    {
        if (Asserts.Enabled && !(bytesStart != null))
            throw new InvalidOperationException("bytesStart is null - not initialized");
        if (Asserts.Enabled && !(bytesID >= 0 && bytesID < count))
            throw new InvalidOperationException(Convert.ToString(bytesID, CultureInfo.InvariantCulture));
        return bytesStart[bytesID];
    }

    public long RamBytesUsed()
    {
        long size = BASE_RAM_BYTES + RamUsageEstimator.SizeOfObject(bytesStart) + RamUsageEstimator.SizeOfObject(ids) + RamUsageEstimator.SizeOfObject(pool);
        return size;
    }

    /// <summary>
    /// Thrown if a <see cref="BytesRef"/> exceeds the <see cref="Lucene.Util.BytesRefHash"/> limit of <see cref="ByteBlockPool.BYTE_BLOCK_SIZE"/>-2.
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
        /// Grows the <see cref="Lucene.Util.BytesRefHash.BytesStartArray"/>
        /// </summary>
        /// <returns>the grown array</returns>
        public abstract int[] Grow();
        /// <summary>
        /// clears the <see cref="Lucene.Util.BytesRefHash.BytesStartArray"/> and returns the cleared instance.
        /// </summary>
        /// <returns>the cleared instance, this might be <c>null</c></returns>
        public abstract int[] Clear();
        /// <summary>
        /// A <see cref="Counter"/> reference holding the number of bytes used by this <see cref="Lucene.Util.BytesRefHash.BytesStartArray"/>.
        /// The <see cref="BytesRefHash"/> uses this reference to track it memory usage
        /// </summary>
        /// <returns>a <see cref="AtomicInt64"/> reference holding the number of bytes used by this <see cref="Lucene.Util.BytesRefHash.BytesStartArray"/>.</returns>
        public abstract Counter BytesUsed();
    }

    /// <summary>
    /// A simple <see cref="BytesStartArray"/> that tracks memory allocation using a private <see cref="Counter"/>
    /// instance.
    /// </summary>
    public class DirectBytesStartArray : BytesRefHash.BytesStartArray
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
            if (Asserts.Enabled && !(bytesStart != null))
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
