

using J2N.IO;
using System.Buffers.Binary;
using System.IO.MemoryMappedFiles;

namespace System;
public class MemorySegment
{
    private MemoryMappedViewStream vStream;
    private readonly Arena arena;
    private readonly long startOffset;
    private readonly long segSize;

    public MemorySegment(MemoryMappedViewStream vStream, Arena arena, long startOffset, long segSize)
    {
        this.vStream = vStream;
        this.arena = arena;
        this.startOffset = startOffset;
        this.segSize = segSize;
    }

    public static void Copy(MemorySegment curSegment, ValueLayout.OfByte bl, long curPosition, byte[] b, int offset, int curAvail)
    {
        if (curSegment.segSize - curPosition < curAvail)
            throw new IndexOutOfRangeException();
        curSegment.vStream.Position = curPosition + curSegment.startOffset;
        curSegment.vStream.ReadExactly(b, offset, curAvail);
    }
    public static void Copy(MemorySegment curSegment, ValueLayout.OfInt lAYOUT_BYTE, long curPosition, int[] b, int offset, int curAvail)
    {
        Copy(curSegment, sizeof(int), lAYOUT_BYTE.order, curPosition, b, offset, curAvail, BinaryPrimitives.ReadInt32LittleEndian);
    }
    public static void Copy(MemorySegment curSegment, ValueLayout.OfFloat lAYOUT_BYTE, long curPosition, float[] b, int offset, int curAvail)
    {
        Copy(curSegment, sizeof(float), lAYOUT_BYTE.order, curPosition, b, offset, curAvail, BinaryPrimitives.ReadSingleLittleEndian);
    }
    public static void Copy(MemorySegment curSegment, ValueLayout.OfLong lAYOUT_BYTE, long curPosition, long[] b, int offset, int curAvail)
    {
        Copy(curSegment, sizeof(long), lAYOUT_BYTE.order, curPosition, b, offset, curAvail, BinaryPrimitives.ReadInt64LittleEndian);
    }
    static void Copy<T>(MemorySegment curSegment , byte sizeOf, ByteOrder order, long curPosition, T[] b, int offset, int curAvail, Func<ReadOnlySpan<byte>, T> convert)
    {
        if (curSegment.segSize - curPosition < curAvail * sizeOf)
            throw new IndexOutOfRangeException();
        curSegment.vStream.Position = curPosition + curSegment.startOffset;
        var tmp = new byte[curAvail * sizeOf];
        curSegment.vStream.ReadExactly(tmp, 0, tmp.Length);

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
        return new MemorySegment(vStream, arena, offset + startOffset, length);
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
        throw new NotImplementedException();
    }

    public bool IsLoaded()
    {
        throw new NotImplementedException();
    }

    public void Load()
    {
    }

    public SegmentScope GetScope()
    {
        return arena.Scope();
    }

    public class Scope
    {

    }

    public class SegmentScope: Scope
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
}