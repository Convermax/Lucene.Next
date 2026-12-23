

using J2N;
using J2N.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.CompilerServices;

namespace System;

public interface MemorySegment
{
    long Address();
    MemorySegment AsSlice(long offset, long length);
    long ByteSize();
    byte Get(ValueLayout.OfByte layout, long i);
    int Get(ValueLayout.OfInt layout, long i);
    long Get(ValueLayout.OfLong layout, long i);
    short Get(ValueLayout.OfShort layout, long i);
    MemorySegment.SegmentScope GetScope();
    bool IsAccessibleBy(Thread currentThread);
    bool IsLoaded();
    void Load();

    public class Scope
    {

    }
    public class SegmentScope : Scope
    {
        private Arena arena;

        public SegmentScope(Arena arena)
        {
            this.arena = arena;
        }

        public bool IsAlive()
        {
            return !arena.IsDisposed;
        }
    }

    void Copy(ValueLayout.OfByte bl, long curPosition, byte[] b, int offset, int curAvail);
    void Copy<T>(ByteOrder order, long curPosition, T[] b, int offset, int curAvail) where T : unmanaged;

    public static void Copy(MemorySegment curSegment, ValueLayout.OfByte bl, long curPosition, byte[] b, int offset, int curAvail)
    {
        curSegment.Copy(bl, curPosition, b, offset, curAvail);
    }
    public static void Copy(MemorySegment curSegment, ValueLayout.OfShort lAYOUT_BYTE, long curPosition, short[] b, int offset, int curAvail)
    {
        curSegment.Copy(lAYOUT_BYTE.order, curPosition, b, offset, curAvail);
    }
    public static void Copy(MemorySegment curSegment, ValueLayout.OfInt lAYOUT_BYTE, long curPosition, int[] b, int offset, int curAvail)
    {
        curSegment.Copy(lAYOUT_BYTE.order, curPosition, b, offset, curAvail);
    }
    public static void Copy(MemorySegment curSegment, ValueLayout.OfFloat lAYOUT_BYTE, long curPosition, float[] b, int offset, int curAvail)
    {
        curSegment.Copy(lAYOUT_BYTE.order, curPosition, b, offset, curAvail);
    }
    public static void Copy(MemorySegment curSegment, ValueLayout.OfLong lAYOUT_BYTE, long curPosition, long[] b, int offset, int curAvail)
    {
        curSegment.Copy(lAYOUT_BYTE.order, curPosition, b, offset, curAvail);
    }
    public static MemorySegment? OfArray(byte[] queryVector)
    {
        throw new NotImplementedException();
    }
}

public class MemorySegmentImpl : MemorySegment
{
    private MemoryMappedViewAccessor vStream;
    private readonly Arena arena;
    private readonly long startOffset;
    private readonly long segSize;
    private readonly bool[] loadedState;

    public MemorySegmentImpl(MemoryMappedViewAccessor vStream, Arena arena, long startOffset, long segSize)
        : this(vStream, arena, startOffset, segSize, ownsView: true, new bool[1])
    {
    }

    // Only the segment that mapped the view releases it. Slices and clones share that view and are
    // created per read, so subscribing each one would grow the arena's handler list without bound.
    private MemorySegmentImpl(MemoryMappedViewAccessor vStream, Arena arena, long startOffset, long segSize, bool ownsView, bool[] loadedState)
    {
        if (ownsView)
        {
            arena.OnDispose += OnDispose;
        }

        this.vStream = vStream;
        this.arena = arena;
        this.startOffset = startOffset;
        this.segSize = segSize;
        this.loadedState = loadedState;
    }

    private void OnDispose(object sender, EventArgs e)
    {
        vStream.Dispose();
    }

    public void Copy(ValueLayout.OfByte bl, long curPosition, byte[] b, int offset, int curAvail)
    {
        if (b is null)
            throw new NullReferenceException();
        if (this.segSize - curPosition < curAvail)
            throw new IndexOutOfRangeException();
        // The accessor rejects the position at its end, even to read nothing.
        if (curAvail > 0)
            this.vStream.ReadArray(curPosition + this.startOffset, b, offset, curAvail);
    }
    public void Copy<T>(ByteOrder order, long curPosition, T[] b, int offset, int curAvail) where T : unmanaged
    {
        if (b is null)
            throw new NullReferenceException();
        if (this.segSize - curPosition < (long)curAvail * Unsafe.SizeOf<T>())
            throw new IndexOutOfRangeException();

        if (order == ByteOrder.NativeOrder)
        {
            if (curAvail > 0)
                this.vStream.ReadArray(curPosition + this.startOffset, b, offset, curAvail);
            return;
        }
        throw new NotImplementedException();
    }


    public long Address()
    {
        return vStream.SafeMemoryMappedViewHandle.DangerousGetHandle() + vStream.PointerOffset + startOffset;
    }

    public MemorySegment AsSlice(long offset, long length)
    {
        return new MemorySegmentImpl(vStream, arena, offset + startOffset, length, ownsView: false, loadedState);
    }

    public long ByteSize()
    {
        return segSize;
    }
    public byte Get(ValueLayout.OfByte layout, long i)
    {
        if (i < 0 || segSize - i < 1)
            throw new IndexOutOfRangeException();
        return vStream.ReadByte(i + startOffset);

    }
    public int Get(ValueLayout.OfInt layout, long i)
    {
        if (i < 0 || segSize - i < 4)
            throw new IndexOutOfRangeException();
        return vStream.ReadInt32(i + startOffset);
    }
    public short Get(ValueLayout.OfShort layout, long i)
    {
        if (i < 0 || segSize - i < 2)
            throw new IndexOutOfRangeException();

        return vStream.ReadInt16(i + startOffset);
    }
    public long Get(ValueLayout.OfLong layout, long i)
    {
        if (i < 0 || segSize - i < 8)
            throw new IndexOutOfRangeException();

        return vStream.ReadInt64(i + startOffset);
    }
    public bool IsAccessibleBy(Thread currentThread)
    {
        return arena.IsAccessibleBy(currentThread);
    }

    public bool IsLoaded()
    {
        return Volatile.Read(ref loadedState[0]);
    }

    public void Load()
    {
        for (long pos = 0; pos < segSize; pos += 4096)
            _ = vStream.ReadByte(startOffset + pos);
        if (segSize > 0)
            _ = vStream.ReadByte(startOffset + segSize - 1);
        Volatile.Write(ref loadedState[0], true);
    }

    public MemorySegment.SegmentScope GetScope()
    {
        return arena.Scope();
    }
}

public class NullMemorySegment : MemorySegment
{
    private Arena arena;

    public NullMemorySegment(Arena arena)
    {
        this.arena = arena;
    }

    public static void Copy(MemorySegment curSegment, ValueLayout.OfByte bl, long curPosition, byte[] b, int offset, int curAvail)
    {
        throw new NotImplementedException();
    }

    public static void Copy(MemorySegment curSegment, ValueLayout.OfFloat lAYOUT_BYTE, long curPosition, float[] b, int offset, int curAvail)
    {
        throw new NotImplementedException();
    }

    public static void Copy(MemorySegment curSegment, ValueLayout.OfInt lAYOUT_BYTE, long curPosition, int[] b, int offset, int curAvail)
    {
        throw new NotImplementedException();
    }

    public static void Copy(MemorySegment curSegment, ValueLayout.OfLong lAYOUT_BYTE, long curPosition, long[] b, int offset, int curAvail)
    {
        throw new NotImplementedException();
    }

    public static MemorySegment? OfArray(byte[] queryVector)
    {
        throw new NotImplementedException();
    }

    public long Address()
    {
        throw new NotImplementedException();
    }

    public MemorySegment AsSlice(long offset, long length)
    {
        return new NullMemorySegment(arena);
    }

    public long ByteSize()
    {
        return 0;
    }

    public void Copy(ValueLayout.OfByte bl, long curPosition, byte[] b, int offset, int curAvail)
    {
        if (b is null)
            throw new NullReferenceException();
        if (curAvail > 0 || curPosition < 0 || offset < 0)
            throw new IndexOutOfRangeException();
    }

    public void Copy<T>(ByteOrder order, long curPosition, T[] b, int offset, int curAvail) where T : unmanaged
    {
        if (b is null)
            throw new NullReferenceException();
        if (curAvail > 0 || curPosition < 0 || offset < 0)
            throw new IndexOutOfRangeException();
    }

    public byte Get(ValueLayout.OfByte layout, long i)
    {
        throw new IndexOutOfRangeException();
    }

    public int Get(ValueLayout.OfInt layout, long i)
    {
        throw new IndexOutOfRangeException();
    }

    public long Get(ValueLayout.OfLong layout, long i)
    {
        throw new IndexOutOfRangeException();
    }

    public short Get(ValueLayout.OfShort layout, long i)
    {
        throw new IndexOutOfRangeException();
    }

    public MemorySegment.SegmentScope GetScope()
    {
        return arena.Scope();
    }

    public bool IsAccessibleBy(Thread currentThread)
    {
        return arena.IsAccessibleBy(currentThread);
    }

    public bool IsLoaded()
    {
        return true;
    }

    public void Load()
    {
    }
}