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
public abstract class BufferedIndexInput : IndexInput, RandomAccessInput
{
    private static readonly ByteBuffer EMPTY_BYTEBUFFER = ByteBuffer.Allocate(0).Order(ByteOrder.LITTLE_ENDIAN);
    /// <summary>
    /// Default buffer size set to {@value #BUFFER_SIZE}.
    /// </summary>
    public static readonly int BUFFER_SIZE = 1024;
    /// <summary>
    /// Minimum buffer size allowed
    /// </summary>
    public static readonly int MIN_BUFFER_SIZE = 8;
    // The normal read buffer size defaults to 1024, but
    // increasing this during merging seems to yield
    // performance gains.  However we don't want to increase
    // it too much because there are quite a few
    // BufferedIndexInputs created during merging.  See
    // LUCENE-888 for details.
    /// <summary>
    /// A buffer size for merges set to {@value #MERGE_BUFFER_SIZE}.
    /// </summary>
    public static readonly int MERGE_BUFFER_SIZE = 4096;
    private readonly int bufferSize;
    private ByteBuffer buffer = EMPTY_BYTEBUFFER;
    // position in file of buffer
    private long bufferStart = 0;
    public override byte ReadByte()
    {
        if (buffer.HasRemaining() == false)
        {
            Refill();
        }

        return buffer.Get();
    }

    public BufferedIndexInput(string resourceDesc) : this(resourceDesc, BUFFER_SIZE)
    {
    }

    public BufferedIndexInput(string resourceDesc, Org.Apache.Lucene.Store.IOContext context) : this(resourceDesc, BufferSize(context))
    {
    }

    /// <summary>
    /// Inits BufferedIndexInput with a specific bufferSize
    /// </summary>
    public BufferedIndexInput(string resourceDesc, int bufferSize) : base(resourceDesc)
    {
        CheckBufferSize(bufferSize);
        this.bufferSize = bufferSize;
    }

    /// <summary>
    /// Returns buffer size
    /// </summary>
    public int GetBufferSize()
    {
        return bufferSize;
    }

    private void CheckBufferSize(int bufferSize)
    {
        if (bufferSize < MIN_BUFFER_SIZE)
            throw new ArgumentException("bufferSize must be at least MIN_BUFFER_SIZE (got " + bufferSize + ")");
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        ReadBytes(b, offset, len, true);
    }

    public override void ReadBytes(byte[] b, int offset, int len, bool useBuffer)
    {
        int available = buffer.Remaining();
        if (len <= available)
        {
            // the buffer contains enough data to satisfy this request
            if (len > 0)
                buffer.Get(b, offset, len);
        }
        else
        {
            // the buffer does not have enough data. First serve all we've got.
            if (available > 0)
            {
                buffer.Get(b, offset, available);
                offset += available;
                len -= available;
            }

            // and now, read the remaining 'len' bytes:
            if (useBuffer && len < bufferSize)
            {
                // If the amount left to read is small enough, and
                // we are allowed to use our buffer, do it in the usual
                // buffered way: fill the buffer and copy from it:
                Refill();
                if (buffer.Remaining() < len)
                {
                    // Throw an exception when refill() could not read len bytes:
                    buffer.Get(b, offset, buffer.Remaining());
                    throw new System.IO.EndOfStreamException("read past EOF: " + this);
                }
                else
                {
                    buffer.Get(b, offset, len);
                }
            }
            else
            {
                // The amount left to read is larger than the buffer
                // or we've been asked to not use our buffer -
                // there's no performance reason not to read it all
                // at once. Note that unlike the previous code of
                // this function, there is no need to do a seek
                // here, because there's no need to reread what we
                // had in the buffer.
                long after = bufferStart + buffer.Position() + len;
                if (after > Length())
                    throw new System.IO.EndOfStreamException("read past EOF: " + this);
                ReadInternal(ByteBuffer.Wrap(b, offset, len));
                bufferStart = after;
                // trigger refill() on read
                buffer.Limit(0);
            }
        }
    }

    public override short ReadShort()
    {
        if (sizeof(short) <= buffer.Remaining())
        {
            return buffer.GetShort();
        }
        else
        {
            return base.ReadShort();
        }
    }

    public override int ReadInt()
    {
        if (sizeof(int) <= buffer.Remaining())
        {
            return buffer.GetInt();
        }
        else
        {
            return base.ReadInt();
        }
    }

    public override void ReadGroupVInt(long[] dst, int offset)
    {
        int len = GroupVIntUtil.ReadGroupVInt(this, buffer.Remaining(), ((p) => buffer.GetInt((int)(p))), buffer.Position(), dst, offset);
        if (len > 0)
        {
            buffer.Position(buffer.Position() + len);
        }
    }

    public override long ReadLong()
    {
        if (sizeof(long) <= buffer.Remaining())
        {
            return buffer.GetLong();
        }
        else
        {
            return base.ReadLong();
        }
    }

    public override void ReadFloats(float[] dst, int offset, int len)
    {
        int remainingDst = len;
        while (remainingDst > 0)
        {
            int cnt = Math.Min(buffer.Remaining() / sizeof(float), remainingDst);
            buffer.AsFloatBuffer().Get(dst, offset + len - remainingDst, cnt);
            buffer.Position(buffer.Position() + sizeof(float) * cnt);
            remainingDst -= cnt;
            if (remainingDst > 0)
            {
                if (buffer.HasRemaining())
                {
                    dst[offset + len - remainingDst] = Float.IntBitsToFloat(ReadInt());
                    --remainingDst;
                }
                else
                {
                    Refill();
                }
            }
        }
    }

    public override void ReadLongs(long[] dst, int offset, int len)
    {
        int remainingDst = len;
        while (remainingDst > 0)
        {
            int cnt = Math.Min(buffer.Remaining() / sizeof(long), remainingDst);
            buffer.AsLongBuffer().Get(dst, offset + len - remainingDst, cnt);
            buffer.Position(buffer.Position() + sizeof(long) * cnt);
            remainingDst -= cnt;
            if (remainingDst > 0)
            {
                if (buffer.HasRemaining())
                {
                    dst[offset + len - remainingDst] = ReadLong();
                    --remainingDst;
                }
                else
                {
                    Refill();
                }
            }
        }
    }

    public override void ReadInts(int[] dst, int offset, int len)
    {
        int remainingDst = len;
        while (remainingDst > 0)
        {
            int cnt = Math.Min(buffer.Remaining() / sizeof(int), remainingDst);
            buffer.AsIntBuffer().Get(dst, offset + len - remainingDst, cnt);
            buffer.Position(buffer.Position() + sizeof(int) * cnt);
            remainingDst -= cnt;
            if (remainingDst > 0)
            {
                if (buffer.HasRemaining())
                {
                    dst[offset + len - remainingDst] = ReadInt();
                    --remainingDst;
                }
                else
                {
                    Refill();
                }
            }
        }
    }

    // Computes an offset into the current buffer from an absolute position to read
    // `width` bytes from.  If the buffer does not contain the position, then we
    // readjust the bufferStart and refill.
    private long ResolvePositionInBuffer(long pos, int width)
    {
        long index = pos - bufferStart;
        if (index >= 0 && index <= buffer.Limit() - width)
        {
            return index;
        }

        if (index < 0)
        {
            // if we're moving backwards, then try and fill up the previous page rather than
            // starting again at the current pos, to avoid successive backwards reads reloading
            // the same data over and over again.  We also check that we can read `width`
            // bytes without going over the end of the buffer
            bufferStart = Math.Max(bufferStart - bufferSize, pos + width - bufferSize);
            bufferStart = Math.Max(bufferStart, 0);
            bufferStart = Math.Min(bufferStart, pos);
        }
        else
        {
            // we're moving forwards, reset the buffer to start at pos
            bufferStart = pos;
        }

        // trigger refill() on read
        buffer.Limit(0);
        SeekInternal(bufferStart);
        Refill();
        return pos - bufferStart;
    }

    public virtual byte ReadByte(long pos)
    {
        long index = ResolvePositionInBuffer(pos, sizeof(byte));
        return buffer[(int)(index)];
    }

    public virtual void ReadBytes(long pos, byte[] bytes, int offset, int len)
    {
        if (len <= bufferSize)
        {
            // the buffer is big enough to satisfy this request
            if (len > 0)
            {
                // to allow b to be null if len is 0...
                long index = ResolvePositionInBuffer(pos, len);
                buffer.Get((int)(index), bytes, offset, len);
            }
        }
        else
        {
            while (len > bufferSize)
            {
                long index = ResolvePositionInBuffer(pos, bufferSize);
                buffer.Get((int)(index), bytes, offset, bufferSize);
                len -= bufferSize;
                offset += bufferSize;
                pos += bufferSize;
            }

            long index = ResolvePositionInBuffer(pos, len);
            buffer.Get((int)(index), bytes, offset, len);
        }
    }

    public virtual short ReadShort(long pos)
    {
        long index = ResolvePositionInBuffer(pos, sizeof(short));
        return buffer.GetShort((int)(index));
    }

    public virtual int ReadInt(long pos)
    {
        long index = ResolvePositionInBuffer(pos, sizeof(int));
        return buffer.GetInt((int)(index));
    }

    public virtual long ReadLong(long pos)
    {
        long index = ResolvePositionInBuffer(pos, sizeof(long));
        return buffer.GetLong((int)(index));
    }

    private void Refill()
    {
        long start = bufferStart + buffer.Position();
        long end = start + bufferSize;
        if (end > Length())
            end = Length();
        int newLength = (int)((end - start));
        if (newLength <= 0)
            throw new System.IO.EndOfStreamException("read past EOF: " + this);
        if (buffer == EMPTY_BYTEBUFFER)
        {
            buffer = ByteBuffer.Allocate(bufferSize).Order(ByteOrder.LITTLE_ENDIAN); // allocate buffer lazily
            SeekInternal(bufferStart);
        }

        buffer.Position(0);
        buffer.Limit(newLength);
        bufferStart = start;
        ReadInternal(buffer);
        // Make sure sub classes don't mess up with the buffer.
        if (!(buffer.Order() == ByteOrder.LITTLE_ENDIAN))
            Debug.Fail(buffer.Order());
        if (!(buffer.Remaining() == 0))
            Debug.Fail("should have thrown EOFException");
        if (!(buffer.Position() == newLength))
            Debug.Fail("buffer.Position()==newLength");
        buffer.Flip();
    }

    /// <summary>
    /// Expert: implements buffer refill. Reads bytes from the current position in the input.
    /// </summary>
    /// <param name = "b">the buffer to read bytes into</param>
    protected abstract void ReadInternal(ByteBuffer b);
    public override long GetFilePointer()
    {
        return bufferStart + buffer.Position();
    }

    public override void Seek(long pos)
    {
        if (pos >= bufferStart && pos < (bufferStart + buffer.Limit()))
            // seek within buffer
            buffer.Position((int)((pos - bufferStart)));
        else
        {
            bufferStart = pos;
            // trigger refill() on read
            buffer.Limit(0);
            SeekInternal(pos);
        }
    }

    /// <summary>
    /// Expert: implements seek. Sets current position in this file, where the next {@link
    /// #readInternal(ByteBuffer)} will occur.
    /// </summary>
    /// <remarks>@see#readInternal(ByteBuffer)</remarks>
    protected abstract void SeekInternal(long pos);
    public override BufferedIndexInput Clone()
    {
        BufferedIndexInput clone = (BufferedIndexInput)(base.Clone());
        clone.buffer = EMPTY_BYTEBUFFER;
        clone.bufferStart = GetFilePointer();
        return clone;
    }

    public override IndexInput Slice(string sliceDescription, long offset, long length)
    {
        return Wrap(sliceDescription, this, offset, length);
    }

    /// <summary>
    /// Returns default buffer sizes for the given {@link IOContext}
    /// </summary>
    public static int BufferSize(Org.Apache.Lucene.Store.IOContext context)
    {
        switch (context.Context())
        {
            case MERGE:
                return MERGE_BUFFER_SIZE;
            case DEFAULT:
            case FLUSH:
            default:
                return BUFFER_SIZE;
                break;
        }
    }

    /// <summary>
    /// Wraps a portion of another IndexInput with buffering.
    /// 
    /// <p><b>Please note:</b> This is in most cases ineffective, because it may double buffer!
    /// </summary>
    public static BufferedIndexInput Wrap(string sliceDescription, IndexInput other, long offset, long length)
    {
        return new SlicedIndexInput(sliceDescription, other, offset, length);
    }

    /// <summary>
    /// Implementation of an IndexInput that reads from a portion of a file.
    /// </summary>
    private sealed class SlicedIndexInput : BufferedIndexInput
    {
        internal IndexInput @base;
        internal long fileOffset;
        internal long length;
        internal SlicedIndexInput(string sliceDescription, IndexInput @base, long offset, long length) : base((sliceDescription == null) ? @base.ToString() : (@base.ToString() + " [slice=" + sliceDescription + "]"), BufferedIndexInput.BUFFER_SIZE)
        {
            if (offset < 0 || length < 0 || offset + length > @base.Length())
            {
                throw new ArgumentException("slice() " + sliceDescription + " out of bounds: " + @base);
            }

            this.@base = @base.Clone();
            this.fileOffset = offset;
            this.length = length;
        }

        public override SlicedIndexInput Clone()
        {
            SlicedIndexInput clone = (SlicedIndexInput)(base.Clone());
            clone.@base = @base.Clone();
            clone.fileOffset = fileOffset;
            clone.length = length;
            return clone;
        }

        protected override void ReadInternal(ByteBuffer b)
        {
            long start = GetFilePointer();
            if (start + b.Remaining() > length)
            {
                throw new System.IO.EndOfStreamException("read past EOF: " + this);
            }

            @base.Seek(fileOffset + start);
            @base.ReadBytes(b.Array(), b.Position(), b.Remaining());
            b.Position(b.Position() + b.Remaining());
        }

        protected override void SeekInternal(long pos)
        {
        }

        public override void Dispose()
        {
            @base.Dispose();
        }

        public override long Length()
        {
            return length;
        }
    }
}