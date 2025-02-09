using J2N.IO;
using J2N.Numerics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public static class J2NUtils
{
    public static SingleBuffer AsFloatBuffer(this ByteBuffer buffer)
    {
        return buffer.AsSingleBuffer();
    }
    public static LongBuffer AsLongBuffer(this ByteBuffer buffer)
    {
        return new LongBuffer(buffer.AsInt64Buffer());
    }
    public static IntBuffer AsIntBuffer(this ByteBuffer buffer)
    {
        throw new NotImplementedException();
    }
    public static ByteBuffer PutFloat(this ByteBuffer buffer, float val)
    {
        return buffer.PutSingle(val);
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
        buffer.Order = oreder;
        return buffer;
    }

    public static long LongValue(this Number number)
    {
        throw new NotImplementedException();
    }
    public static int IntValue(this Number number)
    {
        return number.ToInt32();
    }

    public static short GetShort(this ByteBuffer buf, int pos)
    {
        return buf.GetInt16(pos);
    }
    public static int GetInt(this ByteBuffer buf, int pos)
    {
        return buf.GetInt32(pos);
    }
    public static void PutInt(this ByteBuffer buf, int val)
    {
        buf.PutInt32(val);
    }
    public static void PutLong(this ByteBuffer buf, long val)
    {
        throw new NotImplementedException();
    }
    public static void PutShort(this ByteBuffer buf, short val)
    {
        buf.PutInt16(val);
    }
    public static short GetShort(this ByteBuffer buf)
    {
        return buf.GetInt16();
    }
    public static int GetInt(this ByteBuffer buf)
    {
        return buf.GetInt32();
    }
    public static long GetLong(this ByteBuffer buf, int pos)
    {
        return buf.GetInt64(pos);
    }
    public static long GetLong(this ByteBuffer buf)
    {
        return buf.GetInt64();
    }


    public static long Get(this ByteBuffer buf, int pos, byte[] buffer, int offset, int length)
    {
        throw new NotImplementedException();
    }
}
