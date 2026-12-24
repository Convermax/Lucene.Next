using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Lucene.Support;

public class SingleBuffer(ByteBuffer buffer)
{
    private readonly ByteBuffer buffer = buffer;

    public int Position
    {
        get { return buffer.Position / sizeof(float); }
        set
        {
            if ((uint)value > (uint)(buffer.Limit / sizeof(float)))
                throw new ArgumentException();
            buffer.Position = value * sizeof(float);
        }
    }

    public int Remaining
    {
        get { return buffer.Remaining / sizeof(float); }
    }

    public void Get(float[] destination, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (offset < 0 || length < 0 || offset > destination.Length - length)
            throw new IndexOutOfRangeException();
        if (length > Remaining)
            throw new BufferUnderflowException();
        if (length == 0)
            return;

        if (buffer.Order == ByteOrder.LittleEndian)
        {
            System.Buffer.BlockCopy(buffer.Array, buffer.ArrayOffset + buffer.Position, destination, offset * sizeof(float), length * sizeof(float));
        }
        else
        {
            var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
            for (int i = 0; i < length; i++)
                destination[offset + i] = BinaryPrimitives.ReadSingleBigEndian(span.Slice(i * sizeof(float), sizeof(float)));
        }
        buffer.Position += length * sizeof(float);
    }

    public void Put(float[] src)
    {
        ArgumentNullException.ThrowIfNull(src);
        if (buffer.IsReadOnly)
            throw new NotSupportedException();
        if (src.Length > Remaining)
            throw new BufferOverflowException();
        if (src.Length == 0)
            return;

        if (buffer.Order == ByteOrder.LittleEndian)
        {
            MemoryMarshal.AsBytes(src.AsSpan()).CopyTo(buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position, src.Length * sizeof(float)));
        }
        else
        {
            var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
            for (int i = 0; i < src.Length; i++)
                BinaryPrimitives.WriteSingleBigEndian(span.Slice(i * sizeof(float), sizeof(float)), src[i]);
        }
        buffer.Position += src.Length * sizeof(float);
    }

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
            return true;
        if (obj is not SingleBuffer other)
            return false;
        int remaining = Remaining;
        if (remaining != other.Remaining)
            return false;
        int p1 = buffer.Position;
        int p2 = other.buffer.Position;
        for (int i = 0; i < remaining; i++)
        {
            float a = buffer.GetFloat(p1 + i * sizeof(float));
            float b = other.buffer.GetFloat(p2 + i * sizeof(float));
            if (a != b && !(float.IsNaN(a) && float.IsNaN(b)))
                return false;
        }
        return true;
    }

    public override int GetHashCode()
    {
        int h = 1;
        int pos = buffer.Position;
        for (int i = Remaining - 1; i >= 0; i--)
        {
            float v = buffer.GetFloat(pos + i * sizeof(float));
            h = unchecked(31 * h + (int)v);
        }
        return h;
    }

    public override string ToString()
    {
        int cap = buffer.Limit / sizeof(float);
        return $"{GetType().FullName}[pos={Position} lim={cap} cap={cap}]";
    }
}
