using J2N.IO;
using System;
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
        buffer.Get(destination, offset, length, sizeof(int));
    }
}
