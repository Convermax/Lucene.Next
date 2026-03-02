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
        buffer.Get(destination, offset, length, sizeof(float));
    }

    public void Put(float[] src)
    {
        buffer.Put(src, 0, src.Length, sizeof(float));
    }
}
