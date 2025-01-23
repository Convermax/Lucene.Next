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
    public static LongBuffer AsLongBuffer(this ByteBuffer buffer)
    {
        throw new NotImplementedException();
    }
    public static IntBuffer AsIntBuffer(this ByteBuffer buffer)
    {
        throw new NotImplementedException();
    }
    public static ByteBuffer PutFloat(this ByteBuffer buffer, float val)
    {
        throw new NotImplementedException();
    }
    public static float GetFloat(this ByteBuffer buffer, int val)
    {
        throw new NotImplementedException();
    }
    public static ByteBuffer PutFloat(this ByteBuffer buffer, float arg1, float arg2)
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

    public static short GetShort(this ByteBuffer buf, int pos)
    {
        throw new NotImplementedException();
    }
    public static int GetInt(this ByteBuffer buf, int pos)
    {
        throw new NotImplementedException();
    }
    public static void PutInt(this ByteBuffer buf, int val)
    {
        throw new NotImplementedException();
    }
    public static void PutLong(this ByteBuffer buf, long val)
    {
        throw new NotImplementedException();
    }
    public static void PutShort(this ByteBuffer buf, short val)
    {
        throw new NotImplementedException();
    }
    public static short GetShort(this ByteBuffer buf)
    {
        throw new NotImplementedException();
    }
    public static int GetInt(this ByteBuffer buf)
    {
        throw new NotImplementedException();
    }
    public static long GetLong(this ByteBuffer buf, int pos)
    {
        throw new NotImplementedException();
    }
    public static long GetLong(this ByteBuffer buf)
    {
        throw new NotImplementedException();
    }


    public static long Get(this ByteBuffer buf, int pos, byte[] buffer, int offset, int length)
    {
        throw new NotImplementedException();
    }
}
