
using J2N.IO;

namespace System;
public class LongBuffer: IComparable<LongBuffer>
{
    private Int64Buffer int64Buffer;

    public LongBuffer(Int64Buffer int64Buffer)
    {
        this.int64Buffer = int64Buffer;
    }

    public int Remaining { get => int64Buffer.Remaining; }
    public int Position { get => int64Buffer.Position; set { int64Buffer.Position = value; } }

    public static LongBuffer Wrap(long[] blocks2)
    {
        return new LongBuffer(Int64Buffer.Wrap(blocks2));
    }

    public int CompareTo(LongBuffer? other)
    {
        return int64Buffer.CompareTo(other.int64Buffer);
    }

    public void Get(long[] dst, int v, int cnt)
    {
        throw new NotImplementedException();
    }

    public void Put(long[] blocks)
    {
        int64Buffer.Put(blocks);
    }

}