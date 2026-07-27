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
using System.Collections;

namespace Lucene.Search;
public abstract class DisiPriorityQueue : IEnumerable<DisiWrapper>
{
    /// <summary>
    /// Create a {@link DisiPriorityQueue} of the given maximum size.
    /// </summary>
    public static DisiPriorityQueue OfMaxSize(int maxSize)
    {
        if (maxSize <= 2)
        {
            return new DisiPriorityQueue2();
        }
        else
        {
            return new DisiPriorityQueueN(maxSize);
        }
    }

    /// <summary>
    /// Return the number of entries in this heap.
    /// </summary>
    public abstract int Size();
    /// <summary>
    /// Return top value in this heap, or null if the heap is empty.
    /// </summary>
    public abstract DisiWrapper Top();
    /// <summary>
    /// Return the 2nd least value in this heap, or null if the heap contains less than 2 values.
    /// </summary>
    public abstract DisiWrapper Top2();
    /// <summary>
    /// Get the list of scorers which are on the current doc.
    /// </summary>
    public abstract DisiWrapper TopList();
    /// <summary>
    /// Add a {@link DisiWrapper} to this queue and return the top entry.
    /// </summary>
    public abstract DisiWrapper Add(DisiWrapper entry);
    /// <summary>
    /// Bulk add.
    /// </summary>
    public virtual void AddAll(DisiWrapper[] entries, int offset, int len)
    {
        for (int i = 0; i < len; ++i)
        {
            Add(entries[offset + i]);
        }
    }

    /// <summary>
    /// Remove the top entry and return it.
    /// </summary>
    public abstract DisiWrapper Pop();
    /// <summary>
    /// Rebalance this heap and return the top entry.
    /// </summary>
    public abstract DisiWrapper UpdateTop();
    /// <summary>
    /// Replace the top entry with the given entry, rebalance the heap, and return the new top entry.
    /// </summary>
    internal abstract DisiWrapper UpdateTop(DisiWrapper topReplacement);
    /// <summary>
    /// Clear the heap.
    /// </summary>
    public abstract void Clear();
    public abstract System.Collections.Generic.IEnumerator<Lucene.Search.DisiWrapper> GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}