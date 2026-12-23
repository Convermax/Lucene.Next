using J2N.Collections.Generic;
using J2N.IO;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Special;

public class SingleBuffer(ByteBuffer buffer)
{
    public int Position 
    { 
        get { return buffer.Position / sizeof(float); } 
        set { buffer.Position = value * sizeof(float); }
    }
    public int Remaining
    {
        get { return buffer.Remaining / sizeof(float); }
    }
    public void Get(float[] destination, int offset, int length)
    {
        if (buffer.Order == ByteOrder.LittleEndian)
        {
            buffer.Get(destination, offset, length, sizeof(float));
            return;
        }
        if (length > Remaining)
            throw new BufferUnderflowException();
        var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
        for (int i = 0; i < length; i++)
        {
            destination[offset + i] = BinaryPrimitives.ReadSingleBigEndian(span.Slice(i * sizeof(float), sizeof(float)));
        }
        buffer.Position += length * sizeof(float);
    }

    public void Put(float[] src)
    {
        if (buffer.Order == ByteOrder.LittleEndian)
        {
            buffer.Put(src, 0, src.Length, sizeof(float));
            return;
        }
        if (buffer.IsReadOnly)
            throw new NotSupportedException();
        if (src.Length > Remaining)
            throw new BufferOverflowException();
        var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
        for (int i = 0; i < src.Length; i++)
        {
            BinaryPrimitives.WriteSingleBigEndian(span.Slice(i * sizeof(float), sizeof(float)), src[i]);
        }
        buffer.Position += src.Length * sizeof(float);
    }
}
