using J2N.IO;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Special;

public class LongBuffer(ByteBuffer buffer)
{
    private readonly ByteBuffer buffer = buffer;
    public ByteOrder Order => buffer.Order;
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
        if (buffer.Order == ByteOrder.LittleEndian)
        {
            buffer.Get(destination, offset, length, sizeof(long));
            return;
        }
        if (length > Remaining)
            throw new BufferUnderflowException();
        var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
        for (int i = 0; i < length; i++)
        {
            destination[offset + i] = BinaryPrimitives.ReadInt64BigEndian(span.Slice(i * sizeof(long), sizeof(long)));
        }
        buffer.Position += length * sizeof(long);
    }

    public void Put(long[] src)
    {
        if (buffer.Order == ByteOrder.LittleEndian)
        {
            buffer.Put(src, 0, src.Length, sizeof(long));
            return;
        }
        if (buffer.IsReadOnly)
            throw new NotSupportedException();
        if (src.Length > Remaining)
            throw new BufferOverflowException();
        var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
        for (int i = 0; i < src.Length; i++)
        {
            BinaryPrimitives.WriteInt64BigEndian(span.Slice(i * sizeof(long), sizeof(long)), src[i]);
        }
        buffer.Position += src.Length * sizeof(long);
    }
    public void Put(int bOffset, long[] src, int offset, int length)
    {
        if (buffer.IsReadOnly)
            throw new NotSupportedException();
        var target = buffer.Array.AsSpan(buffer.ArrayOffset, buffer.Limit / sizeof(long) * sizeof(long));
        if (buffer.Order == ByteOrder.LittleEndian)
        {
            System.Runtime.InteropServices.MemoryMarshal.AsBytes(src.AsSpan(offset, length)).CopyTo(target.Slice(bOffset * sizeof(long), length * sizeof(long)));
            return;
        }
        for (int i = 0; i < length; i++)
        {
            BinaryPrimitives.WriteInt64BigEndian(target.Slice((bOffset + i) * sizeof(long), sizeof(long)), src[offset + i]);
        }
    }
    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
            return true;
        if (obj is not LongBuffer other)
            return false;
        int remaining = Remaining;
        if (remaining != other.Remaining)
            return false;
        int p1 = buffer.Position;
        int p2 = other.buffer.Position;
        for (int i = 0; i < remaining; i++)
        {
            if (buffer.GetLong(p1 + i * sizeof(long)) != other.buffer.GetLong(p2 + i * sizeof(long)))
                return false;
        }
        return true;
    }
    public override int GetHashCode()
    {
        int h = 1;
        int remaining = Remaining;
        int pos = buffer.Position;
        for (int i = 0; i < remaining; i++)
        {
            h = unchecked(31 * h + (int)buffer.GetLong(pos + i * sizeof(long)));
        }
        return h;
    }
    //this used only in unit tests so we dont care about about perf/gc
    public static LongBuffer Wrap(long[] src)
    {
        int newLen = src.Length * sizeof(long);
        byte[] arr = new byte[newLen];
        System.Buffer.BlockCopy(src, 0, arr, 0, newLen);
        return new LongBuffer(ByteBuffer.Wrap(arr)) { buffer = { Order = ByteOrder.LittleEndian } };
    }
}
