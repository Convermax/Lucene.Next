using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class ShortUtils
{
    public static int ReverseBytes(short v)
    {
        return System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(v);
    }

    public static int ToUnsignedInt(short v)
    {
        return unchecked((int)unchecked((uint)(v & 0xffff)));
    }

    public static ulong ToUnsignedLong(short v)
    {
        return unchecked((ulong)(v & 0xffffL));
    }
}
