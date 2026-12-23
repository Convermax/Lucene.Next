using Lucene.Util;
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

namespace Lucene.Store;
internal abstract class MemorySegmentIndexInput : IndexInput, MemorySegmentAccessInput
{
    internal static readonly ValueLayout.OfByte LAYOUT_BYTE = ValueLayout.JAVA_BYTE;
    internal static readonly ValueLayout.OfShort LAYOUT_LE_SHORT = ValueLayout.JAVA_SHORT_UNALIGNED.WithOrder(ByteOrder.LittleEndian);
    internal static readonly ValueLayout.OfInt LAYOUT_LE_INT = ValueLayout.JAVA_INT_UNALIGNED.WithOrder(ByteOrder.LittleEndian);
    internal static readonly ValueLayout.OfLong LAYOUT_LE_LONG = ValueLayout.JAVA_LONG_UNALIGNED.WithOrder(ByteOrder.LittleEndian);
    internal static readonly ValueLayout.OfFloat LAYOUT_LE_FLOAT = ValueLayout.JAVA_FLOAT_UNALIGNED.WithOrder(ByteOrder.LittleEndian);
    private static readonly Optional<NativeAccess> NATIVE_ACCESS = NativeAccess.GetImplementation();
    internal readonly long length;
    internal readonly long chunkSizeMask;
    internal readonly int chunkSizePower;
    internal readonly bool confined;
    internal readonly Arena arena;
    internal readonly MemorySegment[] segments;
    internal readonly Func<Lucene.Store.IOContext, ReadAdvice> toReadAdvice;
    internal readonly PrefetchBackoff backoff;
    // the advice applied when this input was opened or sliced, or null if any advice reads the same
    internal readonly ReadAdvice? readAdvice;

    internal int curSegmentIndex = -1;
    internal MemorySegment curSegment; // redundant for speed: segments[curSegmentIndex], also marker if closed!
    // relative to curSegment, not globally
    internal long curPosition;
    internal int prefetchCalls; // this input's own count, starting at nextCounterStart(); see PrefetchBackoff

    public static MemorySegmentIndexInput NewInstance(string resourceDescription, Arena arena, MemorySegment[] segments, long length, int chunkSizePower, bool confined, Func<Lucene.Store.IOContext, ReadAdvice> toReadAdvice, ReadAdvice? readAdvice)
    {
        if (Asserts.Enabled && !(DummyArrays.Stream(segments).Map(v=>v.GetScope()).AllMatch(arena.Scope().Equals)))
            throw new InvalidOperationException("Arrays.Stream(segments).Map(MemorySegment.Scope()).AllMatch(arena.Scope().Equals())");
        PrefetchBackoff backoff = new PrefetchBackoff();
        if (segments.Length == 1)
        {
            return new SingleSegmentImpl(resourceDescription, arena, segments[0], length, chunkSizePower, confined, toReadAdvice, readAdvice, backoff);
        }
        else
        {
            return new MultiSegmentImpl(resourceDescription, arena, segments, 0, length, chunkSizePower, confined, toReadAdvice, readAdvice, backoff);
        }
    }

    private MemorySegmentIndexInput(string resourceDescription, Arena arena, MemorySegment[] segments, long length, int chunkSizePower, bool confined, Func<Lucene.Store.IOContext, ReadAdvice> toReadAdvice, ReadAdvice? readAdvice, PrefetchBackoff backoff) : base(resourceDescription)
    {
        this.arena = arena;
        this.segments = segments;
        this.length = length;
        this.chunkSizePower = chunkSizePower;
        this.confined = confined;
        this.chunkSizeMask = (1L << chunkSizePower) - 1L;
        this.curSegment = segments[0];
        this.toReadAdvice = toReadAdvice;
        this.backoff = backoff;
        this.prefetchCalls = backoff.NextCounterStart();
        this.readAdvice = readAdvice;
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
        if (confined && curSegment.IsAccessibleBy(Thread.CurrentThread) == false)
        {
            throw new InvalidOperationException("confined");
        }
    }

    internal virtual Exception HandlePositionalIOOBE(string action, long pos)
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

        //// in Java 22 or later we can check the isAlive status of all segments
        //// (see https://bugs.openjdk.org/browse/JDK-8310644):
        //if (DummyArrays.Stream(segments).AnyMatch(Not(((s) => s.Scope().IsAlive()))))
        //{
        //    return new ObjectDisposedException("Already closed: " + this);
        //}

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
        catch (IndexOutOfRangeException _)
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
        catch (IndexOutOfRangeException _)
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
                len -= (int)curAvail;
                offset += (int)curAvail;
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
        catch (IndexOutOfRangeException _)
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
        catch (IndexOutOfRangeException _)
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
        catch (IndexOutOfRangeException _)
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
        catch (IndexOutOfRangeException _)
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

    public override void ReadShorts(short[] dst, int offset, int length)
    {
        try
        {
            MemorySegment.Copy(curSegment, LAYOUT_LE_SHORT, curPosition, dst, offset, length);
            curPosition += sizeof(short) * (long)length;
        }
        catch (IndexOutOfRangeException _)
        {
            base.ReadShorts(dst, offset, length);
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
        catch (IndexOutOfRangeException _)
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

    // HotSpot inlines the reads of single bytes, .NET does not: both fetch eight at once, unless the segment ends.
    public override int ReadVInt()
    {
        MemorySegment segment = curSegment;
        if (segment != null && segment.ByteSize() - curPosition >= sizeof(long))
        {
            long bytes = segment.Get(LAYOUT_LE_LONG, curPosition);
            int value = (int)bytes & 0x7F;
            int length = 1;
            for (; (bytes & 0x80) != 0 && length < 5; length++)
            {
                bytes >>>= 8;
                value |= ((int)bytes & 0x7F) << (7 * length);
            }

            // the fifth byte has four bits left, the slow way says what is wrong with others
            if ((bytes & 0xFF) < (length == 5 ? 0x10 : 0x80))
            {
                curPosition += length;
                return value;
            }
        }

        return base.ReadVInt();
    }

    public override long ReadVLong()
    {
        MemorySegment segment = curSegment;
        if (segment != null && segment.ByteSize() - curPosition >= sizeof(long))
        {
            long bytes = segment.Get(LAYOUT_LE_LONG, curPosition);
            long value = bytes & 0x7F;
            int length = 1;
            for (; (bytes & 0x80) != 0 && length < sizeof(long); length++)
            {
                bytes >>>= 8;
                value |= (bytes & 0x7F) << (7 * length);
            }

            if ((bytes & 0x80) == 0)
            {
                curPosition += length;
                return value;
            }
        }

        return base.ReadVLong();
    }

    /// <summary>
    /// Reads all of them in one call, or none and returns false when the segment may end before.
    /// </summary>
    /// <remarks>@seeGroupVIntUtil#readGroupVInts</remarks>
    internal bool ReadGroupVInts(int[] dst, int limit)
    {
        MemorySegment segment = curSegment;
        if (segment == null || segment.ByteSize() - curPosition < 5L * limit)
        {
            return false;
        }

        curPosition += segment.Decode(curPosition, GroupVIntUtil.DECODER, dst, limit);
        return true;
    }

    public override long ReadLong()
    {
        try
        {
            long v = curSegment.Get(LAYOUT_LE_LONG, curPosition);
            curPosition += sizeof(long);
            return v;
        }
        catch (IndexOutOfRangeException _)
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
        catch (IndexOutOfRangeException _)
        {
            throw HandlePositionalIOOBE("seek", pos);
        }
    }

    public override bool Prefetch(long offset, long length)
    {
        if (NATIVE_ACCESS.IsEmpty())
        {
            return false;
        }

        EnsureOpen();
        if (backoff.ShouldProbe(++prefetchCalls) == false)
        {
            return false;
        }

        NativeAccess nativeAccess = NATIVE_ACCESS.Get();
        return Advise(offset, length, ((segment) =>
        {
            if (segment.IsLoaded())
            {
                backoff.OnHit();
                return false;
            }

            backoff.OnMiss();
            nativeAccess.MadviseWillNeed(segment);
            return true;
        }));
    }

    public override bool IsEfficientFor(Lucene.Store.IOContext context)
    {
        if (NATIVE_ACCESS.IsEmpty() || readAdvice == null)
        {
            return true;
        }

        // only random and sequential reads get inputs of their own
        ReadAdvice advice = toReadAdvice(context);
        return readAdvice switch
        {
            ReadAdvice.RANDOM => advice != ReadAdvice.SEQUENTIAL,
            ReadAdvice.SEQUENTIAL => advice != ReadAdvice.RANDOM,
            ReadAdvice.NORMAL => true
        };
    }

    internal virtual bool Advise(long offset, long length, IOFunction<MemorySegment, bool> advice)
    {
        if (NATIVE_ACCESS.IsEmpty())
        {
            return false;
        }

        EnsureOpen();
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
                    return false;
                }
            }

            MemorySegment advisedSlice = segment.AsSlice(offset, length);
            return advice(advisedSlice);
        }
        catch (IndexOutOfRangeException _)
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

    public override Optional<bool> IsLoaded()
    {
        bool isLoaded = true;
        foreach (MemorySegment seg in segments)
        {
            if (seg.IsLoaded() == false)
            {
                isLoaded = false;
                break;
            }
        }

        if (Constants.WINDOWS && isLoaded == false)
        {
            // see https://github.com/apache/lucene/issues/14050
            return Optional<bool>.Empty();
        }

        return Optional<bool>.Of(isLoaded);
    }

    public virtual byte ReadByte(long pos)
    {
        try
        {
            int si = (int)((pos >> chunkSizePower));
            return segments[si].Get(LAYOUT_BYTE, pos & chunkSizeMask);
        }
        catch (IndexOutOfRangeException _)
        {
            throw HandlePositionalIOOBE("read", pos);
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
                len -= (int)curAvail;
                offset += (int)curAvail;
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
        catch (IndexOutOfRangeException _)
        {
            throw HandlePositionalIOOBE("read", pos);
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
        catch (IndexOutOfRangeException _)
        {
            throw HandlePositionalIOOBE("read", pos);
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
        catch (IndexOutOfRangeException _)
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
        catch (IndexOutOfRangeException _)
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
        catch (IndexOutOfRangeException _)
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
        EnsureOpen();
        EnsureAccessible();
        MemorySegmentIndexInput clone;
        if (segments.Length == 1)
        {
            // a segment of its own, which remembers the thread that reads it
            clone = new SingleSegmentImpl(ToString(), null, segments[0]?.AsSlice(0, length), length, chunkSizePower, confined, toReadAdvice, readAdvice, backoff);
        }
        else
        {
            clone = new MultiSegmentImpl(ToString(), null, segments, ((MultiSegmentImpl)(this)).offset, length, chunkSizePower, confined, toReadAdvice, readAdvice, backoff);
        }

        try
        {
            clone.Seek(GetFilePointer());
        }
        catch (System.IO.IOException ioe)
        {
            throw new InvalidOperationException(nameof(IOException), ioe);
        }

        return clone;
    }

    /// <summary>
    /// Creates a slice of this index input, with the given description, offset, and length. The slice
    /// is seek()ed to the beginning.
    /// </summary>
    public override MemorySegmentIndexInput Slice(string sliceDescription, long offset, long length)
    {
        return SliceWithAdvice(sliceDescription, offset, length, readAdvice);
    }

    private MemorySegmentIndexInput SliceWithAdvice(string sliceDescription, long offset, long length, ReadAdvice? readAdvice)
    {
        if ((length | offset) < 0 || length > this.length - offset)
        {
            throw new ArgumentException("slice() " + sliceDescription + " out of bounds: offset=" + offset + ",length=" + length + ",fileLength=" + this.length + ": " + this);
        }

        return BuildSlice(sliceDescription, offset, length, readAdvice);
    }

    public override MemorySegmentIndexInput Slice(string sliceDescription, long offset, long length, Lucene.Store.IOContext context)
    {
        ReadAdvice advice = toReadAdvice.Apply(context);
        if (NATIVE_ACCESS.IsEmpty() || advice == ReadAdvice.NORMAL)
        {
            // No need to madvise with a normal advice, since it's the OS' default.
            return Slice(sliceDescription, offset, length);
        }

        NativeAccess nativeAccess = NATIVE_ACCESS.Get();
        if (length < nativeAccess.GetPageSize())
        {
            // Only set the read advice if the inner file is large enough. Otherwise the cons are likely
            // outweighing the pros as we're:
            //  - potentially overriding the advice of other files that share the same pages,
            //  - paying the cost of a madvise system call for little value.
            // We could align inner files with the page size to avoid the first issue, but again the
            // pros don't clearly overweigh the cons.
            return SliceWithAdvice(sliceDescription, offset, length, null);
        }

        MemorySegmentIndexInput slice = SliceWithAdvice(sliceDescription, offset, length, advice);
        slice.Advise(0, slice.length, ((segment) =>
        {
            nativeAccess.Madvise(segment, advice);
            return true;
        }));
        return slice;
    }

    /// <summary>
    /// Builds the actual sliced IndexInput (may apply extra offset in subclasses). *
    /// </summary>
    internal virtual MemorySegmentIndexInput BuildSlice(string sliceDescription, long offset, long length, ReadAdvice? readAdvice)
    {
        EnsureOpen();
        EnsureAccessible();
        MemorySegment[] slices;
        bool isClone = offset == 0 && length == this.length;
        if (isClone)
        {
            slices = segments;
        }
        else
        {
            long sliceEnd = offset + length;
            int startIndex = (int)((offset >>> chunkSizePower));
            int endIndex = (int)((sliceEnd >>> chunkSizePower));
            // we always allocate one more slice, the last one may be a 0 byte one after truncating with
            // asSlice():
            slices = ArrayUtil.CopyOfSubArray(segments, startIndex, endIndex + 1);
            // set the last segment's limit for the sliced view.
            slices[slices.Length - 1] = slices[slices.Length - 1].AsSlice(0L, sliceEnd & chunkSizeMask);
            offset = offset & chunkSizeMask;
        }

        string newResourceDescription = GetFullSliceDescription(sliceDescription);
        if (slices.Length == 1)
        {
            return new SingleSegmentImpl(newResourceDescription, null, slices[0]?.AsSlice(offset, length), length, chunkSizePower, confined, toReadAdvice, readAdvice, backoff);
        }
        else
        {
            return new MultiSegmentImpl(newResourceDescription, null, slices, offset, length, chunkSizePower, confined, toReadAdvice, readAdvice, backoff);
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
                catch (InvalidOperationException _)
                {
                    ThreadingUtils.OnSpinWait();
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
        internal SingleSegmentImpl(string resourceDescription, Arena arena, MemorySegment segment, long length, int chunkSizePower, bool confined, Func<Lucene.Store.IOContext, ReadAdvice> toReadAdvice, ReadAdvice? readAdvice, PrefetchBackoff backoff) : base(resourceDescription, arena, new MemorySegment[] { segment }, length, chunkSizePower, confined, toReadAdvice, readAdvice, backoff)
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
            catch (IndexOutOfRangeException _)
            {
                throw HandlePositionalIOOBE("seek", pos);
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
            catch (IndexOutOfRangeException _)
            {
                throw HandlePositionalIOOBE("read", pos);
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
            catch (IndexOutOfRangeException _)
            {
                throw HandlePositionalIOOBE("read", pos);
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
            catch (IndexOutOfRangeException _)
            {
                throw HandlePositionalIOOBE("read", pos);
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
            catch (IndexOutOfRangeException _)
            {
                throw HandlePositionalIOOBE("read", pos);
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
            catch (IndexOutOfRangeException _)
            {
                throw HandlePositionalIOOBE("read", pos);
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
            catch (IndexOutOfRangeException _)
            {
                throw HandlePositionalIOOBE("segmentSliceOrNull", pos);
            }
        }

        public override bool Prefetch(long offset, long length)
        {
            Objects.CheckFromIndexSize(offset, length, this.length);
            return base.Prefetch(offset, length);
        }
    }

    /// <summary>
    /// This class adds offset support to MemorySegmentIndexInput, which is needed for slices.
    /// </summary>
    internal sealed class MultiSegmentImpl : MemorySegmentIndexInput
    {
        internal readonly long offset;
        internal MultiSegmentImpl(string resourceDescription, Arena arena, MemorySegment[] segments, long offset, long length, int chunkSizePower, bool confined, Func<Lucene.Store.IOContext, ReadAdvice> toReadAdvice, ReadAdvice? readAdvice, PrefetchBackoff backoff) : base(resourceDescription, arena, segments, length, chunkSizePower, confined, toReadAdvice, readAdvice, backoff)
        {
            this.offset = offset;
            try
            {
                Seek(0L);
            }
            catch (System.IO.IOException ioe)
            {
                throw new InvalidOperationException(nameof(IOException), ioe);
            }

            if (Asserts.Enabled && !(curSegment != null && curSegmentIndex >= 0))
                throw new InvalidOperationException("curSegment!=null&&curSegmentIndex>=0");
        }

        internal override Exception HandlePositionalIOOBE(string action, long pos)
        {
            return base.HandlePositionalIOOBE(action, pos - offset);
        }

        public override void Seek(long pos)
        {
            if (Asserts.Enabled && !(pos >= 0L))
                throw new InvalidOperationException("negative position");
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
                throw HandlePositionalIOOBE("segmentSliceOrNull", pos);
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

        internal override MemorySegmentIndexInput BuildSlice(string sliceDescription, long ofs, long length, ReadAdvice? readAdvice)
        {
            return base.BuildSlice(sliceDescription, this.offset + ofs, length, readAdvice);
        }

        public override bool Prefetch(long offset, long length)
        {
            Objects.CheckFromIndexSize(offset, length, this.length);
            return base.Prefetch(this.offset + offset, length);
        }
    }

    public abstract System.MemorySegment SegmentSliceOrNull(long pos, long len);
    Lucene.Store.MemorySegmentAccessInput Lucene.Store.MemorySegmentAccessInput.Clone()
    {
        return Clone();
    }

    object System.ICloneable.Clone()
    {
        return Clone();
    }
}