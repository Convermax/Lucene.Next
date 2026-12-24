using System.Buffers.Binary;

namespace Lucene.Support;

public class IntBuffer(ByteBuffer buffer)
{
    private readonly ByteBuffer buffer = buffer;

    public void Get(int[] destination, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (offset < 0 || length < 0 || offset > destination.Length - length)
            throw new IndexOutOfRangeException();
        int remaining = buffer.Remaining / sizeof(int);
        if (length > remaining)
            throw new BufferUnderflowException();
        if (length == 0)
            return;

        if (buffer.Order == ByteOrder.LittleEndian)
        {
            System.Buffer.BlockCopy(buffer.Array, buffer.ArrayOffset + buffer.Position, destination, offset * sizeof(int), length * sizeof(int));
        }
        else
        {
            var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
            for (int i = 0; i < length; i++)
                destination[offset + i] = BinaryPrimitives.ReadInt32BigEndian(span.Slice(i * sizeof(int), sizeof(int)));
        }
        buffer.Position += length * sizeof(int);
    }

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
            return true;
        if (obj is not IntBuffer other)
            return false;
        int remaining = buffer.Remaining / sizeof(int);
        if (remaining != other.buffer.Remaining / sizeof(int))
            return false;
        int p1 = buffer.Position;
        int p2 = other.buffer.Position;
        for (int i = 0; i < remaining; i++)
        {
            if (buffer.GetInt(p1 + i * sizeof(int)) != other.buffer.GetInt(p2 + i * sizeof(int)))
                return false;
        }
        return true;
    }

    public override int GetHashCode()
    {
        int h = 1;
        int remaining = buffer.Remaining / sizeof(int);
        int pos = buffer.Position;
        for (int i = remaining - 1; i >= 0; i--)
            h = unchecked(31 * h + buffer.GetInt(pos + i * sizeof(int)));
        return h;
    }

    public override string ToString()
    {
        int cap = buffer.Limit / sizeof(int);
        return $"{GetType().FullName}[pos={buffer.Position / sizeof(int)} lim={cap} cap={cap}]";
    }
}
