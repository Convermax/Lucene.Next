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

namespace Lucene.Util.Hnsw;
public sealed class HnswLock
{
    private static readonly int NUM_LOCKS = 512;
    private readonly J2N.ReentrantReadWriteLock[] locks;
    internal HnswLock()
    {
        locks = new J2N.ReentrantReadWriteLock[NUM_LOCKS];
        for (int i = 0; i < NUM_LOCKS; i++)
        {
            locks[i] = J2N.ReentrantReadWriteLock.Create(new ReaderWriterLockSlim(LockRecursionPolicy.SupportsRecursion));
        }
    }

    internal J2N.ReentrantReadWriteLock.Lock Read(int level, int node)
    {
        int lockid = Hash(level, node) % NUM_LOCKS;
        ReentrantReadWriteLock.ReadLock @lock = locks[lockid].GetReadLock();
        @lock.Lock();
        return @lock;
    }

    internal J2N.ReentrantReadWriteLock.Lock Write(int level, int node)
    {
        int lockid = Hash(level, node) % NUM_LOCKS;
        ReentrantReadWriteLock.WriteLock @lock = locks[lockid].GetWriteLock();
        @lock.Lock();
        return @lock;
    }

    private static int Hash(int v1, int v2)
    {
        return v1 * 31 + v2;
    }
}