using J2N.Numerics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using System.Globalization;

namespace J2N;

public static class NumberUtils
{
    public static string ToString(this BigInteger num, int radix)
    {
        return num.ToString($"x{radix}", CultureInfo.InvariantCulture);
    }
    public static long LongValue(this BigInteger num)
    {
        return unchecked((long)(ulong)(num & ulong.MaxValue));
    }
    public static long BitCount(this BigInteger num)
    {
        return num.GetBitLength();
    }
    public static int IntValue(this BigInteger num)
    {
        return unchecked((int)(uint)(num & uint.MaxValue));
    }
    public static int IntValue(this long num)
    {
        return (int)num;
    }
    public static float FloatValue(this double num)
    {
        return (float)num;
    }
    public static int IntValue(this int? num)
    {
        return num.Value;
    }
    public static BigInteger Negate(this BigInteger bi)
    {
        return -bi;
    }
    public static BigInteger Gcd(this BigInteger l, BigInteger r)
    {
        return BigInteger.GreatestCommonDivisor(l, r);
    }
    public static BigInteger CreateBigInteger(int sign, byte[] val)
    {
        if (sign == 0)
            return BigInteger.Zero;
        if (sign == -1)
            return -CreateBigInteger(val);
        else return new BigInteger(val, true, isBigEndian: true);
    }
    public static BigInteger CreateBigInteger(byte[] val)
    {
        int firstNonNull = 0;
        //var neg = (val[0] & 0x80) > 0;
        //switch (val[0])
        //{
        //    case 0:
        //        firstNonNull = 1;
        //        for (; firstNonNull < val.Length; firstNonNull++)
        //        {
        //            if (val[firstNonNull] != 0)
        //                break;
        //        }
        //        break;
        //    case 255:
        //        firstNonNull = 1;
        //        for (; firstNonNull < val.Length; firstNonNull++)
        //        {
        //            if (val[firstNonNull] != 255)
        //                break;
        //        }
        //        break;
        //    default:
        //        firstNonNull = 0;
        //        break;
        //}

        var res = new BigInteger(val.AsSpan(firstNonNull), isUnsigned:false, isBigEndian: true);

        return res;
    }
    public static BigInteger CreateBigInteger(int numBits, System.Random rnd)
    {
        var result = BigInteger.Zero;
        while (result.BitCount() != numBits)
        {
            result |= rnd.Next(0, 2);
            result=  result << 1;
        }
        return result;
    }
}
