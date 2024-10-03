
namespace System;
public class LongBuffer
{
    public byte Remaining { get; set; }
    public int Position { get; set; }

    public void Get(long[] dst, int v, int cnt)
    {
        throw new NotImplementedException();
    }
}