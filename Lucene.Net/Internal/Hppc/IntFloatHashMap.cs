using Lucene.Util;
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

namespace Lucene.Internal.Hppc;
public class IntFloatHashMap : IEnumerable<IntFloatHashMap.IntFloatCursor>, Accountable, ICloneable
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(IntFloatHashMap));
    /// <summary>
    /// The array holding keys.
    /// </summary>
    public int[] keys;
    /// <summary>
    /// The array holding values.
    /// </summary>
    public float[] values;
    /// <summary>
    /// The number of stored keys (assigned key slots), excluding the special "empty" key, if any (use
    /// {@link #size()} instead).
    /// </summary>
    /// <remarks>@see#size()</remarks>
    protected int assigned;
    /// <summary>
    /// Mask for slot scans in {@link #keys}.
    /// </summary>
    protected int mask;
    /// <summary>
    /// Expand (rehash) {@link #keys} when {@link #assigned} hits this value.
    /// </summary>
    protected int resizeAt;
    /// <summary>
    /// Special treatment for the "empty slot" key marker.
    /// </summary>
    protected bool hasEmptyKey;
    /// <summary>
    /// The load factor for {@link #keys}.
    /// </summary>
    protected double loadFactor;
    /// <summary>
    /// Seed used to ensure the hash iteration order is different from an iteration to another.
    /// </summary>
    protected int iterationSeed;
    /// <summary>
    /// New instance with sane defaults.
    /// </summary>
    public IntFloatHashMap() : this(HashContainers.DEFAULT_EXPECTED_ELEMENTS)
    {
    }

    /// <summary>
    /// New instance with sane defaults.
    /// </summary>
    /// <param name = "expectedElements">The expected number of elements guaranteed not to cause buffer
    ///     expansion (inclusive).</param>
    public IntFloatHashMap(int expectedElements) : this(expectedElements, HashContainers.DEFAULT_LOAD_FACTOR)
    {
    }

    /// <summary>
    /// New instance with the provided defaults.
    /// </summary>
    /// <param name = "expectedElements">The expected number of elements guaranteed not to cause a rehash
    ///     (inclusive).</param>
    /// <param name = "loadFactor">The load factor for internal buffers. Insane load factors (zero, full
    ///     capacity) are rejected by {@link #verifyLoadFactor(double)}.</param>
    public IntFloatHashMap(int expectedElements, double loadFactor)
    {
        this.loadFactor = VerifyLoadFactor(loadFactor);
        iterationSeed = HashContainers.ITERATION_SEED.IncrementAndGet();
        EnsureCapacity(expectedElements);
    }

    /// <summary>
    /// Create a hash map from all key-value pairs of another map.
    /// </summary>
    public IntFloatHashMap(IntFloatHashMap map) : this(map.Size())
    {
        PutAll(map);
    }

    public virtual float Put(int key, float value)
    {
        if (!(assigned < mask + 1))
            Debug.Fail("assigned<mask+1");
        int mask = this.mask;
        if (((key) == 0))
        {
            float previousValue = hasEmptyKey ? values[mask + 1] : 0;
            hasEmptyKey = true;
            values[mask + 1] = value;
            return previousValue;
        }
        else
        {
            int[] keys = this.keys;
            int slot = HashKey(key) & mask;
            int existing;
            while (!((existing = keys[slot]) == 0))
            {
                if (((existing) == (key)))
                {
                    float previousValue = values[slot];
                    values[slot] = value;
                    return previousValue;
                }

                slot = (slot + 1) & mask;
            }

            if (assigned == resizeAt)
            {
                AllocateThenInsertThenRehash(slot, key, value);
            }
            else
            {
                keys[slot] = key;
                values[slot] = value;
            }

            assigned++;
            return 0;
        }
    }

    public virtual int PutAll(IEnumerable<IntFloatCursor> iterable)
    {
        int count = Size();
        foreach (IntFloatCursor c in iterable)
        {
            Put(c.key, c.value);
        }

        return Size() - count;
    }

    /// <summary>
    /// <a href="http://trove4j.sourceforge.net">Trove</a>-inspired API method. An equivalent of the
    /// following code:
    /// 
    /// <pre>
    /// if (!map.containsKey(key)) map.put(value);
    /// </pre>
    /// </summary>
    /// <param name = "key">The key of the value to check.</param>
    /// <param name = "value">The value to put if <code>key</code> does not exist.</param>
    /// <returns><code>true</code> if <code>key</code> did not exist and <code>value</code> was placed
    ///     in the map.</returns>
    public virtual bool PutIfAbsent(int key, float value)
    {
        int keyIndex = IndexOf(key);
        if (!IndexExists(keyIndex))
        {
            IndexInsert(keyIndex, key, value);
            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// If <code>key</code> exists, <code>putValue</code> is inserted into the map, otherwise any
    /// existing value is incremented by <code>additionValue</code>.
    /// </summary>
    /// <param name = "key">The key of the value to adjust.</param>
    /// <param name = "putValue">The value to put if <code>key</code> does not exist.</param>
    /// <param name = "incrementValue">The value to add to the existing value if <code>key</code> exists.</param>
    /// <returns>Returns the current value associated with <code>key</code> (after changes).</returns>
    public virtual float PutOrAdd(int key, float putValue, float incrementValue)
    {
        if (!(assigned < mask + 1))
            Debug.Fail("assigned<mask+1");
        int keyIndex = IndexOf(key);
        if (IndexExists(keyIndex))
        {
            putValue = values[keyIndex] + incrementValue;
            IndexReplace(keyIndex, putValue);
        }
        else
        {
            IndexInsert(keyIndex, key, putValue);
        }

        return putValue;
    }

    /// <summary>
    /// Adds <code>incrementValue</code> to any existing value for the given <code>key</code> or
    /// inserts <code>incrementValue</code> if <code>key</code> did not previously exist.
    /// </summary>
    /// <param name = "key">The key of the value to adjust.</param>
    /// <param name = "incrementValue">The value to put or add to the existing value if <code>key</code> exists.</param>
    /// <returns>Returns the current value associated with <code>key</code> (after changes).</returns>
    public virtual float AddTo(int key, float incrementValue)
    {
        return PutOrAdd(key, incrementValue, incrementValue);
    }

    public virtual float Remove(int key)
    {
        int mask = this.mask;
        if (((key) == 0))
        {
            if (!hasEmptyKey)
            {
                return 0;
            }

            hasEmptyKey = false;
            float previousValue = values[mask + 1];
            values[mask + 1] = 0;
            return previousValue;
        }
        else
        {
            int[] keys = this.keys;
            int slot = HashKey(key) & mask;
            int existing;
            while (!((existing = keys[slot]) == 0))
            {
                if (((existing) == (key)))
                {
                    float previousValue = values[slot];
                    ShiftConflictingKeys(slot);
                    return previousValue;
                }

                slot = (slot + 1) & mask;
            }

            return 0;
        }
    }

    public virtual float Get(int key)
    {
        if (((key) == 0))
        {
            return hasEmptyKey ? values[mask + 1] : 0;
        }
        else
        {
            int[] keys = this.keys;
            int mask = this.mask;
            int slot = HashKey(key) & mask;
            int existing;
            while (!((existing = keys[slot]) == 0))
            {
                if (((existing) == (key)))
                {
                    return values[slot];
                }

                slot = (slot + 1) & mask;
            }

            return 0;
        }
    }

    public virtual float GetOrDefault(int key, float defaultValue)
    {
        if (((key) == 0))
        {
            return hasEmptyKey ? values[mask + 1] : defaultValue;
        }
        else
        {
            int[] keys = this.keys;
            int mask = this.mask;
            int slot = HashKey(key) & mask;
            int existing;
            while (!((existing = keys[slot]) == 0))
            {
                if (((existing) == (key)))
                {
                    return values[slot];
                }

                slot = (slot + 1) & mask;
            }

            return defaultValue;
        }
    }

    public virtual bool ContainsKey(int key)
    {
        if (((key) == 0))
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
                if (((existing) == (key)))
                {
                    return true;
                }

                slot = (slot + 1) & mask;
            }

            return false;
        }
    }

    public virtual int IndexOf(int key)
    {
        int mask = this.mask;
        if (((key) == 0))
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
                if (((existing) == (key)))
                {
                    return slot;
                }

                slot = (slot + 1) & mask;
            }

            return ~slot;
        }
    }

    public virtual bool IndexExists(int index)
    {
        if (!(index < 0 || index <= mask || (index == mask + 1 && hasEmptyKey)))
            Debug.Fail("index<0||index<=mask||(index==mask+1&&hasEmptyKey)");
        return index >= 0;
    }

    public virtual float IndexGet(int index)
    {
        if (!(index >= 0))
            Debug.Fail("The index must point at an existing key.");
        if (!(index <= mask || (index == mask + 1 && hasEmptyKey)))
            Debug.Fail("index<=mask||(index==mask+1&&hasEmptyKey)");
        return values[index];
    }

    public virtual float IndexReplace(int index, float newValue)
    {
        if (!(index >= 0))
            Debug.Fail("The index must point at an existing key.");
        if (!(index <= mask || (index == mask + 1 && hasEmptyKey)))
            Debug.Fail("index<=mask||(index==mask+1&&hasEmptyKey)");
        float previousValue = values[index];
        values[index] = newValue;
        return previousValue;
    }

    public virtual void IndexInsert(int index, int key, float value)
    {
        if (!(index < 0))
            Debug.Fail("The index must not point at an existing key.");
        index = ~index;
        if (((key) == 0))
        {
            if (!(index == mask + 1))
                Debug.Fail("index==mask+1");
            values[index] = value;
            hasEmptyKey = true;
        }
        else
        {
            if (!(((keys[index]) == 0)))
                Debug.Fail("((keys[index])==0)");
            if (assigned == resizeAt)
            {
                AllocateThenInsertThenRehash(index, key, value);
            }
            else
            {
                keys[index] = key;
                values[index] = value;
            }

            assigned++;
        }
    }

    public virtual float IndexRemove(int index)
    {
        if (!(index >= 0))
            Debug.Fail("The index must point at an existing key.");
        if (!(index <= mask || (index == mask + 1 && hasEmptyKey)))
            Debug.Fail("index<=mask||(index==mask+1&&hasEmptyKey)");
        float previousValue = values[index];
        if (index > mask)
        {
            if (!(index == mask + 1))
                Debug.Fail("index==mask+1");
            hasEmptyKey = false;
            values[index] = 0;
        }
        else
        {
            ShiftConflictingKeys(index);
        }

        return previousValue;
    }

    public virtual void Clear()
    {
        assigned = 0;
        hasEmptyKey = false;
        DummyArrays.Fill(keys, 0); /*  */
    }

    public virtual void Release()
    {
        assigned = 0;
        hasEmptyKey = false;
        keys = null;
        values = null;
        EnsureCapacity(HashContainers.DEFAULT_EXPECTED_ELEMENTS);
    }

    public virtual int Size()
    {
        return assigned + (hasEmptyKey ? 1 : 0);
    }

    public virtual bool IsEmpty()
    {
        return Size() == 0;
    }

    public override int GetHashCode()
    {
        int h = hasEmptyKey ? unchecked((int) 0xDEADBEEF) : 0;
        foreach (IntFloatCursor c in this)
        {
            h += BitMixer.Mix(c.key) + BitMixer.Mix(c.value);
        }

        return h;
    }

    public override bool Equals(object obj)
    {
        return (this == obj) || (obj != null && GetType() == obj.GetType() && EqualElements(GetType().Cast<IntFloatHashMap>(obj)));
    }

    /// <summary>
    /// Return true if all keys of some other container exist in this container.
    /// </summary>
    protected virtual bool EqualElements(IntFloatHashMap other)
    {
        if (other.Count() != Size())
        {
            return false;
        }

        foreach (IntFloatCursor c in other)
        {
            int key = c.key;
            if (!ContainsKey(key) || !(FloatUtils.FloatToIntBits(c.value) == FloatUtils.FloatToIntBits(Get(key))))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Ensure this container can hold at least the given number of keys (entries) without resizing its
    /// buffers.
    /// </summary>
    /// <param name = "expectedElements">The total number of keys, inclusive.</param>
    public virtual void EnsureCapacity(int expectedElements)
    {
        if (expectedElements > resizeAt || keys == null)
        {
            int[] prevKeys = this.keys;
            float[] prevValues = this.values;
            AllocateBuffers(HashContainers.MinBufferSize(expectedElements, loadFactor));
            if (prevKeys != null && !IsEmpty())
            {
                Rehash(prevKeys, prevValues);
            }
        }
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

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(keys) + RamUsageEstimator.SizeOf(values);
    }

    /// <summary>
    /// An iterator implementation for {@link #iterator}.
    /// </summary>
    private sealed class EntryIterator : AbstractIterator<IntFloatCursor>
    {
        private readonly IntFloatCursor cursor;
        private readonly int increment;
        private int index;
        private int slot;
        public EntryIterator(IntFloatHashMap pclass)
        {
            this.pclass = pclass;
            cursor = new IntFloatCursor();
            int seed = this.pclass.NextIterationSeed();
            increment = HashContainers.IterationIncrement(seed);
            slot = seed & this.pclass.mask;
        }

        protected override IntFloatCursor Fetch()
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
                    cursor.key = existing;
                    cursor.value = this.pclass.values[slot];
                    return cursor;
                }
            }

            if (index == mask + 1 && this.pclass.hasEmptyKey)
            {
                cursor.index = index;
                cursor.key = 0;
                cursor.value = this.pclass.values[index++];
                return cursor;
            }

            return Done();
        }

        public override void Reset()
        {
            throw new NotImplementedException();
        }

        public override bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }
        private readonly IntFloatHashMap pclass;
    }

    public virtual IEnumerator<IntFloatCursor> GetEnumerator()
    {
        return new EntryIterator(this);
    }

    /// <summary>
    /// Returns a specialized view of the keys of this associated container.
    /// </summary>
    public virtual KeysContainer Keys()
    {
        return new KeysContainer(this);
    }

    /// <summary>
    /// A view of the keys inside this hash map.
    /// </summary>
    public sealed class KeysContainer : IEnumerable<IntCursor>
    {
        private readonly IntFloatHashMap pclass;

        public KeysContainer(IntFloatHashMap pclass)
        {
            this.pclass = pclass;
        }

        public IEnumerator<IntCursor> GetEnumerator()
        {
            return new KeysIterator(pclass);
        }

        public int Size()
        {
            return this.Count();
        }

        public int[] ToArray()
        {
            int[] array = new int[Size()];
            int i = 0;
            foreach (IntCursor cursor in this)
            {
                array[i++] = cursor.value;
            }

            return array;
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    /// <summary>
    /// An iterator over the set of assigned keys.
    /// </summary>
    private sealed class KeysIterator : AbstractIterator<IntCursor>
    {
        private readonly IntCursor cursor;
        private readonly int increment;
        private int index;
        private int slot;
        public KeysIterator(IntFloatHashMap pclass)
        {
            this.pclass = pclass;
            cursor = new IntCursor();
            int seed = this.pclass.NextIterationSeed();
            increment = HashContainers.IterationIncrement(seed);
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

        public override void Reset()
        {
            throw new NotImplementedException();
        }
        private readonly IntFloatHashMap pclass;

        public override bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// </summary>
    /// <returns>Returns a container with all values stored in this map.</returns>
    public virtual ValuesContainer Values()
    {
        return new ValuesContainer(this);
    }

    /// <summary>
    /// A view over the set of values of this map.
    /// </summary>
    public sealed class ValuesContainer : IEnumerable<FloatCursor>
    {
        private readonly IntFloatHashMap pclass;

        public ValuesContainer(IntFloatHashMap pclass)
        {
            this.pclass = pclass;
        }

        public IEnumerator<FloatCursor> GetEnumerator()
        {
            return new ValuesIterator(pclass);
        }

        public int Size()
        {
            return this.Count();
        }

        public float[] ToArray()
        {
            float[] array = new float[Size()];
            int i = 0;
            foreach (FloatCursor cursor in this)
            {
                array[i++] = cursor.value;
            }

            return array;
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    /// <summary>
    /// An iterator over the set of assigned values.
    /// </summary>
    private sealed class ValuesIterator : AbstractIterator<FloatCursor>
    {
        private readonly FloatCursor cursor;
        private readonly int increment;
        private int index;
        private int slot;
        public ValuesIterator(IntFloatHashMap pclass)
        {
            this.pclass = pclass;
            cursor = new FloatCursor();
            int seed = this.pclass.NextIterationSeed();
            increment = HashContainers.IterationIncrement(seed);
            slot = seed & this.pclass.mask;
        }

        protected override FloatCursor Fetch()
        {
            int mask = this.pclass.mask;
            while (index <= mask)
            {
                index++;
                slot = (slot + increment) & mask;
                if (!((this.pclass.keys[slot]) == 0))
                {
                    cursor.index = slot;
                    cursor.value = this.pclass.values[slot];
                    return cursor;
                }
            }

            if (index == mask + 1 && this.pclass.hasEmptyKey)
            {
                cursor.index = index;
                cursor.value = this.pclass.values[index++];
                return cursor;
            }

            return Done();
        }

        public override void Reset()
        {
            throw new NotImplementedException();
        }
        private readonly IntFloatHashMap pclass;

        public override bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    public virtual IntFloatHashMap Clone()
    {
        try
        {
            /*  */
            IntFloatHashMap cloned = (IntFloatHashMap)(base.MemberwiseClone());
            cloned.keys = (int[])keys.Clone();
            cloned.values = (float[])values.Clone();
            cloned.hasEmptyKey = hasEmptyKey;
            cloned.iterationSeed = HashContainers.ITERATION_SEED.IncrementAndGet();
            return cloned;
        }
        catch (CloneNotSupportedException e)
        {
            throw new Exception(nameof(CloneNotSupportedException), e);
        }
    }

    /// <summary>
    /// Convert the contents of this map to a human-friendly string.
    /// </summary>
    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("[");
        bool first = true;
        foreach (IntFloatCursor cursor in this)
        {
            if (!first)
            {
                buffer.Append(", ");
            }

            buffer.Append(cursor.key);
            buffer.Append("=>");
            buffer.Append(cursor.value);
            first = false;
        }

        buffer.Append("]");
        return buffer.ToString();
    }

    /// <summary>
    /// Creates a hash map from two index-aligned arrays of key-value pairs.
    /// </summary>
    public static IntFloatHashMap From(int[] keys, float[] values)
    {
        if (keys.Length != values.Length)
        {
            throw new ArgumentException("Arrays of keys and values must have an identical length.");
        }

        IntFloatHashMap map = new IntFloatHashMap(keys.Length);
        for (int i = 0; i < keys.Length; i++)
        {
            map.Put(keys[i], values[i]);
        }

        return map;
    }

    /// <summary>
    /// Returns a hash code for the given key.
    /// 
    /// <p>The output from this function should evenly distribute keys across the entire integer range.
    /// </summary>
    protected virtual int HashKey(int key)
    {
        // Handled as a special case (empty slot marker).
        if (!(!((key) == 0)))
            Debug.Fail("!((key)==0)");
        return BitMixer.MixPhi(key);
    }

    /// <summary>
    /// Validate load factor range and return it. Override and suppress if you need insane load
    /// factors.
    /// </summary>
    protected virtual double VerifyLoadFactor(double loadFactor)
    {
        HashContainers.CheckLoadFactor(loadFactor, HashContainers.MIN_LOAD_FACTOR, HashContainers.MAX_LOAD_FACTOR);
        return loadFactor;
    }

    /// <summary>
    /// Rehash from old buffers to new buffers.
    /// </summary>
    protected virtual void Rehash(int[] fromKeys, float[] fromValues)
    {
        if (!(fromKeys.Length == fromValues.Length && HashContainers.CheckPowerOfTwo(fromKeys.Length - 1)))
            Debug.Fail("fromKeys.length==fromValues.length&&HashContainers.CheckPowerOfTwo(fromKeys.length-1)");
        // Rehash all stored key/value pairs into the new buffers.
        int[] keys = this.keys;
        float[] values = this.values;
        int mask = this.mask;
        int existing;
        // Copy the zero element's slot, then rehash everything else.
        int from = fromKeys.Length - 1;
        keys[keys.Length - 1] = fromKeys[from];
        values[values.Length - 1] = fromValues[from];
        while (--from >= 0)
        {
            if (!((existing = fromKeys[from]) == 0))
            {
                int slot = HashKey(existing) & mask;
                while (!((keys[slot]) == 0))
                {
                    slot = (slot + 1) & mask;
                }

                keys[slot] = existing;
                values[slot] = fromValues[from];
            }
        }
    }

    /// <summary>
    /// Allocate new internal buffers. This method attempts to allocate and assign internal buffers
    /// atomically (either allocations succeed or not).
    /// </summary>
    protected virtual void AllocateBuffers(int arraySize)
    {
        if (!(Integer.BitCount(arraySize) == 1))
            Debug.Fail("Integer.BitCount(arraySize)==1");
        // Ensure no change is done if we hit an OOM.
        int[] prevKeys = this.keys;
        float[] prevValues = this.values;
        try
        {
            int emptyElementSlot = 1;
            this.keys = (new int[arraySize + emptyElementSlot]);
            this.values = (new float[arraySize + emptyElementSlot]);
        }
        catch (OutOfMemoryException e)
        {
            this.keys = prevKeys;
            this.values = prevValues;
            throw new BufferAllocationException("Not enough memory to allocate buffers for rehashing: %,d -> %,d", e, this.mask + 1, arraySize);
        }

        this.resizeAt = HashContainers.ExpandAtCount(arraySize, loadFactor);
        this.mask = arraySize - 1;
    }

    /// <summary>
    /// This method is invoked when there is a new key/ value pair to be inserted into the buffers but
    /// there is not enough empty slots to do so.
    /// 
    /// <p>New buffers are allocated. If this succeeds, we know we can proceed with rehashing so we
    /// assign the pending element to the previous buffer (possibly violating the invariant of having
    /// at least one empty slot) and rehash all keys, substituting new buffers at the end.
    /// </summary>
    protected virtual void AllocateThenInsertThenRehash(int slot, int pendingKey, float pendingValue)
    {
        if (!(assigned == resizeAt && ((keys[slot]) == 0) && !((pendingKey) == 0)))
            Debug.Fail("assigned==resizeAt&&((keys[slot])==0)&&!((pendingKey)==0)");
        // Try to allocate new buffers first. If we OOM, we leave in a consistent state.
        int[] prevKeys = this.keys;
        float[] prevValues = this.values;
        AllocateBuffers(HashContainers.NextBufferSize(mask + 1, Size(), loadFactor));
        if (!(this.keys.Length > prevKeys.Length))
            Debug.Fail("this.keys.length>prevKeys.length");
        // We have succeeded at allocating new data so insert the pending key/value at
        // the free slot in the old arrays before rehashing.
        prevKeys[slot] = pendingKey;
        prevValues[slot] = pendingValue;
        // Rehash old keys, including the pending key.
        Rehash(prevKeys, prevValues);
    }

    /// <summary>
    /// Shift all the slot-conflicting keys and values allocated to (and including) <code>slot</code>.
    /// </summary>
    protected virtual void ShiftConflictingKeys(int gapSlot)
    {
        int[] keys = this.keys;
        float[] values = this.values;
        int mask = this.mask;
        // Perform shifts of conflicting keys to fill in the gap.
        int distance = 0;
        while (true)
        {
            int slot = (gapSlot + (++distance)) & mask;
            int existing = keys[slot];
            if (((existing) == 0))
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
                values[gapSlot] = values[slot];
                gapSlot = slot;
                distance = 0;
            }
        }

        // Mark the last found gap slot without a conflict as empty.
        keys[gapSlot] = 0;
        values[gapSlot] = 0;
        assigned--;
    }

    /// <summary>
    /// Forked from HPPC, holding int index,key and value
    /// </summary>
    public sealed class IntFloatCursor
    {
        /// <summary>
        /// The current key and value's index in the container this cursor beints to. The meaning of this
        /// index is defined by the container (usually it will be an index in the underlying storage
        /// buffer).
        /// </summary>
        public int index;
        /// <summary>
        /// The current key.
        /// </summary>
        public int key;
        /// <summary>
        /// The current value.
        /// </summary>
        public float value;
        public override string ToString()
        {
            return "[cursor, index: " + index + ", key: " + key + ", value: " + value + "]";
        }
    }

    object System.ICloneable.Clone()
    {
        return Clone();
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public float this[int key]
    {
        get
        {
            return Get(key);
        }
    }
}