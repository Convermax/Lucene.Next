using static Lucene.Util.IntBlockPool;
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
public sealed class RecyclingIntBlockAllocator : Lucene.Util.IntBlockPool.Allocator
{
    private int[][] freeByteBlocks;
    private readonly int maxBufferedBlocks;
    private int freeBlocks = 0;
    private readonly Counter bytesUsed;
    public static readonly int DEFAULT_BUFFERED_BLOCKS = 64;
    /// <summary>
    /// Creates a new {@link RecyclingIntBlockAllocator}
    /// </summary>
    /// <param name = "blockSize">the block size in bytes</param>
    /// <param name = "maxBufferedBlocks">maximum number of buffered int block</param>
    /// <param name = "bytesUsed">{@link Counter} reference counting internally allocated bytes</param>
    public RecyclingIntBlockAllocator(int blockSize, int maxBufferedBlocks, Counter bytesUsed) : base(blockSize)
    {
        freeByteBlocks = new int[maxBufferedBlocks][];
        this.maxBufferedBlocks = maxBufferedBlocks;
        this.bytesUsed = bytesUsed;
    }

    /// <summary>
    /// Creates a new {@link RecyclingIntBlockAllocator}.
    /// </summary>
    /// <param name = "blockSize">the size of each block returned by this allocator</param>
    /// <param name = "maxBufferedBlocks">maximum number of buffered int blocks</param>
    public RecyclingIntBlockAllocator(int blockSize, int maxBufferedBlocks) : this(blockSize, maxBufferedBlocks, Counter.NewCounter(false))
    {
    }

    /// <summary>
    /// Creates a new {@link RecyclingIntBlockAllocator} with a block size of {@link
    /// IntBlockPool#INT_BLOCK_SIZE}, upper buffered docs limit of {@link #DEFAULT_BUFFERED_BLOCKS}
    /// ({@value #DEFAULT_BUFFERED_BLOCKS}).
    /// </summary>
    public RecyclingIntBlockAllocator() : this(IntBlockPool.INT_BLOCK_SIZE, 64, Counter.NewCounter(false))
    {
    }

    public override int[] GetIntBlock()
    {
        if (freeBlocks == 0)
        {
            bytesUsed.AddAndGet(blockSize * (long)(sizeof(int)));
            return new int[blockSize];
        }

        int[] b = freeByteBlocks[--freeBlocks];
        freeByteBlocks[freeBlocks] = null;
        return b;
    }

    public override void RecycleIntBlocks(int[][] blocks, int start, int end)
    {
        int numBlocks = Math.Min(maxBufferedBlocks - freeBlocks, end - start);
        int size = freeBlocks + numBlocks;
        if (size >= freeByteBlocks.Length)
        {
            int[][] newBlocks = new int[ArrayUtil.Oversize(size, RamUsageEstimator.NUM_BYTES_OBJECT_REF)][];
            Array.Copy(freeByteBlocks, 0, newBlocks, 0, freeBlocks);
            freeByteBlocks = newBlocks;
        }

        int stop = start + numBlocks;
        for (int i = start; i < stop; i++)
        {
            freeByteBlocks[freeBlocks++] = blocks[i];
            blocks[i] = null;
        }

        for (int i = stop; i < end; i++)
        {
            blocks[i] = null;
        }

        bytesUsed.AddAndGet(-(end - stop) * ((long)(blockSize) * sizeof(int)));
        if (Asserts.Enabled && !(bytesUsed.Get() >= 0))
            throw new InvalidOperationException("bytesUsed.Get()>=0");
    }

    /// <summary>
    /// </summary>
    /// <returns>the number of currently buffered blocks</returns>
    public int NumBufferedBlocks()
    {
        return freeBlocks;
    }

    /// <summary>
    /// </summary>
    /// <returns>the number of bytes currently allocated by this {@link Allocator}</returns>
    public long BytesUsed()
    {
        return bytesUsed.Get();
    }

    /// <summary>
    /// </summary>
    /// <returns>the maximum number of buffered byte blocks</returns>
    public int MaxBufferedBlocks()
    {
        return maxBufferedBlocks;
    }

    /// <summary>
    /// Removes the given number of int blocks from the buffer if possible.
    /// </summary>
    /// <param name = "num">the number of int blocks to remove</param>
    /// <returns>the number of actually removed buffers</returns>
    public int FreeBlocks(int num)
    {
        if (Asserts.Enabled && !(num >= 0))
            throw new InvalidOperationException("free blocks must be >= 0 but was: " + num);
        int stop;
        int count;
        if (num > freeBlocks)
        {
            stop = 0;
            count = freeBlocks;
        }
        else
        {
            stop = freeBlocks - num;
            count = num;
        }

        while (freeBlocks > stop)
        {
            freeByteBlocks[--freeBlocks] = null;
        }

        bytesUsed.AddAndGet(-count * (long)(blockSize) * sizeof(int));
        if (Asserts.Enabled && !(bytesUsed.Get() >= 0))
            throw new InvalidOperationException("bytesUsed.Get()>=0");
        return count;
    }
}