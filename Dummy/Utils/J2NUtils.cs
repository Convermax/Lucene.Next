using J2N.IO;
using J2N.Numerics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public static class J2NUtils
{
    public static FloatBuffer AsFloatBuffer(this ByteBuffer buffer)
    {
        throw new NotImplementedException();
    }
    public static void PutFloat(this ByteBuffer buffer, float val)
    {
        throw new NotImplementedException();
    }
    public static ByteBuffer Order(this ByteBuffer buffer, ByteOrder oreder)
    {
        throw new NotImplementedException();
    }

    public static long LongValue(this Number number)
    {
        throw new NotImplementedException();
    }
    public static int IntValue(this Number number)
    {
        throw new NotImplementedException();
    }


}
