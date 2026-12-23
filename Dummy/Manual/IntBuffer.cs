using J2N.IO;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Special;

public class IntBuffer(ByteBuffer buffer)
{
    //public int Position
    //{
    //    get { return buffer.Position / sizeof(int); }
    //    set { buffer.Position = value * sizeof(long); }
    //}
    //public int Remaining
    //{
    //    get { return buffer.Remaining / sizeof(int); }
    //}
    public void Get(int[] destination, int offset, int length)
    {
        if (buffer.Order == ByteOrder.LittleEndian)
        {
            buffer.Get(destination, offset, length, sizeof(int));
            return;
        }
        if (length > buffer.Remaining / sizeof(int))
            throw new BufferUnderflowException();
        var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
        for (int i = 0; i < length; i++)
        {
            destination[offset + i] = BinaryPrimitives.ReadInt32BigEndian(span.Slice(i * sizeof(int), sizeof(int)));
        }
        buffer.Position += length * sizeof(int);
    }
}
