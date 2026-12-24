namespace Lucene.Util;

/// <summary>
/// <para>
/// A <see cref="Lucene.Util.ByteBlockPool.Allocator"/> implementation that recycles unused byte blocks in a buffer and
/// reuses them in subsequent calls to <c>GetByteBlock()</c>.
/// </para>
/// <para>
/// Note: This class is not thread-safe
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class RecyclingByteBlockAllocator : ByteBlockPool.Allocator
{
    private byte[][] freeByteBlocks;
    private readonly int maxBufferedBlocks;
    private int freeBlocks = 0;
    private readonly Counter bytesUsed;
    public static readonly int DEFAULT_BUFFERED_BLOCKS = 64;
    /// <summary>
    /// Creates a new <see cref="Lucene.Util.RecyclingByteBlockAllocator"/>
    /// </summary>
    /// <param name="maxBufferedBlocks">maximum number of buffered byte block</param>
    /// <param name="bytesUsed"><see cref="Counter"/> reference counting internally allocated bytes</param>
    public RecyclingByteBlockAllocator(int maxBufferedBlocks, Counter bytesUsed) : base(ByteBlockPool.BYTE_BLOCK_SIZE)
    {
        freeByteBlocks = new byte[maxBufferedBlocks][];
        this.maxBufferedBlocks = maxBufferedBlocks;
        this.bytesUsed = bytesUsed;
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Util.RecyclingByteBlockAllocator"/>.
    /// </summary>
    /// <param name="maxBufferedBlocks">maximum number of buffered byte block</param>
    public RecyclingByteBlockAllocator(int maxBufferedBlocks) : this(maxBufferedBlocks, Counter.NewCounter(false))
    {
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Util.RecyclingByteBlockAllocator"/> with a block size of <see cref="ByteBlockPool.BYTE_BLOCK_SIZE"/>, upper buffered docs limit of <see cref="DEFAULT_BUFFERED_BLOCKS"/>
    /// (<see cref="DEFAULT_BUFFERED_BLOCKS"/>).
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

        bytesUsed.AddAndGet(-(end - stop) * (long)blockSize);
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

    /// <returns>the number of bytes currently allocated by this <c>Allocator</c></returns>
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

        bytesUsed.AddAndGet(-count * (long)blockSize);
        if (Asserts.Enabled && !(bytesUsed.Get() >= 0))
            throw new InvalidOperationException("bytesUsed.Get()>=0");
        return count;
    }
}
