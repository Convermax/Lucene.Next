

using J2N;
using J2N.IO;
using System.Buffers.Binary;
using System.IO.MemoryMappedFiles;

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
    void Copy<T>(byte sizeOf, ByteOrder order, long curPosition, T[] b, int offset, int curAvail, Func<ReadOnlySpan<byte>, T> convert);

    public static void Copy(MemorySegment curSegment, ValueLayout.OfByte bl, long curPosition, byte[] b, int offset, int curAvail)
    {
        curSegment.Copy(bl, curPosition, b, offset, curAvail);
    }
    public static void Copy(MemorySegment curSegment, ValueLayout.OfInt lAYOUT_BYTE, long curPosition, int[] b, int offset, int curAvail)
    {
        curSegment.Copy(sizeof(int), lAYOUT_BYTE.order, curPosition, b, offset, curAvail, BinaryPrimitives.ReadInt32LittleEndian);
    }
    public static void Copy(MemorySegment curSegment, ValueLayout.OfFloat lAYOUT_BYTE, long curPosition, float[] b, int offset, int curAvail)
    {
        curSegment.Copy(sizeof(float), lAYOUT_BYTE.order, curPosition, b, offset, curAvail, BinaryPrimitives.ReadSingleLittleEndian);
    }
    public static void Copy(MemorySegment curSegment, ValueLayout.OfLong lAYOUT_BYTE, long curPosition, long[] b, int offset, int curAvail)
    {
        curSegment.Copy(sizeof(long), lAYOUT_BYTE.order, curPosition, b, offset, curAvail, BinaryPrimitives.ReadInt64LittleEndian);
    }
    public static MemorySegment? OfArray(byte[] queryVector)
    {
        throw new NotImplementedException();
    }
}

public class MemorySegmentImpl : MemorySegment
{
    private MemoryMappedViewStream vStream;
    private readonly Arena arena;
    private readonly long startOffset;
    private readonly long segSize;

    public MemorySegmentImpl(MemoryMappedViewStream vStream, Arena arena, long startOffset, long segSize)
    {
        arena.OnDispose += OnDispose;
        this.vStream = vStream;
        this.arena = arena;
        this.startOffset = startOffset;
        this.segSize = segSize;
    }

    private void OnDispose(object sender, EventArgs e)
    {
        vStream.Dispose();
    }

    public void Copy(ValueLayout.OfByte bl, long curPosition, byte[] b, int offset, int curAvail)
    {
        if (this.segSize - curPosition < curAvail)
            throw new IndexOutOfRangeException();
        this.vStream.Position = curPosition + this.startOffset;
        this.vStream.ReadExactly(b, offset, curAvail);
    }
    public void Copy<T>(byte sizeOf, ByteOrder order, long curPosition, T[] b, int offset, int curAvail, Func<ReadOnlySpan<byte>, T> convert)
    {
        if (this.segSize - curPosition < curAvail * sizeOf)
            throw new IndexOutOfRangeException();
        this.vStream.Position = curPosition + this.startOffset;
        var tmp = new byte[curAvail * sizeOf];
        this.vStream.ReadExactly(tmp, 0, tmp.Length);

        if (order == ByteOrder.LittleEndian)
        {
            for (var i = 0; i < tmp.Length / sizeOf; i++)
            {
                b[offset + i] = convert(tmp.AsSpan(i * sizeOf, sizeOf));
            }
            return;
        }
        throw new NotImplementedException();
    }


    public long Address()
    {
        throw new NotImplementedException();
    }

    public MemorySegment AsSlice(long offset, long length)
    {
        return new MemorySegmentImpl(vStream, arena, offset + startOffset, length);
        throw new NotImplementedException();
    }

    public long ByteSize()
    {
        return segSize;
    }
    public byte Get(ValueLayout.OfByte layout, long i)
    {
        if (segSize - i < 1)
            throw new IndexOutOfRangeException();
        vStream.Position = i + startOffset;
        return (byte)vStream.ReadByte();

    }
    public int Get(ValueLayout.OfInt layout, long i)
    {
        if (segSize - i < 4)
            throw new IndexOutOfRangeException();
        if (layout.order == ByteOrder.LittleEndian)
        {
            vStream.Position = i + startOffset;
            var bytes = new byte[4];
            vStream.ReadExactly(bytes, 0, bytes.Length);
            return BinaryPrimitives.ReadInt32LittleEndian(bytes);
        }
        throw new NotImplementedException();
    }
    public short Get(ValueLayout.OfShort layout, long i)
    {
        if (segSize - i < 2)
            throw new IndexOutOfRangeException();
        if (layout.order == ByteOrder.LittleEndian)
        {
            vStream.Position = i + startOffset;
            var bytes = new byte[2];
            vStream.ReadExactly(bytes, 0, bytes.Length);
            return BinaryPrimitives.ReadInt16LittleEndian(bytes);
        }
        throw new NotImplementedException();
    }
    public long Get(ValueLayout.OfLong layout, long i)
    {
        if (segSize - i < 8)
            throw new IndexOutOfRangeException();
        if (layout.order == ByteOrder.LittleEndian)
        {
            vStream.Position = i + startOffset;
            var bytes = new byte[8];
            vStream.ReadExactly(bytes, 0, bytes.Length);
            return BinaryPrimitives.ReadInt64LittleEndian(bytes);
        }
        throw new NotImplementedException();
    }
    public bool IsAccessibleBy(Thread currentThread)
    {
        return true;
    }

    public bool IsLoaded()
    {
        throw new NotImplementedException();
    }

    public void Load()
    {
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
        throw new NotImplementedException();
    }

    public void Copy<T>(byte sizeOf, ByteOrder order, long curPosition, T[] b, int offset, int curAvail, Func<ReadOnlySpan<byte>, T> convert)
    {
        throw new NotImplementedException();
    }

    public byte Get(ValueLayout.OfByte layout, long i)
    {
        throw new NotImplementedException();
    }

    public int Get(ValueLayout.OfInt layout, long i)
    {
        throw new NotImplementedException();
    }

    public long Get(ValueLayout.OfLong layout, long i)
    {
        throw new NotImplementedException();
    }

    public short Get(ValueLayout.OfShort layout, long i)
    {
        throw new NotImplementedException();
    }

    public MemorySegment.SegmentScope GetScope()
    {
        return arena.Scope();
    }

    public bool IsAccessibleBy(Thread currentThread)
    {
        throw new NotImplementedException();
    }

    public bool IsLoaded()
    {
        throw new NotImplementedException();
    }

    public void Load()
    {
    }
}