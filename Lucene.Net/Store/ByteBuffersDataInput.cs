using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Store;
public sealed class ByteBuffersDataInput : Org.Apache.Lucene.Store.DataInput, Accountable, RandomAccessInput
{
    private readonly ByteBuffer[] blocks;
    private readonly FloatBuffer[] floatBuffers;
    private readonly LongBuffer[] longBuffers;
    private readonly int blockBits;
    private readonly int blockMask;
    private readonly long length;
    private readonly long offset;
    private long pos;
    /// <summary>
    /// Read data from a set of contiguous buffers. All data buffers except for the last one must have
    /// an identical remaining number of bytes in the buffer (that is a power of two). The last buffer
    /// can be of an arbitrary remaining length.
    /// </summary>
    public ByteBuffersDataInput(IList<ByteBuffer> buffers)
    {
        EnsureAssumptions(buffers);
        this.blocks = buffers.ToArray<ByteBuffer[]>();
        for (int i = 0; i < blocks.Length; ++i)
        {
            blocks[i] = blocks[i].AsReadOnlyBuffer().Order(ByteOrder.LITTLE_ENDIAN);
        }

        // pre-allocate these arrays and create the view buffers lazily
        this.floatBuffers = new FloatBuffer[blocks.Length * sizeof(float)];
        this.longBuffers = new LongBuffer[blocks.Length * sizeof(long)];
        if (blocks.Length == 1)
        {
            this.blockBits = 32;
            this.blockMask = ~0;
        }
        else
        {
            int blockBytes = DetermineBlockPage(buffers);
            this.blockBits = Integer.NumberOfTrailingZeros(blockBytes);
            this.blockMask = (1 << blockBits) - 1;
        }

        long length = 0;
        foreach (ByteBuffer block in blocks)
        {
            length += block.Remaining();
        }

        this.length = length;
        // The initial "position" of this stream is shifted by the position of the first block.
        this.offset = blocks[0].Position();
        this.pos = offset;
    }

    public long RamBytesUsed()
    {
        // Return a rough estimation for allocated blocks. Note that we do not make
        // any special distinction for what the type of buffer is (direct vs. heap-based).
        return (long)(RamUsageEstimator.NUM_BYTES_OBJECT_REF) * blocks.Length + DummyArrays.Stream(blocks).MapToLong(((buf) => buf.Capacity())).Sum();
    }

    public override byte ReadByte()
    {
        try
        {
            ByteBuffer block = blocks[BlockIndex(pos)];
            byte v = block[BlockOffset(pos)];
            pos++;
            return v;
        }
        catch (IndexOutOfBoundsException e)
        {
            if (pos >= Length())
            {
                throw new System.IO.EndOfStreamException();
            }
            else
            {
                // Something is wrong.
                throw e;
            }
        }
    }

    /// <summary>
    /// Reads exactly {@code len} bytes into the given buffer. The buffer must have enough remaining
    /// limit.
    /// 
    /// <p>If there are fewer than {@code len} bytes in the input, {@link EOFException} is thrown.
    /// </summary>
    public void ReadBytes(ByteBuffer buffer, int len)
    {
        try
        {
            while (len > 0)
            {
                ByteBuffer block = blocks[BlockIndex(pos)].Duplicate();
                int blockOffset = BlockOffset(pos);
                block.Position(blockOffset);
                int chunk = Math.Min(len, block.Remaining());
                if (chunk == 0)
                {
                    throw new System.IO.EndOfStreamException();
                }

                // Update pos early on for EOF detection on output buffer, then try to get buffer content.
                pos += chunk;
                block.Limit(blockOffset + chunk);
                buffer.Put(block);
                len -= chunk;
            }
        }
        catch (BufferUnderflowException e)
        {
            if (pos >= Length())
            {
                throw new System.IO.EndOfStreamException();
            }
            else
            {
                // Something is wrong.
                throw e;
            }
        }
        catch (IndexOutOfBoundsException e)
        {
            if (pos >= Length())
            {
                throw new System.IO.EndOfStreamException();
            }
            else
            {
                // Something is wrong.
                throw e;
            }
        }
    }

    public override void ReadBytes(byte[] arr, int off, int len)
    {
        try
        {
            while (len > 0)
            {
                ByteBuffer block = blocks[BlockIndex(pos)].Duplicate();
                block.Position(BlockOffset(pos));
                int chunk = Math.Min(len, block.Remaining());
                if (chunk == 0)
                {
                    throw new System.IO.EndOfStreamException();
                }

                // Update pos early on for EOF detection, then try to get buffer content.
                pos += chunk;
                block.Get(arr, off, chunk);
                len -= chunk;
                off += chunk;
            }
        }
        catch (BufferUnderflowException e)
        {
            if (pos >= Length())
            {
                throw new System.IO.EndOfStreamException();
            }
            else
            {
                // Something is wrong.
                throw e;
            }
        }
        catch (IndexOutOfBoundsException e)
        {
            if (pos >= Length())
            {
                throw new System.IO.EndOfStreamException();
            }
            else
            {
                // Something is wrong.
                throw e;
            }
        }
    }

    public override short ReadShort()
    {
        int blockOffset = BlockOffset(pos);
        if (blockOffset + sizeof(short) <= blockMask)
        {
            short v = blocks[BlockIndex(pos)].GetShort(blockOffset);
            pos += sizeof(short);
            return v;
        }
        else
        {
            return base.ReadShort();
        }
    }

    public override int ReadInt()
    {
        int blockOffset = BlockOffset(pos);
        if (blockOffset + sizeof(int) <= blockMask)
        {
            int v = blocks[BlockIndex(pos)].GetInt(blockOffset);
            pos += sizeof(int);
            return v;
        }
        else
        {
            return base.ReadInt();
        }
    }

    public override long ReadLong()
    {
        int blockOffset = BlockOffset(pos);
        if (blockOffset + sizeof(long) <= blockMask)
        {
            long v = blocks[BlockIndex(pos)].GetLong(blockOffset);
            pos += sizeof(long);
            return v;
        }
        else
        {
            return base.ReadLong();
        }
    }

    public override void ReadGroupVInt(long[] dst, int offset)
    {
        ByteBuffer block = blocks[BlockIndex(pos)];
        int blockOffset = BlockOffset(pos);
        // We MUST save the return value to local variable, could not use pos += readGroupVInt(...).
        // because `pos +=` in java will move current value(not address) of pos to register first,
        // then call the function, but we will update pos value in function via readByte(), then
        // `pos +=` will use an old pos value plus return value, thereby missing 1 byte.
        int len = GroupVIntUtil.ReadGroupVInt(this, block.Limit() - blockOffset, ((p) => block.GetInt((int)(p))), blockOffset, dst, offset);
        pos += len;
    }

    public long Length()
    {
        return length;
    }

    public byte ReadByte(long pos)
    {
        pos += offset;
        return blocks[BlockIndex(pos)][BlockOffset(pos)];
    }

    public void ReadBytes(long pos, byte[] bytes, int offset, int len)
    {
        long absPos = this.offset + pos;
        try
        {
            while (len > 0)
            {
                ByteBuffer block = blocks[BlockIndex(absPos)];
                int blockPosition = BlockOffset(absPos);
                int chunk = Math.Min(len, block.Capacity() - blockPosition);
                if (chunk == 0)
                {
                    throw new System.IO.EndOfStreamException();
                }

                // Update pos early on for EOF detection, then try to get buffer content.
                block.Get(blockPosition, bytes, offset, chunk);
                absPos += chunk;
                len -= chunk;
                offset += chunk;
            }
        }
        catch (BufferUnderflowException e)
        {
            if (absPos >= Length())
            {
                throw new System.IO.EndOfStreamException();
            }
            else
            {
                // Something is wrong.
                throw e;
            }
        }
        catch (IndexOutOfBoundsException e)
        {
            if (absPos >= Length())
            {
                throw new System.IO.EndOfStreamException();
            }
            else
            {
                // Something is wrong.
                throw e;
            }
        }
    }

    public short ReadShort(long pos)
    {
        long absPos = offset + pos;
        int blockOffset = BlockOffset(absPos);
        if (blockOffset + sizeof(short) <= blockMask)
        {
            return blocks[BlockIndex(absPos)].GetShort(blockOffset);
        }
        else
        {
            return (short)(((ReadByte(pos) & 0xFF) | (ReadByte(pos + 1) & 0xFF) << 8));
        }
    }

    public int ReadInt(long pos)
    {
        long absPos = offset + pos;
        int blockOffset = BlockOffset(absPos);
        if (blockOffset + sizeof(int) <= blockMask)
        {
            return blocks[BlockIndex(absPos)].GetInt(blockOffset);
        }
        else
        {
            return ((ReadByte(pos) & 0xFF) | (ReadByte(pos + 1) & 0xFF) << 8 | (ReadByte(pos + 2) & 0xFF) << 16 | (ReadByte(pos + 3) << 24));
        }
    }

    public long ReadLong(long pos)
    {
        long absPos = offset + pos;
        int blockOffset = BlockOffset(absPos);
        if (blockOffset + sizeof(long) <= blockMask)
        {
            return blocks[BlockIndex(absPos)].GetLong(blockOffset);
        }
        else
        {
            byte b1 = ReadByte(pos);
            byte b2 = ReadByte(pos + 1);
            byte b3 = ReadByte(pos + 2);
            byte b4 = ReadByte(pos + 3);
            byte b5 = ReadByte(pos + 4);
            byte b6 = ReadByte(pos + 5);
            byte b7 = ReadByte(pos + 6);
            byte b8 = ReadByte(pos + 7);
            return (b8 & 0xFFL) << 56 | (b7 & 0xFFL) << 48 | (b6 & 0xFFL) << 40 | (b5 & 0xFFL) << 32 | (b4 & 0xFFL) << 24 | (b3 & 0xFFL) << 16 | (b2 & 0xFFL) << 8 | (b1 & 0xFFL);
        }
    }

    public override void ReadFloats(float[] arr, int off, int len)
    {
        try
        {
            while (len > 0)
            {
                FloatBuffer floatBuffer = GetFloatBuffer(pos);
                floatBuffer.Position(BlockOffset(pos) >> 2);
                int chunk = Math.Min(len, floatBuffer.Remaining());
                if (chunk == 0)
                {
                    // read a single float spanning the boundary between two buffers
                    arr[off] = Float.IntBitsToFloat(ReadInt(pos - offset));
                    off++;
                    len--;
                    pos += sizeof(float);
                    continue;
                }

                // Update pos early on for EOF detection, then try to get buffer content.
                pos += chunk << 2;
                floatBuffer.Get(arr, off, chunk);
                len -= chunk;
                off += chunk;
            }
        }
        catch (BufferUnderflowException e)
        {
            if (pos - offset + sizeof(float) > Length())
            {
                throw new System.IO.EndOfStreamException();
            }
            else
            {
                // Something is wrong.
                throw e;
            }
        }
        catch (IndexOutOfBoundsException e)
        {
            if (pos - offset + sizeof(float) > Length())
            {
                throw new System.IO.EndOfStreamException();
            }
            else
            {
                // Something is wrong.
                throw e;
            }
        }
    }

    public override void ReadLongs(long[] arr, int off, int len)
    {
        try
        {
            while (len > 0)
            {
                LongBuffer longBuffer = GetLongBuffer(pos);
                longBuffer.Position(BlockOffset(pos) >> 3);
                int chunk = Math.Min(len, longBuffer.Remaining());
                if (chunk == 0)
                {
                    // read a single long spanning the boundary between two buffers
                    arr[off] = ReadLong(pos - offset);
                    off++;
                    len--;
                    pos += sizeof(long);
                    continue;
                }

                // Update pos early on for EOF detection, then try to get buffer content.
                pos += chunk << 3;
                longBuffer.Get(arr, off, chunk);
                len -= chunk;
                off += chunk;
            }
        }
        catch (BufferUnderflowException e)
        {
            if (pos - offset + sizeof(long) > Length())
            {
                throw new System.IO.EndOfStreamException();
            }
            else
            {
                // Something is wrong.
                throw e;
            }
        }
        catch (IndexOutOfBoundsException e)
        {
            if (pos - offset + sizeof(long) > Length())
            {
                throw new System.IO.EndOfStreamException();
            }
            else
            {
                // Something is wrong.
                throw e;
            }
        }
    }

    private FloatBuffer GetFloatBuffer(long pos)
    {
        // This creates a separate FloatBuffer for each observed combination of ByteBuffer/alignment
        int bufferIndex = BlockIndex(pos);
        int alignment = (int)(pos) & 0x3;
        int floatBufferIndex = bufferIndex * sizeof(float) + alignment;
        if (floatBuffers[floatBufferIndex] == null)
        {
            ByteBuffer dup = blocks[bufferIndex].Duplicate();
            dup.Position(alignment);
            floatBuffers[floatBufferIndex] = dup.Order(ByteOrder.LITTLE_ENDIAN).AsFloatBuffer();
        }

        return floatBuffers[floatBufferIndex];
    }

    private LongBuffer GetLongBuffer(long pos)
    {
        // This creates a separate LongBuffer for each observed combination of ByteBuffer/alignment
        int bufferIndex = BlockIndex(pos);
        int alignment = (int)(pos) & 0x7;
        int longBufferIndex = bufferIndex * sizeof(long) + alignment;
        if (longBuffers[longBufferIndex] == null)
        {
            ByteBuffer dup = blocks[bufferIndex].Duplicate();
            dup.Position(alignment);
            longBuffers[longBufferIndex] = dup.Order(ByteOrder.LITTLE_ENDIAN).AsLongBuffer();
        }

        return longBuffers[longBufferIndex];
    }

    public long Position()
    {
        return pos - offset;
    }

    public void Seek(long position)
    {
        this.pos = position + offset;
        if (position > Length())
        {
            this.pos = Length();
            throw new System.IO.EndOfStreamException();
        }
    }

    public override void SkipBytes(long numBytes)
    {
        if (numBytes < 0)
        {
            throw new ArgumentException("numBytes must be >= 0, got " + numBytes);
        }

        long skipTo = Position() + numBytes;
        Seek(skipTo);
    }

    public ByteBuffersDataInput Slice(long offset, long length)
    {
        if (offset < 0 || length < 0 || offset + length > this.length)
        {
            throw new ArgumentException(String.Format(Locale.ROOT, "slice(offset=%s, length=%s) is out of bounds: %s", offset, length, this));
        }

        return new ByteBuffersDataInput(SliceBufferList(Arrays.AsList(this.blocks), offset, length));
    }

    public override string ToString()
    {
        return String.Format(Locale.ROOT, "%,d bytes, block size: %,d, blocks: %,d, position: %,d%s", Length(), BlockSize(), blocks.Length, Position(), offset == 0 ? "" : String.Format(Locale.ROOT, " [offset: %,d]", offset));
    }

    private int BlockIndex(long pos)
    {
        return Math.ToIntExact(pos >> blockBits);
    }

    private int BlockOffset(long pos)
    {
        return (int)(pos) & blockMask;
    }

    private int BlockSize()
    {
        return 1 << blockBits;
    }

    private static bool IsPowerOfTwo(int v)
    {
        return (v & (v - 1)) == 0;
    }

    private static void EnsureAssumptions(IList<ByteBuffer> buffers)
    {
        if (buffers.IsEmpty())
        {
            throw new ArgumentException("Buffer list must not be empty.");
        }

        if (buffers.Count == 1)
        {
        }
        else
        {
            int blockPage = DetermineBlockPage(buffers);
            // First buffer decides on block page length.
            if (!IsPowerOfTwo(blockPage))
            {
                throw new ArgumentException("The first buffer must have power-of-two position() + remaining(): 0x" + Integer.ToHexString(blockPage));
            }

            // Any block from 2..last-1 should have the same page size.
            for (int i = 1, last = buffers.Count - 1; i < last; i++)
            {
                ByteBuffer buffer = buffers[i];
                if (buffer.Position() != 0)
                {
                    throw new ArgumentException("All buffers except for the first one must have position() == 0: " + buffer);
                }

                if (i != last && buffer.Remaining() != blockPage)
                {
                    throw new ArgumentException("Intermediate buffers must share an identical remaining() power-of-two block size: 0x" + Integer.ToHexString(blockPage));
                }
            }
        }
    }

    internal static int DetermineBlockPage(IList<ByteBuffer> buffers)
    {
        ByteBuffer first = buffers[0];
        int blockPage = Math.ToIntExact((long)(first.Position()) + first.Remaining());
        return blockPage;
    }

    private static IList<ByteBuffer> SliceBufferList(IList<ByteBuffer> buffers, long offset, long length)
    {
        EnsureAssumptions(buffers);
        if (buffers.Count == 1)
        {
            ByteBuffer cloned = buffers[0].AsReadOnlyBuffer().Order(ByteOrder.LITTLE_ENDIAN);
            cloned.Position(Math.ToIntExact(cloned.Position() + offset));
            cloned.Limit(Math.ToIntExact(cloned.Position() + length));
            return DummyArrays.AsList(cloned);
        }
        else
        {
            long absStart = buffers[0].Position() + offset;
            long absEnd = absStart + length;
            int blockBytes = ByteBuffersDataInput.DetermineBlockPage(buffers);
            int blockBits = Integer.NumberOfTrailingZeros(blockBytes);
            long blockMask = (1L << blockBits) - 1;
            int endOffset = Math.ToIntExact(absEnd & blockMask);
            List<ByteBuffer> cloned = buffers.SubList(Math.ToIntExact(absStart / blockBytes), Math.ToIntExact(absEnd / blockBytes + (endOffset == 0 ? 0 : 1))).Stream().Map(((buf) => buf.AsReadOnlyBuffer().Order(ByteOrder.LITTLE_ENDIAN))).Collect(Collectors.ToCollection(List.New()));
            if (endOffset == 0)
            {
                cloned.Add(ByteBuffer.Allocate(0).Order(ByteOrder.LITTLE_ENDIAN));
            }

            cloned[0].Position(Math.ToIntExact(absStart & blockMask));
            cloned[cloned.Count - 1].Limit(endOffset);
            return cloned;
        }
    }
}