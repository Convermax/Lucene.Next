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

namespace Org.Apache.Lucene.Util.Hnsw;
internal sealed class HnswLock
{
    private static readonly int NUM_LOCKS = 512;
    private readonly ReentrantReadWriteLock[] locks;
    private readonly OnHeapHnswGraph graph;
    internal HnswLock(OnHeapHnswGraph graph)
    {
        this.graph = graph;
        locks = new ReentrantReadWriteLock[NUM_LOCKS];
        for (int i = 0; i < NUM_LOCKS; i++)
        {
            locks[i] = new ReentrantReadWriteLock();
        }
    }

    internal LockedRow Read(int level, int node)
    {
        int lockid = Hash(level, node) % NUM_LOCKS;
        Org.Apache.Lucene.Store.Lock @lock = locks[lockid].ReadLock();
        @lock.Lock();
        return new LockedRow(graph.GetNeighbors(level, node), @lock);
    }

    internal LockedRow Write(int level, int node)
    {
        int lockid = Hash(level, node) % NUM_LOCKS;
        Org.Apache.Lucene.Store.Lock @lock = locks[lockid].WriteLock();
        @lock.Lock();
        return new LockedRow(graph.GetNeighbors(level, node), @lock);
    }

    record LockedRow(NeighborArray row, Org.Apache.Lucene.Store.Lock @lock) : IDisposable
    {
        public virtual void Dispose()
        {
            @lock.Unlock();
        }
    }

    internal static int Hash(int v1, int v2)
    {
        return v1 * 31 + v2;
    }
}