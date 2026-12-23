using static Lucene.Util.ByteBlockPool;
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
public sealed class RecyclingByteBlockAllocator : ByteBlockPool.Allocator
{
    private byte[][] freeByteBlocks;
    private readonly int maxBufferedBlocks;
    private int freeBlocks = 0;
    private readonly Counter bytesUsed;
    public static readonly int DEFAULT_BUFFERED_BLOCKS = 64;
    /// <summary>
    /// Creates a new {@link RecyclingByteBlockAllocator}
    /// </summary>
    /// <param name = "maxBufferedBlocks">maximum number of buffered byte block</param>
    /// <param name = "bytesUsed">{@link Counter} reference counting internally allocated bytes</param>
    public RecyclingByteBlockAllocator(int maxBufferedBlocks, Counter bytesUsed) : base(ByteBlockPool.BYTE_BLOCK_SIZE)
    {
        freeByteBlocks = new byte[maxBufferedBlocks][];
        this.maxBufferedBlocks = maxBufferedBlocks;
        this.bytesUsed = bytesUsed;
    }

    /// <summary>
    /// Creates a new {@link RecyclingByteBlockAllocator}.
    /// </summary>
    /// <param name = "maxBufferedBlocks">maximum number of buffered byte block</param>
    public RecyclingByteBlockAllocator(int maxBufferedBlocks) : this(maxBufferedBlocks, Counter.NewCounter(false))
    {
    }

    /// <summary>
    /// Creates a new {@link RecyclingByteBlockAllocator} with a block size of {@link
    /// ByteBlockPool#BYTE_BLOCK_SIZE}, upper buffered docs limit of {@link #DEFAULT_BUFFERED_BLOCKS}
    /// ({@value #DEFAULT_BUFFERED_BLOCKS}).
    /// </summary>
    public RecyclingByteBlockAllocator() : this(DEFAULT_BUFFERED_BLOCKS, Counter.NewCounter(false))
    {
    }

    public override byte[] GetByteBlock()
    {
        if (freeBlocks == 0)
        {
            bytesUsed.AddAndGet(blockSize);
            return new byte[blockSize];
        }

        byte[] b = freeByteBlocks[--freeBlocks];
        freeByteBlocks[freeBlocks] = null;
        return b;
    }

    public override void RecycleByteBlocks(byte[][] blocks, int start, int end)
    {
        int numBlocks = Math.Min(maxBufferedBlocks - freeBlocks, end - start);
        int size = freeBlocks + numBlocks;
        if (size >= freeByteBlocks.Length)
        {
            byte[][] newBlocks = new byte[ArrayUtil.Oversize(size, RamUsageEstimator.NUM_BYTES_OBJECT_REF)][];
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

        bytesUsed.AddAndGet(-(end - stop) * (long)(blockSize));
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
    /// Removes the given number of byte blocks from the buffer if possible.
    /// </summary>
    /// <param name = "num">the number of byte blocks to remove</param>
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

        bytesUsed.AddAndGet(-count * (long)(blockSize));
        if (Asserts.Enabled && !(bytesUsed.Get() >= 0))
            throw new InvalidOperationException("bytesUsed.Get()>=0");
        return count;
    }
}