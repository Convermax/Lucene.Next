using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
        return new IntBuffer(buffer.AsInt32Buffer());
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
    public static ByteBuffer PutShort(this ByteBuffer buffer, int offset, short val)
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
        return number.ToInt64();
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
    public static ByteBuffer PutInt(this ByteBuffer buf, int val)
    {
        return buf.PutInt32(val);
    }
    public static void PutLong(this ByteBuffer buf, long val)
    {
        buf.PutInt64(val);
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


    public static void Get(this ByteBuffer buf, int index, byte[] dst, int offset, int length)
    {
        for (int i = offset, j = index; i < offset + length; i++, j++)
        {
            var res = buf.Get(j);
            dst[i] = res;
        }
    }

    public static int CompareTo(this ICharSequence left, string right)
    {
        throw new NotImplementedException();
    }
}
