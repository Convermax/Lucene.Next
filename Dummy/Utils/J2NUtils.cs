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
    public static long LongValue(this Number number)
    {
        return number.ToInt64();
    }
    public static int IntValue(this Number number)
    {
        return number.ToInt32();
    }

    public static int CompareTo(this ICharSequence left, string right)
    {
        throw new NotImplementedException();
    }
    public static Special.ByteBuffer Order(this Special.ByteBuffer buf, ByteOrder order)
    {
        buf.Order = order;
        return buf;
    }

    public static J2N.IO.ByteBuffer Order(this J2N.IO.ByteBuffer buf, ByteOrder order)
    {
        buf.Order = order;
        return buf;
    }
}
