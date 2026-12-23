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

namespace Lucene.Index;
internal sealed class ApproximatePriorityQueue<T>
{
    // Indexes between 0 and 63 are sparsely populated, and indexes that are
    // greater than or equal to 64 are densely populated
    // Items close to the beginning of this list are more likely to have a
    // higher weight.
    private readonly System.Collections.IList slots = new System.Collections.ArrayList((sizeof(long) * 8));
    // A bitset where ones indicate that the corresponding index in `slots` is taken.
    private long usedSlots = 0L;
    internal ApproximatePriorityQueue()
    {
        for (int i = 0; i < (sizeof(long) * 8); ++i)
        {
            slots.Add(default);
        }
    }

    /// <summary>
    /// Add an entry to this queue that has the provided weight.
    /// </summary>
    internal void Add(T entry, long weight)
    {
        if (Asserts.Enabled && !(entry != null))
            throw new InvalidOperationException("entry!=null");
        // The expected slot of an item is the number of leading zeros of its weight,
        // ie. the larger the weight, the closer an item is to the start of the array.
        int expectedSlot = LongUtils.NumberOfLeadingZeros(weight);
        // If the slot is already taken, we look for the next one that is free.
        // The above bitwise operation is equivalent to looping over slots until finding one that is
        // free.
        long freeSlots = ~usedSlots;
        int destinationSlot = expectedSlot + LongUtils.NumberOfTrailingZeros(freeSlots >>> expectedSlot);
        if (Asserts.Enabled && !(destinationSlot >= expectedSlot))
            throw new InvalidOperationException("destinationSlot>=expectedSlot");
        if (destinationSlot < (sizeof(long) * 8))
        {
            usedSlots |= 1L << destinationSlot;
            object? previous = slots[destinationSlot];
            slots[destinationSlot] = entry;
            if (Asserts.Enabled && !(previous == null))
                throw new InvalidOperationException("previous==null");
        }
        else
        {
            slots.Add(entry);
        }
    }

    /// <summary>
    /// Return an entry matching the predicate. This will usually be one of the available entries that
    /// have the highest weight, though this is not guaranteed. This method returns {@code null} if no
    /// free entries are available.
    /// </summary>
    internal object Poll(Predicate<T> predicate)
    {
        // Look at indexes 0..63 first, which are sparsely populated.
        int nextSlot = 0;
        do
        {
            int nextUsedSlot = nextSlot + LongUtils.NumberOfTrailingZeros(usedSlots >>> nextSlot);
            if (nextUsedSlot >= (sizeof(long) * 8))
            {
                break;
            }

            object entry = slots[nextUsedSlot];
            if (predicate.Test((T)entry))
            {
                usedSlots &= ~(1L << nextUsedSlot);
                slots[nextUsedSlot] = default;
                return entry;
            }
            else
            {
                nextSlot = nextUsedSlot + 1;
            }
        }
        while (nextSlot < (sizeof(long) * 8));
        // Then look at indexes 64.. which are densely populated.
        // Poll in descending order so that if the number of indexing threads
        // decreases, we keep using the same entry over and over again.
        // Resizing operations are also less costly on lists when items are closer
        // to the end of the list.
        for (ListIterator lit = slots.ListIterator(slots.Count); lit.PreviousIndex() >= (sizeof(long) * 8);)
        {
            object? entry = lit.Previous();
            if (predicate.Test((T)entry))
            {
                lit.Remove();
                return entry;
            }
        }

        // No entry matching the predicate was found.
        return default;
    }

    // Only used for assertions
    internal bool Contains(object o)
    {
        if (o == null)
        {
            throw new NullReferenceException();
        }

        return slots.Contains((T)o);
    }

    internal bool IsEmpty()
    {
        return usedSlots == 0 && slots.Count == (sizeof(long) * 8);
    }

    internal bool Remove(T o)
    {
        if (o == null)
        {
            throw new NullReferenceException();
        }

        int index = slots.IndexOf((T)o);
        if (index == -1)
        {
            return false;
        }

        if (index >= (sizeof(long) * 8))
        {
            slots.RemoveAt(index);
        }
        else
        {
            usedSlots &= ~(1L << index);
            slots[index] = default;
        }

        return true;
    }
}