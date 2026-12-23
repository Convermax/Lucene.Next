using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using Nito.Collections;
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

namespace Lucene.Store;
public sealed class ByteBuffersDataOutput : Lucene.Store.DataOutput, Accountable
{
    private static readonly Special.ByteBuffer EMPTY = Special.ByteBuffer.Wrap(Array.Empty<byte>()).Order(ByteOrder.LittleEndian);
    private static readonly byte[] EMPTY_BYTE_ARRAY = new byte[0]
    {
    };
    public static readonly IntFunction<Special.ByteBuffer> ALLOCATE_BB_ON_HEAP = size => Special.ByteBuffer.Wrap(new byte[size]);
    /// <summary>
    /// A singleton instance of "no-reuse" buffer strategy.
    /// </summary>
    public static readonly Action<Special.ByteBuffer> NO_REUSE = ((_) =>
    {
        throw new Exception("reset() is not allowed on this buffer.");
    });
    /// <summary>
    /// An implementation of a {@link Special.ByteBuffer} allocation and recycling policy. The blocks are
    /// recycled if exactly the same size is requested, otherwise they're released to be GCed.
    /// </summary>
    public sealed class ByteBufferRecycler
    {
        private readonly Deque<Special.ByteBuffer> reuse = new Deque<Special.ByteBuffer>();
        private readonly IntFunction<Special.ByteBuffer> @delegate;
        public ByteBufferRecycler(IntFunction<Special.ByteBuffer> @delegate)
        {
            this.@delegate = Objects.RequireNonNull(@delegate);
        }

        public Special.ByteBuffer Allocate(int size)
        {
            while (!reuse.IsEmpty())
            {
                Special.ByteBuffer bb = reuse.RemoveFirst();
                // If we don't have a buffer of exactly the requested size, discard it.
                if (bb.Remaining == size)
                {
                    return bb;
                }
            }

            return @delegate(size);
        }

        public void Reuse(Special.ByteBuffer buffer)
        {
            buffer.Rewind();
            reuse.AddLast(buffer);
        }
    }

    /// <summary>
    /// Default {@code minBitsPerBlock}
    /// </summary>
     // 1024 B
    public static readonly int DEFAULT_MIN_BITS_PER_BLOCK = 10;
    /// <summary>
    /// Default {@code maxBitsPerBlock}
    /// </summary>
     //   64 MB
    public static readonly int DEFAULT_MAX_BITS_PER_BLOCK = 26;
    /// <summary>
    /// Smallest {@code minBitsPerBlock} allowed
    /// </summary>
    public static readonly int LIMIT_MIN_BITS_PER_BLOCK = 1;
    /// <summary>
    /// Largest {@code maxBitsPerBlock} allowed
    /// </summary>
    public static readonly int LIMIT_MAX_BITS_PER_BLOCK = 31;
    /// <summary>
    /// Maximum number of blocks at the current {@link #blockBits} block size before we increase the
    /// block size (and thus decrease the number of blocks).
    /// </summary>
    internal static readonly int MAX_BLOCKS_BEFORE_BLOCK_EXPANSION = 100;
    /// <summary>
    /// Maximum block size: {@code 2^bits}.
    /// </summary>
    private readonly int maxBitsPerBlock;
    /// <summary>
    /// {@link Special.ByteBuffer} supplier.
    /// </summary>
    private readonly IntFunction<Special.ByteBuffer> blockAllocate;
    /// <summary>
    /// {@link Special.ByteBuffer} recycler on {@link #reset}.
    /// </summary>
    private readonly Action<Special.ByteBuffer> blockReuse;
    /// <summary>
    /// Current block size: {@code 2^bits}.
    /// </summary>
    private int blockBits;
    /// <summary>
    /// Blocks storing data.
    /// </summary>
    private readonly Deque<Special.ByteBuffer> blocks = new Deque<Special.ByteBuffer>();
    /// <summary>
    /// Cumulative RAM usage across all blocks.
    /// </summary>
    private long ramBytesUsed;
    /// <summary>
    /// The current-or-next write block.
    /// </summary>
    private Special.ByteBuffer currentBlock = EMPTY;
    /// <summary>
    /// Create a new output, suitable for writing a file of around {@code expectedSize} bytes.
    /// 
    /// <p>Memory allocation will be optimized based on the {@code expectedSize} hint, so that there is
    /// less overhead for larger files.
    /// </summary>
    /// <param name = "expectedSize">estimated size of the output file</param>
    public ByteBuffersDataOutput(long expectedSize) : this(ComputeBlockSizeBitsFor(expectedSize), DEFAULT_MAX_BITS_PER_BLOCK, ALLOCATE_BB_ON_HEAP, NO_REUSE)
    {
    }

    /// <summary>
    /// Creates a new output with all defaults.
    /// </summary>
    public ByteBuffersDataOutput() : this(DEFAULT_MIN_BITS_PER_BLOCK, DEFAULT_MAX_BITS_PER_BLOCK, ALLOCATE_BB_ON_HEAP, NO_REUSE)
    {
    }

    /// <summary>
    /// Expert: Creates a new output with custom parameters.
    /// </summary>
    /// <param name = "minBitsPerBlock">minimum bits per block</param>
    /// <param name = "maxBitsPerBlock">maximum bits per block</param>
    /// <param name = "blockAllocate">block allocator</param>
    /// <param name = "blockReuse">block recycler</param>
    public ByteBuffersDataOutput(int minBitsPerBlock, int maxBitsPerBlock, IntFunction<Special.ByteBuffer> blockAllocate, Action<Special.ByteBuffer> blockReuse)
    {
        if (minBitsPerBlock < LIMIT_MIN_BITS_PER_BLOCK)
        {
            throw new ArgumentException(String.Format(Locale.ROOT, "minBitsPerBlock ({0}) too small, must be at least {1}", minBitsPerBlock, LIMIT_MIN_BITS_PER_BLOCK));
        }

        if (maxBitsPerBlock > LIMIT_MAX_BITS_PER_BLOCK)
        {
            throw new ArgumentException(String.Format(Locale.ROOT, "maxBitsPerBlock ({0}) too large, must not exceed {1}", maxBitsPerBlock, LIMIT_MAX_BITS_PER_BLOCK));
        }

        if (minBitsPerBlock > maxBitsPerBlock)
        {
            throw new ArgumentException(String.Format(Locale.ROOT, "minBitsPerBlock ({0}) cannot exceed maxBitsPerBlock ({1})", minBitsPerBlock, maxBitsPerBlock));
        }

        this.maxBitsPerBlock = maxBitsPerBlock;
        this.blockBits = minBitsPerBlock;
        this.blockAllocate = Objects.RequireNonNull(blockAllocate, "Block allocator must not be null.");
        this.blockReuse = Objects.RequireNonNull(blockReuse, "Block reuse must not be null.");
    }

    public override void WriteByte(byte b)
    {
        if (!currentBlock.HasRemaining)
        {
            AppendBlock();
        }

        currentBlock.Put(b);
    }

    public override void WriteBytes(byte[] src, int offset, int length)
    {
        if (Asserts.Enabled && !(length >= 0))
            throw new InvalidOperationException("length>=0");
        while (length > 0)
        {
            if (!currentBlock.HasRemaining)
            {
                AppendBlock();
            }

            int chunk = Math.Min(currentBlock.Remaining, length);
            currentBlock.Put(src, offset, chunk);
            length -= chunk;
            offset += chunk;
        }
    }

    public override void WriteBytes(byte[] b, int length)
    {
        WriteBytes(b, 0, length);
    }

    public void WriteBytes(byte[] b)
    {
        WriteBytes(b, 0, b.Length);
    }

    public void WriteBytes(Special.ByteBuffer buffer)
    {
        buffer = buffer.Duplicate();
        int length = buffer.Remaining;
        while (length > 0)
        {
            if (!currentBlock.HasRemaining)
            {
                AppendBlock();
            }

            int chunk = Math.Min(currentBlock.Remaining, length);
            buffer.Limit = (buffer.Position + chunk);
            currentBlock.Put(buffer);
            length -= chunk;
        }
    }

    /// <summary>
    /// Return a list of read-only view of {@link Special.ByteBuffer} blocks over the current content written
    /// to the output.
    /// </summary>
    public List<Special.ByteBuffer> ToBufferList()
    {
        List<Special.ByteBuffer> result = new List<Special.ByteBuffer>(Math.Max(blocks.Count, 1));
        if (blocks.IsEmpty())
        {
            result.Add(EMPTY);
        }
        else
        {
            foreach (Special.ByteBuffer block in blocks)
            {
                var bb = block;
                bb = ((Special.ByteBuffer)bb.AsReadOnlyBuffer().Flip()).Order(ByteOrder.LittleEndian);
                result.Add(bb);
            }
        }

        return result;
    }

    /// <summary>
    /// Returns a list of writable blocks over the (source) content buffers.
    /// 
    /// <p>This method returns the raw content of source buffers that may change over the lifetime of
    /// this object (blocks can be recycled or discarded, for example). Most applications should favor
    /// calling {@link #toBufferList()} which returns a read-only <i>view</i> over the content of the
    /// source buffers.
    /// 
    /// <p>The difference between {@link #toBufferList()} and {@link #toWritableBufferList()} is that
    /// read-only view of source buffers will always return {@code false} from {@link
    /// Special.ByteBuffer#hasArray()} (which sometimes may be required to avoid double copying).
    /// </summary>
    public List<Special.ByteBuffer> ToWritableBufferList()
    {
        List<Special.ByteBuffer> result = new List<Special.ByteBuffer>(Math.Max(blocks.Count, 1));
        if (blocks.IsEmpty())
        {
            result.Add(EMPTY);
        }
        else
        {
            foreach (Special.ByteBuffer block in blocks)
            {
                var bb = block;
                bb = (Special.ByteBuffer)bb.Duplicate().Flip();
                result.Add(bb);
            }
        }

        return result;
    }

    /// <summary>
    /// Return a {@link ByteBuffersDataInput} for the set of current buffers ({@link #toBufferList()}).
    /// </summary>
    public ByteBuffersDataInput ToDataInput()
    {
        return new ByteBuffersDataInput(ToBufferList());
    }

    /// <summary>
    /// Return a contiguous array with the current content written to the output. The returned array is
    /// always a copy (can be mutated).
    /// 
    /// <p>If the {@link #size()} of the underlying buffers exceeds maximum size of Java array, an
    /// {@link RuntimeException} will be thrown.
    /// </summary>
    public byte[] ToArrayCopy()
    {
        if (blocks.Count() == 0)
        {
            return EMPTY_BYTE_ARRAY;
        }

        // We could try to detect single-block, array-based Special.ByteBuffer here
        // and use DummyArrays.copyOfRange, but I don't think it's worth the extra
        // instance checks.
        long size = Size();
        if (size > int.MaxValue)
        {
            throw new Exception("Data exceeds maximum size of a single byte array: " + size);
        }

        byte[] arr = new byte[checked((int)Size())];
        int offset = 0;
        foreach (Special.ByteBuffer bb in ToBufferList())
        {
            int len = bb.Remaining;
            bb.Get(arr, offset, len);
            offset += len;
        }

        return arr;
    }

    public override void CopyBytes(Lucene.Store.DataInput input, long numBytes)
    {
        if (Asserts.Enabled && !(numBytes >= 0))
            throw new InvalidOperationException("numBytes=" + numBytes);
        while (numBytes > 0)
        {
            if (!currentBlock.HasRemaining)
            {
                AppendBlock();
            }

            if (!currentBlock.HasArray)
            {
                break;
            }

            int chunk = (int)Math.Min(currentBlock.Remaining, numBytes);
            int pos = currentBlock.Position;
            input.ReadBytes(currentBlock.Array, checked(currentBlock.ArrayOffset + pos), chunk);
            numBytes -= chunk;
            currentBlock.Position = (pos + chunk);
        }

        // if current block is Direct, we fall back to super.copyBytes for remaining bytes
        if (numBytes > 0)
        {
            base.CopyBytes(input, numBytes);
        }
    }

    /// <summary>
    /// Copy the current content of this object into another {@link DataOutput}.
    /// </summary>
    public void CopyTo(Lucene.Store.DataOutput output)
    {
        foreach (Special.ByteBuffer block in blocks)
        {
            var bb = block;
            if (bb.HasArray)
            {
                output.WriteBytes(bb.Array, bb.ArrayOffset, bb.Position);
            }
            else
            {
                bb = (Special.ByteBuffer)bb.AsReadOnlyBuffer().Flip();
                output.CopyBytes(new ByteBuffersDataInput(Collections.SingletonList(bb)), bb.Remaining);
            }
        }
    }

    /// <summary>
    /// </summary>
    /// <returns>The number of bytes written to this output so far.</returns>
    public long Size()
    {
        long size = 0;
        int blockCount = blocks.Count();
        if (blockCount >= 1)
        {
            long fullBlockSize = (blockCount - 1L) * BlockSize();
            long lastBlockSize = blocks.GetLast().Position;
            size = fullBlockSize + lastBlockSize;
        }

        return size;
    }

    public override string ToString()
    {
        return String.Format(Locale.ROOT, "{0:N0} bytes, block size: {1:N0}, blocks: {2:N0}", Size(), BlockSize(), blocks.Count);
    }

    public override void WriteShort(short v)
    {
        try
        {
            if (currentBlock.Remaining >= sizeof(short))
            {
                currentBlock.PutShort(v);
            }
            else
            {
                base.WriteShort(v);
            }
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException), e);
        }
    }

    public override void WriteInt(int v)
    {
        try
        {
            if (currentBlock.Remaining >= sizeof(int))
            {
                currentBlock.PutInt(v);
            }
            else
            {
                base.WriteInt(v);
            }
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException), e);
        }
    }

    public override void WriteLong(long v)
    {
        try
        {
            if (currentBlock.Remaining >= sizeof(long))
            {
                currentBlock.PutLong(v);
            }
            else
            {
                base.WriteLong(v);
            }
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException), e);
        }
    }

    private static readonly int MAX_CHARS_PER_WINDOW = 1024;
    public override void WriteString(string v)
    {
        try
        {
            int charCount = v.Length;
            Special.ByteBuffer currentBlock = this.currentBlock;
            // Fast path for short strings (charCount <= 42): the VInt length prefix is guaranteed to be 1
            // byte,
            // so we can encode directly and backfill the length without computing the UTF-8 byte count
            // upfront.
            if (charCount <= UnicodeUtil.MAX_CHARS_FOR_1_BYTE_VINT && currentBlock.HasArray && currentBlock.Remaining >= 1 + charCount * UnicodeUtil.MAX_UTF8_BYTES_PER_CHAR)
            {
                byte[] array = currentBlock.Array;
                int startingPos = currentBlock.Position;
                int off = currentBlock.ArrayOffset + startingPos;
                int encodedEnd = UnicodeUtil.UTF16toUTF8(CharBuffer.Wrap(v.ToCharArray()), 0, charCount, array, off + 1);
                int encodedLen = encodedEnd - (off + 1);
                array[off] = (byte)encodedLen;
                currentBlock.Position = (startingPos + 1 + encodedLen);
                return;
            }

            int byteLen = UnicodeUtil.CalcUTF16toUTF8Length(v, 0, charCount);
            WriteVInt(byteLen);
            currentBlock = this.currentBlock;
            if (currentBlock.HasArray && currentBlock.Remaining >= byteLen)
            {
                int startingPos = currentBlock.Position;
                UnicodeUtil.UTF16toUTF8(CharBuffer.Wrap(v.ToCharArray()), 0, charCount, currentBlock.Array, currentBlock.ArrayOffset + startingPos);
                currentBlock.Position = (startingPos + byteLen);
            }
            else
            {
                WriteLongString(byteLen, v);
            }
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException), e);
        }
    }

    public override void WriteMapOfStrings(IDictionary<string, string> map)
    {
        try
        {
            base.WriteMapOfStrings(map);
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException), e);
        }
    }

    public override void WriteSetOfStrings(ISet<string> set)
    {
        try
        {
            base.WriteSetOfStrings(set);
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException), e);
        }
    }

    public long RamBytesUsed()
    {
        // Return a rough estimation for allocated blocks. Note that we do not make
        // any special distinction for direct memory buffers.
        if (Asserts.Enabled && !(ramBytesUsed == blocks.Stream().MapToLong(v=>v.Capacity).Sum() + (long)(blocks.Count) * RamUsageEstimator.NUM_BYTES_OBJECT_REF))
            throw new InvalidOperationException("ramBytesUsed==blocks.Stream().MapToLong(Special.ByteBuffer.Capacity()).Sum()+(long)(blocks.Count)*RamUsageEstimator.NUM_BYTES_OBJECT_REF");
        return ramBytesUsed;
    }

    /// <summary>
    /// This method resets this object to a clean (zero-size) state and publishes any currently
    /// allocated buffers for reuse to the reuse strategy provided in the constructor.
    /// 
    /// <p>Sharing byte buffers for reads and writes is dangerous and will very likely lead to
    /// hard-to-debug issues, use with great care.
    /// </summary>
    public void Reset()
    {
        if (blockReuse != NO_REUSE)
        {
            blocks.ForEach(blockReuse);
        }

        blocks.Clear();
        ramBytesUsed = 0;
        currentBlock = EMPTY;
    }

    /// <summary>
    /// </summary>
    /// <returns>Returns a new {@link ByteBuffersDataOutput} with the {@link #reset()} capability.</returns>
     // TODO: perhaps we can move it out to an utility class (as a supplier of preconfigured
    // instances?)
    public static ByteBuffersDataOutput NewResettableInstance()
    {
        ByteBuffersDataOutput.ByteBufferRecycler reuser = new ByteBuffersDataOutput.ByteBufferRecycler(ByteBuffersDataOutput.ALLOCATE_BB_ON_HEAP);
        return new ByteBuffersDataOutput(ByteBuffersDataOutput.DEFAULT_MIN_BITS_PER_BLOCK, ByteBuffersDataOutput.DEFAULT_MAX_BITS_PER_BLOCK, reuser.Allocate, reuser.Reuse);
    }

    private int BlockSize()
    {
        return 1 << blockBits;
    }

    private void AppendBlock()
    {
        if (blocks.Count() >= MAX_BLOCKS_BEFORE_BLOCK_EXPANSION && blockBits < maxBitsPerBlock)
        {
            RewriteToBlockSize(blockBits + 1);
            if (blocks.GetLast().HasRemaining)
            {
                return;
            }
        }

        int requiredBlockSize = 1 << blockBits;
        currentBlock = blockAllocate(requiredBlockSize).Order(ByteOrder.LittleEndian);
        if (Asserts.Enabled && !(currentBlock.Capacity == requiredBlockSize))
            throw new InvalidOperationException("currentBlock.Capacity()==requiredBlockSize");
        blocks.Add(currentBlock);
        ramBytesUsed += RamUsageEstimator.NUM_BYTES_OBJECT_REF + currentBlock.Capacity;
    }

    private void RewriteToBlockSize(int targetBlockBits)
    {
        if (Asserts.Enabled && !(targetBlockBits <= maxBitsPerBlock))
            throw new InvalidOperationException("targetBlockBits<=maxBitsPerBlock");
        // We copy over data blocks to an output with one-larger block bit size.
        // We also discard references to blocks as we're copying to allow GC to
        // clean up partial results in case of memory pressure.
        ByteBuffersDataOutput cloned = new ByteBuffersDataOutput(targetBlockBits, targetBlockBits, blockAllocate, NO_REUSE);
        Special.ByteBuffer block;
        while ((block = blocks.PollFirst()) != null)
        {
            block.Flip();
            cloned.WriteBytes(block);
            if (blockReuse != NO_REUSE)
            {
                blockReuse.Accept(block);
            }
        }

        if (Asserts.Enabled && !(blocks.IsEmpty()))
            throw new InvalidOperationException("blocks.IsEmpty()");
        this.blockBits = targetBlockBits;
        blocks.AddAll(cloned.blocks);
        ramBytesUsed = cloned.ramBytesUsed;
    }

    private static int ComputeBlockSizeBitsFor(long bytes)
    {
        long powerOfTwo = BitUtil.NextHighestPowerOfTwo(bytes / MAX_BLOCKS_BEFORE_BLOCK_EXPANSION);
        if (powerOfTwo == 0)
        {
            return DEFAULT_MIN_BITS_PER_BLOCK;
        }

        int blockBits = LongUtils.NumberOfTrailingZeros(powerOfTwo);
        blockBits = Math.Min(blockBits, DEFAULT_MAX_BITS_PER_BLOCK);
        blockBits = Math.Max(blockBits, DEFAULT_MIN_BITS_PER_BLOCK);
        return blockBits;
    }

    /// <summary>
    /// Writes a long string in chunks
    /// </summary>
    private void WriteLongString(int byteLen, string s)
    {
        byte[] buf = new byte[Math.Min(byteLen, UnicodeUtil.MAX_UTF8_BYTES_PER_CHAR * MAX_CHARS_PER_WINDOW)];
        for (int i = 0, end = s.Length; i < end;)
        {
            // do one fewer chars than MAX_CHARS_PER_WINDOW in case we run into an unpaired surrogate
            // below and need to increase the step to cover the lower surrogate as well
            int step = Math.Min(end - i, MAX_CHARS_PER_WINDOW - 1);
            if (i + step < end && Char.IsHighSurrogate(s.CharAt(i + step - 1)))
            {
                step++;
            }

            int upTo = UnicodeUtil.UTF16toUTF8(s.ToCharArray(), i, step, buf);
            WriteBytes(buf, 0, upTo);
            i += step;
        }
    }
}
