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
public sealed class FrequencyTrackingRingBuffer : Accountable
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(FrequencyTrackingRingBuffer));
    private readonly int maxSize;
    private readonly int[] buffer;
    private int position;
    private readonly IntBag frequencies;
    /// <summary>
    /// Create a new ring buffer that will contain at most <code>maxSize</code> items. This buffer will
    /// initially contain <code>maxSize</code> times the <code>sentinel</code> value.
    /// </summary>
    public FrequencyTrackingRingBuffer(int maxSize, int sentinel)
    {
        if (maxSize < 2)
        {
            throw new ArgumentException("maxSize must be at least 2");
        }

        this.maxSize = maxSize;
        buffer = new int[maxSize];
        position = 0;
        frequencies = new IntBag(maxSize);
        DummyArrays.Fill(buffer, sentinel);
        for (int i = 0; i < maxSize; ++i)
        {
            frequencies.Add(sentinel);
        }

        if (!(frequencies.Frequency(sentinel) == maxSize))
            throw new InvalidOperationException("frequencies.Frequency(sentinel)==maxSize");
    }

    public long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + frequencies.RamBytesUsed() + RamUsageEstimator.SizeOf(buffer);
    }

    /// <summary>
    /// Add a new item to this ring buffer, potentially removing the oldest entry from this buffer if
    /// it is already full.
    /// </summary>
    public void Add(int i)
    {
        // remove the previous value
        int removed = buffer[position];
        bool removedFromBag = frequencies.Remove(removed);
        if (!(removedFromBag))
            throw new InvalidOperationException("removedFromBag");
        // add the new value
        buffer[position] = i;
        frequencies.Add(i);
        // increment the position
        position += 1;
        if (position == maxSize)
        {
            position = 0;
        }
    }

    /// <summary>
    /// Returns the frequency of the provided key in the ring buffer.
    /// </summary>
    public int Frequency(int key)
    {
        return frequencies.Frequency(key);
    }

    // pkg-private for testing
    internal Dictionary<int, int> AsFrequencyMap()
    {
        return frequencies.AsMap();
    }

    /// <summary>
    /// A bag of integers. Since in the context of the ring buffer the maximum size is known up-front
    /// there is no need to worry about resizing the underlying storage.
    /// </summary>
    private class IntBag : Accountable
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(IntBag));
        private readonly int[] keys;
        private readonly int[] freqs;
        private readonly int mask;
        internal IntBag(int maxSize)
        {
            // load factor of 2/3
            int capacity = Math.Max(2, maxSize * 3 / 2);
            // round up to the next power of two
            capacity = Integer.HighestOneBit(capacity - 1) << 1;
            if (!(capacity > maxSize))
                throw new InvalidOperationException("capacity>maxSize");
            keys = new int[capacity];
            freqs = new int[capacity];
            mask = capacity - 1;
        }

        public virtual long RamBytesUsed()
        {
            return BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(keys) + RamUsageEstimator.SizeOf(freqs);
        }

        /// <summary>
        /// Return the frequency of the give key in the bag.
        /// </summary>
        internal virtual int Frequency(int key)
        {
            for (int slot = key & mask;; slot = (slot + 1) & mask)
            {
                if (keys[slot] == key)
                {
                    return freqs[slot];
                }
                else if (freqs[slot] == 0)
                {
                    return 0;
                }
            }
        }

        /// <summary>
        /// Increment the frequency of the given key by 1 and return its new frequency.
        /// </summary>
        internal virtual int Add(int key)
        {
            for (int slot = key & mask;; slot = (slot + 1) & mask)
            {
                if (freqs[slot] == 0)
                {
                    keys[slot] = key;
                    return freqs[slot] = 1;
                }
                else if (keys[slot] == key)
                {
                    return ++freqs[slot];
                }
            }
        }

        /// <summary>
        /// Decrement the frequency of the given key by one, or do nothing if the key is not present in
        /// the bag. Returns true iff the key was contained in the bag.
        /// </summary>
        internal virtual bool Remove(int key)
        {
            for (int slot = key & mask;; slot = (slot + 1) & mask)
            {
                if (freqs[slot] == 0)
                {
                    // no such key in the bag
                    return false;
                }
                else if (keys[slot] == key)
                {
                    int newFreq = --freqs[slot];
                    if (newFreq == 0)
                    {
                        // removed
                        RelocateAdjacentKeys(slot);
                    }

                    return true;
                }
            }
        }

        private void RelocateAdjacentKeys(int freeSlot)
        {
            for (int slot = (freeSlot + 1) & mask;; slot = (slot + 1) & mask)
            {
                int freq = freqs[slot];
                if (freq == 0)
                {
                    // end of the collision chain, we're done
                    break;
                }

                int key = keys[slot];
                // the slot where <code>key</code> should be if there were no collisions
                int expectedSlot = key & mask;
                // if the free slot is between the expected slot and the slot where the
                // key is, then we can relocate there
                if (Between(expectedSlot, slot, freeSlot))
                {
                    keys[freeSlot] = key;
                    freqs[freeSlot] = freq;
                    // slot is the new free slot
                    freqs[slot] = 0;
                    freeSlot = slot;
                }
            }
        }

        /// <summary>
        /// Given a chain of occupied slots between <code>chainStart</code> and <code>chainEnd</code>,
        /// return whether <code>slot</code> is between the start and end of the chain.
        /// </summary>
        private static bool Between(int chainStart, int chainEnd, int slot)
        {
            if (chainStart <= chainEnd)
            {
                return chainStart <= slot && slot <= chainEnd;
            }
            else
            {
                // the chain is across the end of the array
                return slot >= chainStart || slot <= chainEnd;
            }
        }

        internal virtual Dictionary<int, int> AsMap()
        {
            Dictionary<int, int> map = new Dictionary<int, int>();
            for (int i = 0; i < keys.Length; ++i)
            {
                if (freqs[i] > 0)
                {
                    map.Put(keys[i], freqs[i]);
                }
            }

            return map;
        }
    }
}