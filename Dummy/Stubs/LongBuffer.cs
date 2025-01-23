
namespace System;
public class LongBuffer
{
    public byte Remaining { get; set; }
    public int Position { get; set; }

    public static LongBuffer Wrap(long[] blocks2)
    {
        throw new NotImplementedException();
    }

    public void Get(long[] dst, int v, int cnt)
    {
        throw new NotImplementedException();
    }

    public void Put(long[] blocks)
    {
        throw new NotImplementedException();
    }
}