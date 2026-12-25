using System.Collections;
using Lucene.Util;
using static Lucene.Internal.Hppc.HashContainers;

namespace Lucene.Internal.Hppc;

/// <summary>
/// <para>
/// A hash set of <c>int</c>s, implemented using open addressing with linear probing for
/// collision resolution.
/// </para>
/// <para>
/// Mostly forked and trimmed from com.carrotsearch.hppc.IntHashSet
/// </para>
/// <para>
/// github: https://github.com/carrotsearch/hppc release 0.10.0
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class IntHashSet : IEnumerable<IntCursor>, IAccountable, ICloneable
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(IntHashSet));
    /// <summary>
    /// The hash array holding keys.
    /// </summary>
    public int[] keys;
    /// <summary>
    /// The number of stored keys (assigned key slots), excluding the special "empty" key, if any.
    /// </summary>
    /// <seealso cref="Size()"/>
    /// <remarks>See <c>HasEmptyKey</c></remarks>
    protected int assigned;
    /// <summary>
    /// Mask for slot scans in <c>Keys</c>.
    /// </summary>
    protected int mask;
    /// <summary>
    /// Expand (rehash) <c>Keys</c> when <c>Assigned</c> hits this value.
    /// </summary>
    protected int resizeAt;
    /// <summary>
    /// Special treatment for the "empty slot" key marker.
    /// </summary>
    protected bool hasEmptyKey;
    /// <summary>
    /// The load factor for <c>Keys</c>.
    /// </summary>
    protected double loadFactor;
    /// <summary>
    /// Seed used to ensure the hash iteration order is different from an iteration to another.
    /// </summary>
    protected int iterationSeed;
    /// <summary>
    /// New instance with sane defaults.
    /// </summary>
    public IntHashSet() : this(DEFAULT_EXPECTED_ELEMENTS)
    {
    }

    /// <summary>
    /// New instance with sane defaults.
    /// </summary>
    /// <param name = "expectedElements">The expected number of elements guaranteed not to cause a rehash
    ///     (inclusive).</param>
    public IntHashSet(int expectedElements) : this(expectedElements, DEFAULT_LOAD_FACTOR)
    {
    }

    /// <summary>
    /// New instance with the provided defaults.
    /// </summary>
    /// <param name="expectedElements">The expected number of elements guaranteed not to cause a rehash
    ///     (inclusive).</param>
    /// <param name="loadFactor">The load factor for internal buffers. Insane load factors (zero, full
    ///     capacity) are rejected by <see cref="VerifyLoadFactor(double)"/>.</param>
    public IntHashSet(int expectedElements, double loadFactor)
    {
        this.loadFactor = VerifyLoadFactor(loadFactor);
        iterationSeed = ITERATION_SEED.IncrementAndGet();
        EnsureCapacity(expectedElements);
    }

    /// <summary>
    /// New instance copying elements from another set.
    /// </summary>
    public IntHashSet(IntHashSet set) : this(set.Size())
    {
        AddAll(set);
    }

    /// <summary>
    /// New instance copying elements from another collection.
    /// </summary>
    public IntHashSet(ICollection<int> collection) : this(collection.Count)
    {
        AddAll(collection);
    }

    public virtual bool Add(int key)
    {
        if (key == 0)
        {
            if (Asserts.Enabled && !(keys[mask + 1] == 0))
                throw new InvalidOperationException("((keys[mask+1])==0)");
            bool added = !hasEmptyKey;
            hasEmptyKey = true;
            return added;
        }
        else
        {
            int[] keys = this.keys;
            int mask = this.mask;
            int slot = HashKey(key) & mask;
            int existing;
            while (!((existing = keys[slot]) == 0))
            {
                if (key == existing)
                {
                    return false;
                }

                slot = (slot + 1) & mask;
            }

            if (assigned == resizeAt)
            {
                AllocateThenInsertThenRehash(slot, key);
            }
            else
            {
                keys[slot] = key;
            }

            assigned++;
            return true;
        }
    }

    /// <summary>
    /// Adds all elements from the given list (vararg) to this set.
    /// </summary>
    /// <returns>Returns the number of elements actually added as a result of this call (not previously
    ///     present in the set).</returns>
    public int AddAll(params int[] elements)
    {
        EnsureCapacity(elements.Length);
        int count = 0;
        foreach (int e in elements)
        {
            if (Add(e))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Adds all elements from the given set to this set.
    /// </summary>
    /// <returns>Returns the number of elements actually added as a result of this call (not previously
    ///     present in the set).</returns>
    public virtual int AddAll(IntHashSet set)
    {
        EnsureCapacity(set.Size());
        return AddAll((IEnumerable<IntCursor>)set);
    }

    /// <summary>
    /// Adds all elements from the given iterable to this set.
    /// </summary>
    /// <returns>Returns the number of elements actually added as a result of this call (not previously
    ///     present in the set).</returns>
    public virtual int AddAll(IEnumerable<IntCursor> iterable)
    {
        int count = 0;
        foreach (IntCursor cursor in iterable)
        {
            if (Add(cursor.value))
            {
                count++;
            }
        }

        return count;
    }

    public virtual int AddAll(ICollection<int> collection)
    {
        int count = 0;
        foreach (int element in collection)
        {
            if (Add(element))
            {
                count++;
            }
        }

        return count;
    }

    public virtual int[] ToArray()
    {
        int[] cloned = new int[Size()];
        int j = 0;
        if (hasEmptyKey)
        {
            cloned[j++] = 0;
        }

        int[] keys = this.keys;
        int seed = NextIterationSeed();
        int inc = IterationIncrement(seed);
        for (int i = 0, mask = this.mask, slot = seed & mask; i <= mask; i++, slot = (slot + inc) & mask)
        {
            int existing;
            if (!((existing = keys[slot]) == 0))
            {
                cloned[j++] = existing;
            }
        }

        return cloned;
    }

    /// <summary>
    /// An alias for the (preferred) <see cref="RemoveAll"/>.
    /// </summary>
    public virtual bool Remove(int key)
    {
        if (key == 0)
        {
            bool hadEmptyKey = hasEmptyKey;
            hasEmptyKey = false;
            return hadEmptyKey;
        }
        else
        {
            int[] keys = this.keys;
            int mask = this.mask;
            int slot = HashKey(key) & mask;
            int existing;
            while (!((existing = keys[slot]) == 0))
            {
                if (key == existing)
                {
                    ShiftConflictingKeys(slot);
                    return true;
                }

                slot = (slot + 1) & mask;
            }

            return false;
        }
    }

    /// <summary>
    /// Removes all keys present in a given container.
    /// </summary>
    /// <returns>Returns the number of elements actually removed as a result of this call.</returns>
    public virtual int RemoveAll(IntHashSet other)
    {
        int before = Size();
        if (other.Count() >= Size())
        {
            if (hasEmptyKey && other.Contains(0))
            {
                hasEmptyKey = false;
            }

            int[] keys = this.keys;
            for (int slot = 0, max = this.mask; slot <= max;)
            {
                int existing;
                if (!((existing = keys[slot]) == 0) && other.Contains(existing))
                {
                    // Shift, do not increment slot.
                    ShiftConflictingKeys(slot);
                }
                else
                {
                    slot++;
                }
            }
        }
        else
        {
            foreach (IntCursor c in other)
            {
                Remove(c.value);
            }
        }

        return before - Size();
    }

    public virtual bool Contains(int key)
    {
        if (key == 0)
        {
            return hasEmptyKey;
        }
        else
        {
            int[] keys = this.keys;
            int mask = this.mask;
            int slot = HashKey(key) & mask;
            int existing;
            while (!((existing = keys[slot]) == 0))
            {
                if (key == existing)
                {
                    return true;
                }

                slot = (slot + 1) & mask;
            }

            return false;
        }
    }

    public virtual void Clear()
    {
        assigned = 0;
        hasEmptyKey = false;
        Arrays.Fill(keys, 0);
    }

    public virtual void Release()
    {
        assigned = 0;
        hasEmptyKey = false;
        keys = null;
        EnsureCapacity(DEFAULT_EXPECTED_ELEMENTS);
    }

    public virtual bool IsEmpty()
    {
        return Size() == 0;
    }

    /// <summary>
    /// Ensure this container can hold at least the given number of elements without resizing its
    /// buffers.
    /// </summary>
    /// <param name = "expectedElements">The total number of elements, inclusive.</param>
    public virtual void EnsureCapacity(int expectedElements)
    {
        if (expectedElements > resizeAt || keys == null)
        {
            int[] prevKeys = this.keys;
            AllocateBuffers(MinBufferSize(expectedElements, loadFactor));
            if (prevKeys != null && !IsEmpty())
            {
                Rehash(prevKeys);
            }
        }
    }

    public virtual int Size()
    {
        return assigned + (hasEmptyKey ? 1 : 0);
    }

    public override int GetHashCode()
    {
        int h = hasEmptyKey ? unchecked((int)0xDEADBEEF) : 0;
        int[] keys = this.keys;
        for (int slot = mask; slot >= 0; slot--)
        {
            int existing;
            if (!((existing = keys[slot]) == 0))
            {
                h += BitMixer.Mix(existing);
            }
        }

        return h;
    }

    public override bool Equals(object obj)
    {
        return (this == obj) || (obj != null && GetType() == obj.GetType() && SameKeys(GetType().Cast<IntHashSet>(obj)));
    }

    /// <summary>
    /// Return true if all keys of some other container exist in this container.
    /// </summary>
    private bool SameKeys(IntHashSet other)
    {
        if (other.Count() != Size())
        {
            return false;
        }

        foreach (IntCursor c in other)
        {
            if (!Contains(c.value))
            {
                return false;
            }
        }

        return true;
    }

    public virtual IntHashSet Clone()
    {
        try
        {
            /*  */
            IntHashSet cloned = (IntHashSet)base.MemberwiseClone();
            cloned.keys = (int[])keys.Clone();
            cloned.hasEmptyKey = hasEmptyKey;
            cloned.iterationSeed = ITERATION_SEED.IncrementAndGet();
            return cloned;
        }
        catch (CloneNotSupportedException e)
        {
            throw new Exception(nameof(CloneNotSupportedException), e);
        }
    }

    public virtual IEnumerator<IntCursor> GetEnumerator()
    {
        return new EntryIterator(this);
    }

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(keys);
    }

    /// <summary>
    /// Provides the next iteration seed used to build the iteration starting slot and offset
    /// increment. This method does not need to be synchronized, what matters is that each thread gets
    /// a sequence of varying seeds.
    /// </summary>
    protected virtual int NextIterationSeed()
    {
        return iterationSeed = BitMixer.MixPhi(iterationSeed);
    }

    /// <summary>
    /// An iterator implementation for <see cref="GetEnumerator"/>.
    /// </summary>
    protected sealed class EntryIterator : AbstractIterator<IntCursor>
    {
        private readonly IntCursor cursor;
        private readonly int increment;
        private int index;
        private int slot;
        public EntryIterator(IntHashSet pclass)
        {
            this.pclass = pclass;
            cursor = new IntCursor();
            int seed = this.pclass.NextIterationSeed();
            increment = IterationIncrement(seed);
            slot = seed & this.pclass.mask;
        }

        protected override IntCursor Fetch()
        {
            int mask = this.pclass.mask;
            while (index <= mask)
            {
                int existing;
                index++;
                slot = (slot + increment) & mask;
                if (!((existing = this.pclass.keys[slot]) == 0))
                {
                    cursor.index = slot;
                    cursor.value = existing;
                    return cursor;
                }
            }

            if (index == mask + 1 && this.pclass.hasEmptyKey)
            {
                cursor.index = index++;
                cursor.value = 0;
                return cursor;
            }

            return Done();
        }

        private readonly IntHashSet pclass;
    }

    // Create a set from a variable number of arguments or an array of <code>int</code>. The elements
    // are copied from the argument to the internal buffer.
    /*  */
    /// <summary>
    /// Create a set from a variable number of arguments or an array of <c>int</c>. The elements
    /// are copied from the argument to the internal buffer.
    /// </summary>
    public static IntHashSet From(params int[] elements)
    {
        IntHashSet set = new IntHashSet(elements.Length);
        set.AddAll(elements);
        return set;
    }

    /// <summary>
    /// <para>
    /// Returns a hash code for the given key.
    /// </para>
    /// <para>
    /// The output from this function should evenly distribute keys across the entire integer range.
    /// </para>
    /// </summary>
    protected virtual int HashKey(int key)
    {
        // Handled as a special case (empty slot marker).
        if (Asserts.Enabled && !(!(key == 0)))
            throw new InvalidOperationException("!((key)==0)");
        return BitMixer.MixPhi(key);
    }

    /// <summary>
    /// <para>
    /// Returns a logical "index" of a given key that can be used to speed up follow-up logic in
    /// certain scenarios (conditional logic).
    /// </para>
    /// <para>
    /// The semantics of "indexes" are not strictly defined. Indexes may (and typically won't be)
    /// contiguous.
    /// </para>
    /// <para>
    /// The index is valid only between modifications (it will not be affected by read-only
    /// operations).
    /// </para>
    /// </summary>
    /// <param name="key">The key to locate in the set.</param>
    /// <returns>A non-negative value of the logical "index" of the key in the set or a negative value
    ///     if the key did not exist.</returns>
    /// <seealso cref="IndexExists"/>
    /// <seealso cref="IndexGet"/>
    /// <seealso cref="IndexInsert"/>
    /// <seealso cref="IndexReplace"/>
    public virtual int IndexOf(int key)
    {
        int mask = this.mask;
        if (key == 0)
        {
            return hasEmptyKey ? mask + 1 : ~(mask + 1);
        }
        else
        {
            int[] keys = this.keys;
            int slot = HashKey(key) & mask;
            int existing;
            while (!((existing = keys[slot]) == 0))
            {
                if (key == existing)
                {
                    return slot;
                }

                slot = (slot + 1) & mask;
            }

            return ~slot;
        }
    }

    /// <param name="index">The index of a given key, as returned from <see cref="IndexOf"/>.</param>
    /// <returns>Returns <c>true</c> if the index corresponds to an existing key or false
    ///     otherwise. This is equivalent to checking whether the index is a positive value (existing
    ///     keys) or a negative value (non-existing keys).</returns>
    /// <seealso cref="IndexOf"/>
    public virtual bool IndexExists(int index)
    {
        if (Asserts.Enabled && !(index < 0 || index <= mask || (index == mask + 1 && hasEmptyKey)))
            throw new InvalidOperationException("index<0||index<=mask||(index==mask+1&&hasEmptyKey)");
        return index >= 0;
    }

    /// <summary>
    /// Returns the exact value of the existing key. This method makes sense for sets of objects which
    /// define custom key-equality relationship.
    /// </summary>
    /// <param name="index">The index of an existing key.</param>
    /// <returns>Returns the equivalent key currently stored in the set.</returns>
    /// <exception cref="InvalidOperationException">If assertions are enabled and the index does not correspond to an
    ///     existing key.</exception>
    /// <seealso cref="IndexOf"/>
    public virtual int IndexGet(int index)
    {
        if (Asserts.Enabled && !(index >= 0))
            throw new InvalidOperationException("The index must point at an existing key.");
        if (Asserts.Enabled && !(index <= mask || (index == mask + 1 && hasEmptyKey)))
            throw new InvalidOperationException("index<=mask||(index==mask+1&&hasEmptyKey)");
        return keys[index];
    }

    /// <summary>
    /// Replaces the existing equivalent key with the given one and returns any previous value stored
    /// for that key.
    /// </summary>
    /// <param name="index">The index of an existing key.</param>
    /// <param name="equivalentKey">The key to put in the set as a replacement. Must be equivalent to the key
    ///     currently stored at the provided index.</param>
    /// <returns>Returns the previous key stored in the set.</returns>
    /// <exception cref="InvalidOperationException">If assertions are enabled and the index does not correspond to an
    ///     existing key.</exception>
    /// <seealso cref="IndexOf"/>
    public virtual int IndexReplace(int index, int equivalentKey)
    {
        if (Asserts.Enabled && !(index >= 0))
            throw new InvalidOperationException("The index must point at an existing key.");
        if (Asserts.Enabled && !(index <= mask || (index == mask + 1 && hasEmptyKey)))
            throw new InvalidOperationException("index<=mask||(index==mask+1&&hasEmptyKey)");
        if (Asserts.Enabled && !(keys[index] == equivalentKey))
            throw new InvalidOperationException("((keys[index])==(equivalentKey))");
        int previousValue = keys[index];
        keys[index] = equivalentKey;
        return previousValue;
    }

    /// <summary>
    /// Inserts a key for an index that is not present in the set. This method may help in avoiding
    /// double recalculation of the key's hash.
    /// </summary>
    /// <param name="index">The index of a previously non-existing key, as returned from <see cref="IndexOf"/>.</param>
    /// <exception cref="InvalidOperationException">If assertions are enabled and the index does not correspond to an
    ///     existing key.</exception>
    /// <seealso cref="IndexOf"/>
    public virtual void IndexInsert(int index, int key)
    {
        if (Asserts.Enabled && !(index < 0))
            throw new InvalidOperationException("The index must not point at an existing key.");
        index = ~index;
        if (key == 0)
        {
            if (Asserts.Enabled && !(index == mask + 1))
                throw new InvalidOperationException("index==mask+1");
            if (Asserts.Enabled && !(keys[index] == 0))
                throw new InvalidOperationException("((keys[index])==0)");
            hasEmptyKey = true;
        }
        else
        {
            if (Asserts.Enabled && !(keys[index] == 0))
                throw new InvalidOperationException("((keys[index])==0)");
            if (assigned == resizeAt)
            {
                AllocateThenInsertThenRehash(index, key);
            }
            else
            {
                keys[index] = key;
            }

            assigned++;
        }
    }

    /// <summary>
    /// Removes a key at an index previously acquired from <see cref="IndexOf"/>.
    /// </summary>
    /// <param name="index">The index of the key to remove, as returned from <see cref="IndexOf"/>.</param>
    /// <exception cref="InvalidOperationException">If assertions are enabled and the index does not correspond to an
    ///     existing key.</exception>
    /// <seealso cref="IndexOf"/>
    public virtual void IndexRemove(int index)
    {
        if (Asserts.Enabled && !(index >= 0))
            throw new InvalidOperationException("The index must point at an existing key.");
        if (Asserts.Enabled && !(index <= mask || (index == mask + 1 && hasEmptyKey)))
            throw new InvalidOperationException("index<=mask||(index==mask+1&&hasEmptyKey)");
        if (index > mask)
        {
            hasEmptyKey = false;
        }
        else
        {
            ShiftConflictingKeys(index);
        }
    }

    /// <summary>
    /// Validate load factor range and return it. Override and suppress if you need insane load
    /// factors.
    /// </summary>
    protected virtual double VerifyLoadFactor(double loadFactor)
    {
        CheckLoadFactor(loadFactor, MIN_LOAD_FACTOR, MAX_LOAD_FACTOR);
        return loadFactor;
    }

    /// <summary>
    /// Rehash from old buffers to new buffers.
    /// </summary>
    protected virtual void Rehash(int[] fromKeys)
    {
        if (Asserts.Enabled && !HashContainers.CheckPowerOfTwo(fromKeys.Length - 1))
            throw new InvalidOperationException("HashContainers.CheckPowerOfTwo(fromKeys.length-1)");
        // Rehash all stored keys into the new buffers.
        int[] keys = this.keys;
        int mask = this.mask;
        int existing;
        for (int i = fromKeys.Length - 1; --i >= 0;)
        {
            if (!((existing = fromKeys[i]) == 0))
            {
                int slot = HashKey(existing) & mask;
                while (!(keys[slot] == 0))
                {
                    slot = (slot + 1) & mask;
                }

                keys[slot] = existing;
            }
        }
    }

    /// <summary>
    /// Allocate new internal buffers. This method attempts to allocate and assign internal buffers
    /// atomically (either allocations succeed or not).
    /// </summary>
    protected virtual void AllocateBuffers(int arraySize)
    {
        if (Asserts.Enabled && !(Integer.BitCount(arraySize) == 1))
            throw new InvalidOperationException("Integer.BitCount(arraySize)==1");
        // Ensure no change is done if we hit an OOM.
        int[] prevKeys = this.keys;
        try
        {
            int emptyElementSlot = 1;
            this.keys = (new int[arraySize + emptyElementSlot]);
        }
        catch (OutOfMemoryException e)
        {
            this.keys = prevKeys;
            throw new BufferAllocationException("Not enough memory to allocate buffers for rehashing: %,d -> %,d", e, this.keys == null ? 0 : Size(), arraySize);
        }

        this.resizeAt = ExpandAtCount(arraySize, loadFactor);
        this.mask = arraySize - 1;
    }

    /// <summary>
    /// <para>
    /// This method is invoked when there is a new key to be inserted into the buffer but there is not
    /// enough empty slots to do so.
    /// </para>
    /// <para>
    /// New buffers are allocated. If this succeeds, we know we can proceed with rehashing so we
    /// assign the pending element to the previous buffer (possibly violating the invariant of having
    /// at least one empty slot) and rehash all keys, substituting new buffers at the end.
    /// </para>
    /// </summary>
    protected virtual void AllocateThenInsertThenRehash(int slot, int pendingKey)
    {
        if (Asserts.Enabled && !(assigned == resizeAt && (keys[slot] == 0) && !(pendingKey == 0)))
            throw new InvalidOperationException("assigned==resizeAt&&((keys[slot])==0)&&!((pendingKey)==0)");
        // Try to allocate new buffers first. If we OOM, we leave in a consistent state.
        int[] prevKeys = this.keys;
        AllocateBuffers(NextBufferSize(mask + 1, Size(), loadFactor));
        if (Asserts.Enabled && !(this.keys.Length > prevKeys.Length))
            throw new InvalidOperationException("this.keys.length>prevKeys.length");
        // We have succeeded at allocating new data so insert the pending key/value at
        // the free slot in the old arrays before rehashing.
        prevKeys[slot] = pendingKey;
        // Rehash old keys, including the pending key.
        Rehash(prevKeys);
    }

    /// <summary>
    /// Shift all the slot-conflicting keys allocated to (and including) <c>slot</c>.
    /// </summary>
    protected virtual void ShiftConflictingKeys(int gapSlot)
    {
        int[] keys = this.keys;
        int mask = this.mask;
        // Perform shifts of conflicting keys to fill in the gap.
        int distance = 0;
        while (true)
        {
            int slot = (gapSlot + (++distance)) & mask;
            int existing = keys[slot];
            if (existing == 0)
            {
                break;
            }

            int idealSlot = HashKey(existing);
            int shift = (slot - idealSlot) & mask;
            if (shift >= distance)
            {
                // Entry at this position was originally at or before the gap slot.
                // Move the conflict-shifted entry to the gap's position and repeat the procedure
                // for any entries to the right of the current position, treating it
                // as the new gap.
                keys[gapSlot] = existing;
                gapSlot = slot;
                distance = 0;
            }
        }

        // Mark the last found gap slot without a conflict as empty.
        keys[gapSlot] = 0;
        assigned--;
    }

    object ICloneable.Clone()
    {
        return Clone();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
