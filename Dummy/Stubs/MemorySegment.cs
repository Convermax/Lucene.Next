

using System.IO.MemoryMappedFiles;

namespace System;
public class MemorySegment
{
    private MemoryMappedViewStream vStream;
    private readonly Arena arena;

    public MemorySegment(MemoryMappedViewStream vStream, Arena arena)
    {
        this.vStream = vStream;
        this.arena = arena;
    }

    public static void Copy(MemorySegment curSegment, ValueLayout lAYOUT_BYTE, long curPosition, byte[] b, int offset, int curAvail)
    {
        if(lAYOUT_BYTE is ValueLayout.OfByte bl)
        {
            curSegment.vStream.Position = curPosition;
            curSegment.vStream.Read(b, offset, curAvail);
        }
    }
    public static void Copy(MemorySegment curSegment, ValueLayout lAYOUT_BYTE, long curPosition, int[] b, int offset, int curAvail)
    {
        throw new NotImplementedException();
    }
    public static void Copy(MemorySegment curSegment, ValueLayout lAYOUT_BYTE, long curPosition, float[] b, int offset, int curAvail)
    {
        throw new NotImplementedException();
    }
    public static void Copy(MemorySegment curSegment, ValueLayout lAYOUT_BYTE, long curPosition, long[] b, int offset, int curAvail)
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
        throw new NotImplementedException();
    }

    public int ByteSize()
    {
        throw new NotImplementedException();
    }
    public byte Get(ValueLayout layout, long i)
    {
        if (layout is ValueLayout.OfByte bl)
        {
            vStream.Position = i;
            return (byte)vStream.ReadByte();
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
        throw new NotImplementedException();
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