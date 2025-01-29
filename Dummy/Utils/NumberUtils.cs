using J2N.Numerics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class NumberUtils
{
    public static string ToString(this BigInteger num, int radix)
    {
        return num.ToString($"X{radix}");
    }
    public static long LongValue(this BigInteger num)
    {
        return (long)num;
    }
    public static int BitCount(this BigInteger num)
    {
        throw new NotImplementedException();
    }
    public static int IntValue(this BigInteger num)
    {
        return (int)num;
    }
    public static int IntValue(this long num)
    {
        throw new NotImplementedException();
    }
    public static float FloatValue(this double num)
    {
        throw new NotImplementedException();
    }
    public static int IntValue(this int? num)
    {
        return num.Value;
    }
    public static BigInteger Negate(this BigInteger bi)
    {
        throw new NotImplementedException();
    }
    public static BigInteger Gcd(this BigInteger l, BigInteger r)
    {
        throw new NotImplementedException();
    }
    public static BigInteger CreateBigInteger(int sign, byte[] val)
    {
        if (sign == 0)
            return BigInteger.Zero;
        if (sign == -1)
            return -new BigInteger(val);
        else return new BigInteger(val);
    }
    public static BigInteger CreateBigInteger(int sign, System.Random rnd)
    {
        throw new NotImplementedException();
    }
}
