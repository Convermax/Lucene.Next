using System.Buffers.Binary;
using J2N.IO;

namespace Special;

public class ShortBuffer(ByteBuffer buffer)
{
    public int Position 
    { 
        get { return buffer.Position / sizeof(short); } 
        set { buffer.Position = value * sizeof(short); }
    }
    public int Remaining
    {
        get { return buffer.Remaining / sizeof(short); }
    }
    public void Get(short[] destination, int offset, int length)
    {
        if (buffer.Order == ByteOrder.LittleEndian)
        {
            buffer.Get(destination, offset, length, sizeof(short));
            return;
        }
        if (length > Remaining)
            throw new BufferUnderflowException();
        var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
        for (int i = 0; i < length; i++)
        {
            destination[offset + i] = BinaryPrimitives.ReadInt16BigEndian(span.Slice(i * sizeof(short), sizeof(short)));
        }
        buffer.Position += length * sizeof(short);
    }

    public void Put(short[] src)
    {
        if (buffer.Order == ByteOrder.LittleEndian)
        {
            buffer.Put(src, 0, src.Length, sizeof(short));
            return;
        }
        if (buffer.IsReadOnly)
            throw new NotSupportedException();
        if (src.Length > Remaining)
            throw new BufferOverflowException();
        var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
        for (int i = 0; i < src.Length; i++)
        {
            BinaryPrimitives.WriteInt16BigEndian(span.Slice(i * sizeof(short), sizeof(short)), src[i]);
        }
        buffer.Position += src.Length * sizeof(short);
    }
}
