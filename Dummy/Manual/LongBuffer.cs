using J2N.IO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Special;

public class LongBuffer(ByteBuffer buffer)
{
    public int Position
    {
        get { return buffer.Position / sizeof(long); }
        set { buffer.Position = value * sizeof(long); }
    }
    public int Remaining
    {
        get { return buffer.Remaining / sizeof(long); }
    }
    public void Get(long[] destination, int offset, int length)
    {
        buffer.Get(destination, offset, length, sizeof(long));
    }

    public void Put(long[] src)
    {
        buffer.Put(src, 0, src.Length, sizeof(long));
    }
    public void Put(int bOffset, long[] src, int offset, int length)
    {
        var target = buffer.Array.AsSpan(buffer.ArrayOffset, buffer.Limit / sizeof(long) * sizeof(long));
        System.Runtime.InteropServices.MemoryMarshal.AsBytes(src.AsSpan(offset, length)).CopyTo(target.Slice(bOffset * sizeof(long), length * sizeof(long)));
    }
    //this used only in unit tests so we dont care about about perf/gc
    public static LongBuffer Wrap(long[] src)
    {
        int newLen = src.Length * sizeof(long);
        byte[] arr = new byte[newLen];
        System.Buffer.BlockCopy(src, 0, arr, 0, newLen);
        return new LongBuffer(ByteBuffer.Wrap(arr));
    }
}
