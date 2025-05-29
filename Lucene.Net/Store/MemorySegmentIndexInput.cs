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
internal abstract class MemorySegmentIndexInput : IndexInput, RandomAccessInput, MemorySegmentAccessInput
{
    internal static readonly ValueLayout.OfByte LAYOUT_BYTE = ValueLayout.JAVA_BYTE;
    internal static readonly ValueLayout.OfShort LAYOUT_LE_SHORT = ValueLayout.JAVA_SHORT_UNALIGNED.WithOrder(ByteOrder.LITTLE_ENDIAN);
    internal static readonly ValueLayout.OfInt LAYOUT_LE_INT = ValueLayout.JAVA_INT_UNALIGNED.WithOrder(ByteOrder.LITTLE_ENDIAN);
    internal static readonly ValueLayout.OfLong LAYOUT_LE_LONG = ValueLayout.JAVA_LONG_UNALIGNED.WithOrder(ByteOrder.LITTLE_ENDIAN);
    internal static readonly ValueLayout.OfFloat LAYOUT_LE_FLOAT = ValueLayout.JAVA_FLOAT_UNALIGNED.WithOrder(ByteOrder.LITTLE_ENDIAN);
    private static readonly Optional<NativeAccess> NATIVE_ACCESS = NativeAccess.GetImplementation();
    internal readonly long length;
    internal readonly long chunkSizeMask;
    internal readonly int chunkSizePower;
    internal readonly bool confined;
    internal readonly Arena arena;
    internal readonly MemorySegment[] segments;
    internal int curSegmentIndex = -1;
    internal MemorySegment curSegment; // redundant for speed: segments[curSegmentIndex], also marker if closed!
    // relative to curSegment, not globally
    internal long curPosition;
    internal int consecutivePrefetchHitCount;
    public static MemorySegmentIndexInput NewInstance(string resourceDescription, Arena arena, MemorySegment[] segments, long length, int chunkSizePower, bool confined)
    {
        if (!(Arrays.Stream(segments).Map(MemorySegment.Scope()).AllMatch(arena.Scope().Equals())))
            Debug.Fail("Arrays.Stream(segments).Map(MemorySegment.Scope()).AllMatch(arena.Scope().Equals())");
        if (segments.Length == 1)
        {
            return new SingleSegmentImpl(resourceDescription, arena, segments[0], length, chunkSizePower, confined);
        }
        else
        {
            return new MultiSegmentImpl(resourceDescription, arena, segments, 0, length, chunkSizePower, confined);
        }
    }

    private MemorySegmentIndexInput(string resourceDescription, Arena arena, MemorySegment[] segments, long length, int chunkSizePower, bool confined) : base(resourceDescription)
    {
        this.arena = arena;
        this.segments = segments;
        this.length = length;
        this.chunkSizePower = chunkSizePower;
        this.confined = confined;
        this.chunkSizeMask = (1L << chunkSizePower) - 1L;
        this.curSegment = segments[0];
    }

    internal virtual void EnsureOpen()
    {
        if (curSegment == null)
        {
            throw AlreadyClosed(null);
        }
    }

    internal virtual void EnsureAccessible()
    {
        if (confined && curSegment.IsAccessibleBy(Thread.CurrentThread()) == false)
        {
            throw new InvalidOperationException("confined");
        }
    }

    // the unused parameter is just to silence javac about unused variables
    internal virtual Exception HandlePositionalIOOBE(Exception unused, string action, long pos)
    {
        if (pos < 0L)
        {
            return new ArgumentException(action + " negative position (pos=" + pos + "): " + this);
        }
        else
        {
            throw new System.IO.EndOfStreamException(action + " past EOF (pos=" + pos + "): " + this);
        }
    }

    internal virtual ObjectDisposedException AlreadyClosed(Exception e)
    {
        // we use NPE to signal if this input is closed (to not have checks everywhere). If NPE happens,
        // we check the "is closed" condition explicitly by checking that our "curSegment" is null.
        // Care must be taken to not leak the NPE to code outside MemorySegmentIndexInput!
        if (this.curSegment == null)
        {
            return new ObjectDisposedException("Already closed: " + this);
        }

        // in Java 22 or later we can check the isAlive status of all segments
        // (see https://bugs.openjdk.org/browse/JDK-8310644):
        if (Arrays.Stream(segments).AllMatch(((s) => s.Scope().IsAlive())) == false)
        {
            return new ObjectDisposedException("Already closed: " + this);
        }

        // fallback for Java 21: ISE can be thrown by MemorySegment and contains "closed" in message:
        if (e is InvalidOperationException && e.GetMessage() != null && e.GetMessage().Contains("closed"))
        {
            // the check is on message only, so preserve original cause for debugging:
            return new ObjectDisposedException("Already closed: " + this, e);
        }

        // otherwise rethrow unmodified NPE/ISE (as it possibly a bug with passing a null parameter to
        // the IndexInput method):
        throw e;
    }

    public override byte ReadByte()
    {
        try
        {
            byte v = curSegment.Get(LAYOUT_BYTE, curPosition);
            curPosition++;
            return v;
        }
        catch (IndexOutOfBoundsException e)
        {
            do
            {
                curSegmentIndex++;
                if (curSegmentIndex >= segments.Length)
                {
                    throw new System.IO.EndOfStreamException("read past EOF: " + this);
                }

                curSegment = segments[curSegmentIndex];
                curPosition = 0L;
            }
            while (curSegment.ByteSize() == 0L);
            byte v = curSegment.Get(LAYOUT_BYTE, curPosition);
            curPosition++;
            return v;
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        try
        {
            MemorySegment.Copy(curSegment, LAYOUT_BYTE, curPosition, b, offset, len);
            curPosition += len;
        }
        catch (IndexOutOfBoundsException e)
        {
            ReadBytesBoundary(b, offset, len);
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    private void ReadBytesBoundary(byte[] b, int offset, int len)
    {
        try
        {
            long curAvail = curSegment.ByteSize() - curPosition;
            while (len > curAvail)
            {
                MemorySegment.Copy(curSegment, LAYOUT_BYTE, curPosition, b, offset, (int)(curAvail));
                len -= curAvail;
                offset += curAvail;
                curSegmentIndex++;
                if (curSegmentIndex >= segments.Length)
                {
                    throw new System.IO.EndOfStreamException("read past EOF: " + this);
                }

                curSegment = segments[curSegmentIndex];
                curPosition = 0L;
                curAvail = curSegment.ByteSize();
            }

            MemorySegment.Copy(curSegment, LAYOUT_BYTE, curPosition, b, offset, len);
            curPosition += len;
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public override void ReadInts(int[] dst, int offset, int length)
    {
        try
        {
            MemorySegment.Copy(curSegment, LAYOUT_LE_INT, curPosition, dst, offset, length);
            curPosition += sizeof(int) * (long)(length);
        }
        catch (IndexOutOfBoundsException iobe)
        {
            base.ReadInts(dst, offset, length);
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public override void ReadLongs(long[] dst, int offset, int length)
    {
        try
        {
            MemorySegment.Copy(curSegment, LAYOUT_LE_LONG, curPosition, dst, offset, length);
            curPosition += sizeof(long) * (long)(length);
        }
        catch (IndexOutOfBoundsException iobe)
        {
            base.ReadLongs(dst, offset, length);
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public override void ReadFloats(float[] dst, int offset, int length)
    {
        try
        {
            MemorySegment.Copy(curSegment, LAYOUT_LE_FLOAT, curPosition, dst, offset, length);
            curPosition += sizeof(float) * (long)(length);
        }
        catch (IndexOutOfBoundsException iobe)
        {
            base.ReadFloats(dst, offset, length);
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public override short ReadShort()
    {
        try
        {
            short v = curSegment.Get(LAYOUT_LE_SHORT, curPosition);
            curPosition += sizeof(short);
            return v;
        }
        catch (IndexOutOfBoundsException e)
        {
            return base.ReadShort();
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public override int ReadInt()
    {
        try
        {
            int v = curSegment.Get(LAYOUT_LE_INT, curPosition);
            curPosition += sizeof(int);
            return v;
        }
        catch (IndexOutOfBoundsException e)
        {
            return base.ReadInt();
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public override int ReadVInt()
    {
        // this can make JVM less confused (see LUCENE-10366)
        return base.ReadVInt();
    }

    public override long ReadVLong()
    {
        // this can make JVM less confused (see LUCENE-10366)
        return base.ReadVLong();
    }

    public override long ReadLong()
    {
        try
        {
            long v = curSegment.Get(LAYOUT_LE_LONG, curPosition);
            curPosition += sizeof(long);
            return v;
        }
        catch (IndexOutOfBoundsException e)
        {
            return base.ReadLong();
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public override long GetFilePointer()
    {
        EnsureOpen();
        return (((long)(curSegmentIndex)) << chunkSizePower) + curPosition;
    }

    public override void Seek(long pos)
    {
        EnsureOpen();
        // we use >> here to preserve negative, so we will catch AIOOBE,
        // in case pos + offset overflows.
        int si = (int)((pos >> chunkSizePower));
        try
        {
            if (si != curSegmentIndex)
            {
                MemorySegment seg = segments[si];
                // write values, on exception all is unchanged
                this.curSegmentIndex = si;
                this.curSegment = seg;
            }

            this.curPosition = Objects.CheckIndex(pos & chunkSizeMask, curSegment.ByteSize() + 1);
        }
        catch (IndexOutOfBoundsException e)
        {
            throw HandlePositionalIOOBE(e, "seek", pos);
        }
    }

    public override void Prefetch(long offset, long length)
    {
        if (NATIVE_ACCESS.IsEmpty())
        {
            return;
        }

        EnsureOpen();
        Objects.CheckFromIndexSize(offset, length, Length());
        if (BitUtil.IsZeroOrPowerOfTwo(consecutivePrefetchHitCount++) == false)
        {
            // We've had enough consecutive hits on the page cache that this number is neither zero nor a
            // power of two. There is a good chance that a good chunk of this index input is cached in
            // physical memory. Let's skip the overhead of the madvise system call, we'll be trying again
            // on the next power of two of the counter.
            return;
        }

        NativeAccess nativeAccess = NATIVE_ACCESS.Get();
        Advise(offset, length, ((segment) =>
        {
            if (segment.IsLoaded() == false)
            {
                // We have a cache miss on at least one page, let's reset the counter.
                consecutivePrefetchHitCount = 0;
                nativeAccess.MadviseWillNeed(segment);
            }
        }));
    }

    internal virtual void Advise(long offset, long length, IOConsumer<MemorySegment> advice)
    {
        if (NATIVE_ACCESS.IsEmpty())
        {
            return;
        }

        EnsureOpen();
        Objects.CheckFromIndexSize(offset, length, Length());
        NativeAccess nativeAccess = NATIVE_ACCESS.Get();
        try
        {
            MemorySegment segment = segments[(int)((offset >> chunkSizePower))];
            offset &= chunkSizeMask;
            // Compute the intersection of the current segment and the region that should be advised.
            if (offset + length > segment.ByteSize())
            {
                // Only advise bytes that are stored in the current segment. There may be bytes on the
                // next segment but this case is rare enough that we don't try to optimize it and keep
                // things simple instead.
                length = segment.ByteSize() - offset;
            }

            // Now align offset with the page size, this is required for madvise.
            // Compute the offset of the current position in the OS's page.
            long offsetInPage = (segment.Address() + offset) % nativeAccess.GetPageSize();
            offset -= offsetInPage;
            length += offsetInPage;
            if (offset < 0)
            {
                // The start of the page is before the start of this segment, ignore the first page.
                offset += nativeAccess.GetPageSize();
                length -= nativeAccess.GetPageSize();
                if (length <= 0)
                {
                    // This segment has no data beyond the first page.
                    return;
                }
            }

            MemorySegment advisedSlice = segment.AsSlice(offset, length);
            advice.Accept(advisedSlice);
        }
        catch (IndexOutOfBoundsException e)
        {
            throw new System.IO.EndOfStreamException("Read past EOF: " + this);
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public virtual byte ReadByte(long pos)
    {
        try
        {
            int si = (int)((pos >> chunkSizePower));
            return segments[si].Get(LAYOUT_BYTE, pos & chunkSizeMask);
        }
        catch (IndexOutOfBoundsException ioobe)
        {
            throw HandlePositionalIOOBE(ioobe, "read", pos);
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public override void ReadGroupVInt(long[] dst, int offset)
    {
        try
        {
            int len = GroupVIntUtil.ReadGroupVInt(this, curSegment.ByteSize() - curPosition, ((p) => curSegment.Get(LAYOUT_LE_INT, p)), curPosition, dst, offset);
            curPosition += len;
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public virtual void ReadBytes(long pos, byte[] b, int offset, int len)
    {
        try
        {
            int si = (int)((pos >> chunkSizePower));
            pos = pos & chunkSizeMask;
            long curAvail = segments[si].ByteSize() - pos;
            while (len > curAvail)
            {
                MemorySegment.Copy(segments[si], LAYOUT_BYTE, pos, b, offset, (int)(curAvail));
                len -= curAvail;
                offset += curAvail;
                si++;
                if (si >= segments.Length)
                {
                    throw new System.IO.EndOfStreamException("read past EOF: " + this);
                }

                pos = 0L;
                curAvail = segments[si].ByteSize();
            }

            MemorySegment.Copy(segments[si], LAYOUT_BYTE, pos, b, offset, len);
        }
        catch (IndexOutOfBoundsException ioobe)
        {
            throw HandlePositionalIOOBE(ioobe, "read", pos);
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    // used only by random access methods to handle reads across boundaries
    private void SetPos(long pos, int si)
    {
        try
        {
            MemorySegment seg = segments[si];
            // write values, on exception above all is unchanged
            this.curPosition = pos & chunkSizeMask;
            this.curSegmentIndex = si;
            this.curSegment = seg;
        }
        catch (IndexOutOfBoundsException ioobe)
        {
            throw HandlePositionalIOOBE(ioobe, "read", pos);
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public virtual short ReadShort(long pos)
    {
        int si = (int)((pos >> chunkSizePower));
        try
        {
            return segments[si].Get(LAYOUT_LE_SHORT, pos & chunkSizeMask);
        }
        catch (IndexOutOfBoundsException ioobe)
        {
            // either it's a boundary, or read past EOF, fall back:
            SetPos(pos, si);
            return ReadShort();
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public virtual int ReadInt(long pos)
    {
        int si = (int)((pos >> chunkSizePower));
        try
        {
            return segments[si].Get(LAYOUT_LE_INT, pos & chunkSizeMask);
        }
        catch (IndexOutOfBoundsException ioobe)
        {
            // either it's a boundary, or read past EOF, fall back:
            SetPos(pos, si);
            return ReadInt();
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public virtual long ReadLong(long pos)
    {
        int si = (int)((pos >> chunkSizePower));
        try
        {
            return segments[si].Get(LAYOUT_LE_LONG, pos & chunkSizeMask);
        }
        catch (IndexOutOfBoundsException ioobe)
        {
            // either it's a boundary, or read past EOF, fall back:
            SetPos(pos, si);
            return ReadLong();
        }
        catch (NullReferenceException e)
        {
            throw AlreadyClosed(e);
        }
        catch (InvalidOperationException e)
        {
            throw AlreadyClosed(e);
        }
    }

    public override long Length()
    {
        return length;
    }

    public override MemorySegmentIndexInput Clone()
    {
        MemorySegmentIndexInput clone = BuildSlice((string)(null), 0L, this.length);
        try
        {
            clone.Seek(GetFilePointer());
        }
        catch (System.IO.IOException ioe)
        {
            throw new InvalidOperationException(ioe);
        }

        return clone;
    }

    /// <summary>
    /// Creates a slice of this index input, with the given description, offset, and length. The slice
    /// is seeked to the beginning.
    /// </summary>
    public override MemorySegmentIndexInput Slice(string sliceDescription, long offset, long length)
    {
        if (offset < 0 || length < 0 || offset + length > this.length)
        {
            throw new ArgumentException("slice() " + sliceDescription + " out of bounds: offset=" + offset + ",length=" + length + ",fileLength=" + this.length + ": " + this);
        }

        return BuildSlice(sliceDescription, offset, length);
    }

    public override MemorySegmentIndexInput Slice(string sliceDescription, long offset, long length, ReadAdvice advice)
    {
        MemorySegmentIndexInput slice = Slice(sliceDescription, offset, length);
        if (NATIVE_ACCESS.IsPresent())
        {
            NativeAccess nativeAccess = NATIVE_ACCESS.Get();
            slice.Advise(0, slice.length, ((segment) =>
            {
                nativeAccess.Madvise(segment, advice);
            }));
        }

        return slice;
    }

    /// <summary>
    /// Builds the actual sliced IndexInput (may apply extra offset in subclasses). *
    /// </summary>
    internal virtual MemorySegmentIndexInput BuildSlice(string sliceDescription, long offset, long length)
    {
        EnsureOpen();
        EnsureAccessible();
        long sliceEnd = offset + length;
        int startIndex = (int)((offset >>> chunkSizePower));
        int endIndex = (int)((sliceEnd >>> chunkSizePower));
        // we always allocate one more slice, the last one may be a 0 byte one after truncating with
        // asSlice():
        MemorySegment[] slices = ArrayUtil.CopyOfSubArray(segments, startIndex, endIndex + 1);
        // set the last segment's limit for the sliced view.
        slices[slices.Length - 1] = slices[slices.Length - 1].AsSlice(0L, sliceEnd & chunkSizeMask);
        offset = offset & chunkSizeMask;
        string newResourceDescription = GetFullSliceDescription(sliceDescription);
        if (slices.Length == 1)
        {
            return new SingleSegmentImpl(newResourceDescription, null, slices[0].AsSlice(offset, length), length, chunkSizePower, confined);
        }
        else
        {
            return new MultiSegmentImpl(newResourceDescription, null, slices, offset, length, chunkSizePower, confined);
        }
    }

    internal static bool CheckIndex(long index, long length)
    {
        return index >= 0 && index < length;
    }

    public override void Dispose()
    {
        if (curSegment == null)
        {
            return;
        }

        // the master IndexInput has an Arena and is able
        // to release all resources (unmap segments) - a
        // side effect is that other threads still using clones
        // will throw IllegalStateException
        if (arena != null)
        {
            while (arena.Scope().IsAlive())
            {
                try
                {
                    arena.Dispose();
                    break;
                }
                catch (InvalidOperationException e)
                {
                    Thread.OnSpinWait();
                }
            }
        }

        // make sure all accesses to this IndexInput instance throw NPE:
        curSegment = null;
        DummyArrays.Fill(segments, null);
    }

    /// <summary>
    /// Optimization of MemorySegmentIndexInput for when there is only one segment.
    /// </summary>
    internal sealed class SingleSegmentImpl : MemorySegmentIndexInput
    {
        internal SingleSegmentImpl(string resourceDescription, Arena arena, MemorySegment segment, long length, int chunkSizePower, bool confined) : base(resourceDescription, arena, new MemorySegment[] { segment }, length, chunkSizePower, confined)
        {
            this.curSegmentIndex = 0;
        }

        public override void Seek(long pos)
        {
            EnsureOpen();
            try
            {
                curPosition = Objects.CheckIndex(pos, length + 1);
            }
            catch (IndexOutOfBoundsException e)
            {
                throw HandlePositionalIOOBE(e, "seek", pos);
            }
        }

        public override long GetFilePointer()
        {
            EnsureOpen();
            return curPosition;
        }

        public override byte ReadByte(long pos)
        {
            try
            {
                return curSegment.Get(LAYOUT_BYTE, pos);
            }
            catch (IndexOutOfBoundsException e)
            {
                throw HandlePositionalIOOBE(e, "read", pos);
            }
            catch (NullReferenceException e)
            {
                throw AlreadyClosed(e);
            }
            catch (InvalidOperationException e)
            {
                throw AlreadyClosed(e);
            }
        }

        public override void ReadBytes(long pos, byte[] bytes, int offset, int length)
        {
            try
            {
                MemorySegment.Copy(curSegment, LAYOUT_BYTE, pos, bytes, offset, length);
            }
            catch (IndexOutOfBoundsException e)
            {
                throw HandlePositionalIOOBE(e, "read", pos);
            }
            catch (NullReferenceException e)
            {
                throw AlreadyClosed(e);
            }
            catch (InvalidOperationException e)
            {
                throw AlreadyClosed(e);
            }
        }

        public override short ReadShort(long pos)
        {
            try
            {
                return curSegment.Get(LAYOUT_LE_SHORT, pos);
            }
            catch (IndexOutOfBoundsException e)
            {
                throw HandlePositionalIOOBE(e, "read", pos);
            }
            catch (NullReferenceException e)
            {
                throw AlreadyClosed(e);
            }
            catch (InvalidOperationException e)
            {
                throw AlreadyClosed(e);
            }
        }

        public override int ReadInt(long pos)
        {
            try
            {
                return curSegment.Get(LAYOUT_LE_INT, pos);
            }
            catch (IndexOutOfBoundsException e)
            {
                throw HandlePositionalIOOBE(e, "read", pos);
            }
            catch (NullReferenceException e)
            {
                throw AlreadyClosed(e);
            }
            catch (InvalidOperationException e)
            {
                throw AlreadyClosed(e);
            }
        }

        public override long ReadLong(long pos)
        {
            try
            {
                return curSegment.Get(LAYOUT_LE_LONG, pos);
            }
            catch (IndexOutOfBoundsException e)
            {
                throw HandlePositionalIOOBE(e, "read", pos);
            }
            catch (NullReferenceException e)
            {
                throw AlreadyClosed(e);
            }
            catch (InvalidOperationException e)
            {
                throw AlreadyClosed(e);
            }
        }

        public override MemorySegment SegmentSliceOrNull(long pos, long len)
        {
            try
            {
                Objects.CheckIndex(pos + len, this.length + 1);
                return curSegment.AsSlice(pos, len);
            }
            catch (IndexOutOfBoundsException e)
            {
                throw HandlePositionalIOOBE(e, "segmentSliceOrNull", pos);
            }
        }
    }

    /// <summary>
    /// This class adds offset support to MemorySegmentIndexInput, which is needed for slices.
    /// </summary>
    internal sealed class MultiSegmentImpl : MemorySegmentIndexInput
    {
        private readonly long offset;
        internal MultiSegmentImpl(string resourceDescription, Arena arena, MemorySegment[] segments, long offset, long length, int chunkSizePower, bool confined) : base(resourceDescription, arena, segments, length, chunkSizePower, confined)
        {
            this.offset = offset;
            try
            {
                Seek(0L);
            }
            catch (System.IO.IOException ioe)
            {
                throw new InvalidOperationException(ioe);
            }

            if (!(curSegment != null && curSegmentIndex >= 0))
                Debug.Fail("curSegment!=null&&curSegmentIndex>=0");
        }

        internal override Exception HandlePositionalIOOBE(Exception unused, string action, long pos)
        {
            return base.HandlePositionalIOOBE(unused, action, pos - offset);
        }

        public override void Seek(long pos)
        {
            if (!(pos >= 0L))
                Debug.Fail("negative position");
            base.Seek(pos + offset);
        }

        public override long GetFilePointer()
        {
            return base.GetFilePointer() - offset;
        }

        public override byte ReadByte(long pos)
        {
            return base.ReadByte(pos + offset);
        }

        public override void ReadBytes(long pos, byte[] bytes, int offset, int length)
        {
            base.ReadBytes(pos + this.offset, bytes, offset, length);
        }

        public override short ReadShort(long pos)
        {
            return base.ReadShort(pos + offset);
        }

        public override int ReadInt(long pos)
        {
            return base.ReadInt(pos + offset);
        }

        public override long ReadLong(long pos)
        {
            return base.ReadLong(pos + offset);
        }

        public override MemorySegment SegmentSliceOrNull(long pos, long len)
        {
            if (pos + len > length)
            {
                throw HandlePositionalIOOBE(null, "segmentSliceOrNull", pos);
            }

            pos = pos + offset;
            int si = (int)((pos >> chunkSizePower));
            MemorySegment seg = segments[si];
            long segOffset = pos & chunkSizeMask;
            if (CheckIndex(segOffset + len, seg.ByteSize() + 1))
            {
                return seg.AsSlice(segOffset, len);
            }

            return null;
        }

        internal override MemorySegmentIndexInput BuildSlice(string sliceDescription, long ofs, long length)
        {
            return base.BuildSlice(sliceDescription, this.offset + ofs, length);
        }
    }

    public abstract System.MemorySegment SegmentSliceOrNull(long pos, long len);
    Org.Apache.Lucene.Store.MemorySegmentAccessInput Org.Apache.Lucene.Store.MemorySegmentAccessInput.Clone()
    {
        return Clone();
    }

    object System.ICloneable.Clone()
    {
        return Clone();
    }
}