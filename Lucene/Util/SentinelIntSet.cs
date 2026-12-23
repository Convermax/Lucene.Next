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
public class SentinelIntSet
{
    /// <summary>
    /// A power-of-2 over-sized array holding the integers in the set along with empty values.
    /// </summary>
    public int[] keys;
    public int count;
    public readonly int emptyVal;
    /// <summary>
    /// the count at which a rehash should be done
    /// </summary>
    public int rehashCount;
    /// <summary>
    /// </summary>
    /// <param name = "size">The minimum number of elements this set should be able to hold without rehashing
    ///     (i.e. the slots are guaranteed not to change)</param>
    /// <param name = "emptyVal">The integer value to use for EMPTY</param>
    public SentinelIntSet(int size, int emptyVal)
    {
        this.emptyVal = emptyVal;
        int tsize = Math.Max(BitUtil.NextHighestPowerOfTwo(size), 1);
        rehashCount = tsize - (tsize >> 2);
        if (size >= rehashCount)
        {
            // should be able to hold "size" w/o re-hashing
            tsize <<= 1;
            rehashCount = tsize - (tsize >> 2);
        }

        keys = new int[tsize];
        if (emptyVal != 0)
            Clear();
    }

    public virtual void Clear()
    {
        DummyArrays.Fill(keys, emptyVal);
        count = 0;
    }

    /// <summary>
    /// (internal) Return the hash for the key. The default implementation just returns the key, which
    /// is not appropriate for general purpose use.
    /// </summary>
    public virtual int Hash(int key)
    {
        return key;
    }

    /// <summary>
    /// The number of integers in this set.
    /// </summary>
    public virtual int Size()
    {
        return count;
    }

    /// <summary>
    /// (internal) Returns the slot for this key
    /// </summary>
    public virtual int GetSlot(int key)
    {
        if (Asserts.Enabled && !(key != emptyVal))
            throw new InvalidOperationException("key!=emptyVal");
        int h = Hash(key);
        int s = h & (keys.Length - 1);
        if (keys[s] == key || keys[s] == emptyVal)
            return s;
        int increment = (h >> 7) | 1;
        do
        {
            s = (s + increment) & (keys.Length - 1);
        }
        while (keys[s] != key && keys[s] != emptyVal);
        return s;
    }

    /// <summary>
    /// (internal) Returns the slot for this key, or -slot-1 if not found
    /// </summary>
    public virtual int Find(int key)
    {
        if (Asserts.Enabled && !(key != emptyVal))
            throw new InvalidOperationException("key!=emptyVal");
        int h = Hash(key);
        int s = h & (keys.Length - 1);
        if (keys[s] == key)
            return s;
        if (keys[s] == emptyVal)
            return -s - 1;
        int increment = (h >> 7) | 1;
        for (;;)
        {
            s = (s + increment) & (keys.Length - 1);
            if (keys[s] == key)
                return s;
            if (keys[s] == emptyVal)
                return -s - 1;
        }
    }

    /// <summary>
    /// Does this set contain the specified integer?
    /// </summary>
    public virtual bool Exists(int key)
    {
        return Find(key) >= 0;
    }

    /// <summary>
    /// Puts this integer (key) in the set, and returns the slot index it was added to. It rehashes if
    /// adding it would make the set more than 75% full.
    /// </summary>
    public virtual int Put(int key)
    {
        int s = Find(key);
        if (s < 0)
        {
            count++;
            if (count >= rehashCount)
            {
                Rehash();
                s = GetSlot(key);
            }
            else
            {
                s = -s - 1;
            }

            keys[s] = key;
        }

        return s;
    }

    /// <summary>
    /// (internal) Rehashes by doubling {@code int[] key} and filling with the old values.
    /// </summary>
    public virtual void Rehash()
    {
        int newSize = keys.Length << 1;
        int[] oldKeys = keys;
        keys = new int[newSize];
        if (emptyVal != 0)
            DummyArrays.Fill(keys, emptyVal);
        foreach (int key in oldKeys)
        {
            if (key == emptyVal)
                continue;
            int newSlot = GetSlot(key);
            keys[newSlot] = key;
        }

        rehashCount = newSize - (newSize >> 2);
    }

    /// <summary>
    /// Return the memory footprint of this class in bytes.
    /// </summary>
    public virtual long RamBytesUsed()
    {
        return RamUsageEstimator.AlignObjectSize(sizeof(int) * 3 + RamUsageEstimator.NUM_BYTES_OBJECT_REF) + RamUsageEstimator.SizeOf(keys);
    }
}