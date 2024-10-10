

namespace System;
public class MemorySegment
{
    public static void Copy(MemorySegment curSegment, ValueLayout lAYOUT_BYTE, long curPosition, byte[] b, int offset, int curAvail)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }

    public class Scope
    {

    }

    public class SegmentScope: Scope
    {
        public bool IsAlive()
        {
            throw new NotImplementedException();
        }
    }
}