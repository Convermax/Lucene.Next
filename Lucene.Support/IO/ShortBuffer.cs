using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Lucene.Support;

public class ShortBuffer(ByteBuffer buffer)
{
    private readonly ByteBuffer buffer = buffer;

    public int Remaining
    {
        get { return buffer.Remaining / sizeof(short); }
    }

    public void Get(short[] destination, int offset, int length)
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
            System.Buffer.BlockCopy(buffer.Array, buffer.ArrayOffset + buffer.Position, destination, offset * sizeof(short), length * sizeof(short));
        }
        else
        {
            var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
            for (int i = 0; i < length; i++)
                destination[offset + i] = BinaryPrimitives.ReadInt16BigEndian(span.Slice(i * sizeof(short), sizeof(short)));
        }
        buffer.Position += length * sizeof(short);
    }

    public void Put(short[] src)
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
            MemoryMarshal.AsBytes(src.AsSpan()).CopyTo(buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position, src.Length * sizeof(short)));
        }
        else
        {
            var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
            for (int i = 0; i < src.Length; i++)
                BinaryPrimitives.WriteInt16BigEndian(span.Slice(i * sizeof(short), sizeof(short)), src[i]);
        }
        buffer.Position += src.Length * sizeof(short);
    }

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
            return true;
        if (obj is not ShortBuffer other)
            return false;
        int remaining = Remaining;
        if (remaining != other.Remaining)
            return false;
        int p1 = buffer.Position;
        int p2 = other.buffer.Position;
        for (int i = 0; i < remaining; i++)
        {
            if (buffer.GetShort(p1 + i * sizeof(short)) != other.buffer.GetShort(p2 + i * sizeof(short)))
                return false;
        }
        return true;
    }

    public override int GetHashCode()
    {
        int h = 1;
        int pos = buffer.Position;
        for (int i = Remaining - 1; i >= 0; i--)
            h = unchecked(31 * h + buffer.GetShort(pos + i * sizeof(short)));
        return h;
    }

    public override string ToString()
    {
        int cap = buffer.Limit / sizeof(short);
        return $"{GetType().FullName}[pos={buffer.Position / sizeof(short)} lim={cap} cap={cap}]";
    }
}
