using static Lucene.Util.RamUsageEstimator;

namespace Lucene.Util;

/// <summary>
/// This class enables the allocation of fixed-size buffers and their management as part of a buffer
/// array. Allocation is done through the use of an <c>Allocator</c> which can be customized, e.g.
/// to allow recycling old buffers. There are methods for writing (<c>Append(BytesRef)</c> and
/// reading from the buffers (e.g. <c>ReadBytes(long, byte[], int, int)</c>, which handle
/// read/write operations across buffer boundaries.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class ByteBlockPool : IAccountable
{
    private static readonly long BaseRamBytes = RamUsageEstimator.ShallowSizeOfInstance(typeof(ByteBlockPool));
    /// <summary>
    /// <para>
    /// Use this to find the index of the buffer containing a byte, given an offset to that byte.
    /// </para>
    /// <para>
    /// bufferUpto = globalOffset &gt; &gt; ByteBlockShift
    /// </para>
    /// <para>
    /// bufferUpto = globalOffset / ByteBlockSize
    /// </para>
    /// </summary>
    public static readonly int ByteBlockShift = 15;
    /// <summary>
    /// The size of each buffer in the pool.
    /// </summary>
    public static readonly int ByteBlockSize = 1 << ByteBlockShift;
    /// <summary>
    /// <para>
    /// Use this to find the position of a global offset in a particular buffer.
    /// </para>
    /// <para>
    /// positionInCurrentBuffer = globalOffset &amp; ByteBlockMask
    /// </para>
    /// <para>
    /// positionInCurrentBuffer = globalOffset % ByteBlockSize
    /// </para>
    /// </summary>
    public static readonly int ByteBlockMask = ByteBlockSize - 1;
    /// <summary>
    /// Abstract class for allocating and freeing byte blocks.
    /// </summary>
    public abstract class Allocator
    {
        // TODO: ByteBlockPool assume the blockSize is always {@link ByteBlockSize}, but this class
        // allow arbitrary value of blockSize. We should make them consistent.
        internal readonly int blockSize;
        protected Allocator(int blockSize)
        {
            this.blockSize = blockSize;
        }

        public abstract void RecycleByteBlocks(byte[][] blocks, int start, int end);
        public virtual byte[] GetByteBlock()
        {
            return new byte[blockSize];
        }
    }

    /// <summary>
    /// A simple <see cref="Allocator"/> that never recycles.
    /// </summary>
    public sealed class DirectAllocator : Allocator
    {
        public DirectAllocator() : base(ByteBlockSize)
        {
        }

        public override void RecycleByteBlocks(byte[][] blocks, int start, int end)
        {
        }
    }

    /// <summary>
    /// A simple <see cref="Allocator"/> that never recycles, but tracks how much total RAM is in use.
    /// </summary>
    public class DirectTrackingAllocator : Allocator
    {
        private readonly Counter bytesUsed;
        public DirectTrackingAllocator(Counter bytesUsed) : base(ByteBlockSize)
        {
            this.bytesUsed = bytesUsed;
        }

        public override byte[] GetByteBlock()
        {
            bytesUsed.AddAndGet(blockSize);
            return new byte[blockSize];
        }

        public override void RecycleByteBlocks(byte[][] blocks, int start, int end)
        {
            bytesUsed.AddAndGet(-((end - start) * blockSize));
            for (int i = start; i < end; i++)
            {
                blocks[i] = null;
            }
        }
    }

    /// <summary>
    /// Array of buffers currently used in the pool. Buffers are allocated if needed.
    /// </summary>
    internal byte[][] buffers = new byte[10][];
    // Which buffer we are upto
    /// <summary>
    /// index into the buffers array pointing to the current buffer used as the head
    /// </summary>
    private int bufferUpto = -1;
    /// <summary>
    /// Where we are in the head buffer.
    /// </summary>
    public int ByteUpto = ByteBlockSize;
    /// <summary>
    /// Current head buffer.
    /// </summary>
    public byte[] Buffer;
    /// <summary>
    /// Offset from the start of the first buffer to the start of the current buffer, which is
    /// bufferUpto * ByteBlockSize. The buffer pool maintains this offset because it is the first to
    /// overflow if there are too many allocated blocks.
    /// </summary>
    public int ByteOffset = -ByteBlockSize;
    private readonly Allocator allocator;
    public ByteBlockPool(Allocator allocator)
    {
        this.allocator = allocator;
    }

    /// <summary>
    /// Expert: Resets the pool to its initial state, while optionally reusing the first buffer.
    /// Buffers that are not reused are reclaimed by <see cref="Allocator.RecycleByteBlocks(byte[][], int, int)"/>. Buffers can be filled with zeros before recycling them. This is useful if a slice pool
    /// works on top of this byte pool and relies on the buffers being filled with zeros to find the
    /// non-zero end of slices.
    /// </summary>
    /// <param name="zeroFillBuffers">if <c>true</c> the buffers are filled with <c>0</c>. This should be
    ///     set to <c>true</c> if this pool is used with slices.</param>
    /// <param name="reuseFirst">if <c>true</c> the first buffer will be reused and calling <see cref="ByteBlockPool.NextBuffer()"/> is not needed after reset iff the block pool was used before
    ///     ie. <see cref="ByteBlockPool.NextBuffer()"/> was called before.</param>
    public void Reset(bool zeroFillBuffers, bool reuseFirst)
    {
        if (bufferUpto != -1)
        {
            if (zeroFillBuffers)
            {
                for (int i = 0; i < bufferUpto; i++)
                {
                    // Fully zero fill buffers that we fully used
                    Arrays.Fill(buffers[i], (byte)0);
                }

                // Partial zero fill the final buffer
                Arrays.Fill(buffers[bufferUpto], 0, ByteUpto, (byte)0);
            }

            if (bufferUpto > 0 || !reuseFirst)
            {
                int offset = reuseFirst ? 1 : 0;
                // Recycle all but the first buffer
                allocator.RecycleByteBlocks(buffers, offset, 1 + bufferUpto);
                Arrays.Fill(buffers, offset, 1 + bufferUpto, null);
            }

            if (reuseFirst)
            {
                // Re-use the first buffer
                bufferUpto = 0;
                ByteUpto = 0;
                ByteOffset = 0;
                Buffer = buffers[0];
            }
            else
            {
                bufferUpto = -1;
                ByteUpto = ByteBlockSize;
                ByteOffset = -ByteBlockSize;
                Buffer = null;
            }
        }
    }

    /// <summary>
    /// Allocates a new buffer and advances the pool to it. This method should be called once after the
    /// constructor to initialize the pool. In contrast to the constructor, a <see cref="ByteBlockPool.Reset(bool, bool)"/> call will advance the pool to its first buffer
    /// immediately.
    /// </summary>
    public void NextBuffer()
    {
        if (1 + bufferUpto == buffers.Length)
        {
            // The buffer array is full - expand it
            byte[][] newBuffers = new byte[ArrayUtil.Oversize(buffers.Length + 1, NumBytesObjectRef)][];
            Array.Copy(buffers, 0, newBuffers, 0, buffers.Length);
            buffers = newBuffers;
        }

        // Allocate new buffer and advance the pool to it
        Buffer = buffers[1 + bufferUpto] = allocator.GetByteBlock();
        bufferUpto++;
        ByteUpto = 0;
        ByteOffset = checked(ByteOffset + ByteBlockSize);
    }

    /// <summary>
    /// Fill the provided <see cref="BytesRef"/> with the bytes at the specified offset and length. This will
    /// avoid copying the bytes if the slice fits into a single block; otherwise, it uses the provided
    /// <see cref="BytesRefBuilder"/> to copy bytes over.
    /// </summary>
    internal void SetBytesRef(BytesRefBuilder builder, BytesRef result, long offset, int length)
    {
        result.Length = length;
        int bufferIndex = checked((int)(offset >> ByteBlockShift));
        byte[] buffer = buffers[bufferIndex];
        int pos = (int)(offset & ByteBlockMask);
        if (pos + length <= ByteBlockSize)
        {
            // Common case: The slice lives in a single block. Reference the buffer directly.
            result.Bytes = buffer;
            result.Offset = pos;
        }
        else
        {
            // Uncommon case: The slice spans at least 2 blocks, so we must copy the bytes.
            builder.GrowNoCopy(length);
            result.Bytes = builder.Get().Bytes;
            result.Offset = 0;
            ReadBytes(offset, result.Bytes, 0, length);
        }
    }

    /// <summary>
    /// Appends the bytes in the provided <see cref="BytesRef"/> at the current position.
    /// </summary>
    public void Append(BytesRef bytes)
    {
        Append(bytes.Bytes, bytes.Offset, bytes.Length);
    }

    /// <summary>
    /// Append the bytes from a source <see cref="ByteBlockPool"/> at a given offset and length
    /// </summary>
    /// <param name="srcPool">the source pool to copy from</param>
    /// <param name="srcOffset">the source pool offset</param>
    /// <param name="length">the number of bytes to copy</param>
    public void Append(ByteBlockPool srcPool, long srcOffset, int length)
    {
        int bytesLeft = length;
        while (bytesLeft > 0)
        {
            int bufferLeft = ByteBlockSize - ByteUpto;
            if (bytesLeft < bufferLeft)
            {
                // fits within current buffer
                AppendBytesSingleBuffer(srcPool, srcOffset, bytesLeft);
                break;
            }
            else
            {
                // fill up this buffer and move to next one
                if (bufferLeft > 0)
                {
                    AppendBytesSingleBuffer(srcPool, srcOffset, bufferLeft);
                    bytesLeft -= bufferLeft;
                    srcOffset += bufferLeft;
                }

                NextBuffer();
            }
        }
    }

    // copy from source pool until no bytes left. length must be fit within the current head buffer
    private void AppendBytesSingleBuffer(ByteBlockPool srcPool, long srcOffset, int length)
    {
        if (Asserts.Enabled && !(length <= ByteBlockSize - ByteUpto))
            throw new InvalidOperationException("length<=BYTE_BLOCK_SIZE-byteUpto");
        // doing a loop as the bytes to copy might span across multiple byte[] in srcPool
        while (length > 0)
        {
            byte[] srcBytes = srcPool.buffers[checked((int)(srcOffset >> ByteBlockShift))];
            int srcPos = checked((int)(srcOffset & ByteBlockMask));
            int bytesToCopy = Math.Min(length, ByteBlockSize - srcPos);
            Array.Copy(srcBytes, srcPos, Buffer, ByteUpto, bytesToCopy);
            length -= bytesToCopy;
            srcOffset += bytesToCopy;
            ByteUpto += bytesToCopy;
        }
    }

    /// <summary>
    /// Append the provided byte array at the current position.
    /// </summary>
    /// <param name = "bytes">the byte array to write</param>
    public void Append(byte[] bytes)
    {
        Append(bytes, 0, bytes.Length);
    }

    /// <summary>
    /// Append some portion of the provided byte array at the current position.
    /// </summary>
    /// <param name = "bytes">the byte array to write</param>
    /// <param name = "offset">the offset of the byte array</param>
    /// <param name = "length">the number of bytes to write</param>
    public void Append(byte[] bytes, int offset, int length)
    {
        int bytesLeft = length;
        while (bytesLeft > 0)
        {
            int bufferLeft = ByteBlockSize - ByteUpto;
            if (bytesLeft < bufferLeft)
            {
                // fits within current buffer
                Array.Copy(bytes, offset, Buffer, ByteUpto, bytesLeft);
                ByteUpto += bytesLeft;
                break;
            }
            else
            {
                // fill up this buffer and move to next one
                if (bufferLeft > 0)
                {
                    Array.Copy(bytes, offset, Buffer, ByteUpto, bufferLeft);
                }

                NextBuffer();
                bytesLeft -= bufferLeft;
                offset += bufferLeft;
            }
        }
    }

    /// <summary>
    /// <para>
    /// Reads bytes out of the pool starting at the given offset with the given length into the given
    /// byte array at offset <c>off</c>.
    /// </para>
    /// <para>
    /// Note: this method allows to copy across block boundaries.
    /// </para>
    /// </summary>
    public void ReadBytes(long offset, byte[] bytes, int bytesOffset, int bytesLength)
    {
        int bytesLeft = bytesLength;
        int bufferIndex = checked((int)(offset >> ByteBlockShift));
        int pos = (int)(offset & ByteBlockMask);
        while (bytesLeft > 0)
        {
            byte[] buffer = buffers[bufferIndex++];
            if (Asserts.Enabled && !(buffer != null))
                throw new InvalidOperationException("buffer!=null");
            int chunk = Math.Min(bytesLeft, ByteBlockSize - pos);
            Array.Copy(buffer, pos, bytes, bytesOffset, chunk);
            bytesOffset += chunk;
            bytesLeft -= chunk;
            pos = 0;
        }
    }

    /// <summary>
    /// Read a single byte at the given offset
    /// </summary>
    /// <param name = "offset">the offset to read</param>
    /// <returns>the byte</returns>
    public byte ReadByte(long offset)
    {
        int bufferIndex = (int)(offset >> ByteBlockShift);
        int pos = (int)(offset & ByteBlockMask);
        return buffers[bufferIndex][pos];
    }

    public long RamBytesUsed
    {
        get
        {
            long size = BaseRamBytes;
            size += RamUsageEstimator.ShallowSizeOf(buffers);
            foreach (byte[] buf in buffers)
            {
                size += RamUsageEstimator.SizeOfObject(buf);
            }

            return size;
        }
    }

    /// <summary>
    /// the current position (in absolute value) of this byte pool
    /// </summary>
    public long Position => bufferUpto * allocator.blockSize + ByteUpto;

    /// <summary>
    /// Retrieve the buffer at the specified index from the buffer pool.
    /// </summary>
    public byte[] GetBuffer(int bufferIndex)
    {
        return buffers[bufferIndex];
    }
}
