using System.Numerics;

namespace Lucene.Support;

public static class NumberUtils
{
    public static long LongValue(this BigInteger num)
    {
        return unchecked((long)(ulong)(num & ulong.MaxValue));
    }

    public static long BitCount(this BigInteger num)
    {
        if (num.IsZero)
            return 0;
        byte[] bytes = num.Sign >= 0
            ? num.ToByteArray(isUnsigned: true, isBigEndian: false)
            : (-num - 1).ToByteArray(isUnsigned: true, isBigEndian: false);
        long count = 0;
        foreach (byte b in bytes)
            count += BitOperations.PopCount(b);
        return count;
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
        if (sign is < -1 or > 1)
            throw new FormatException("Invalid signum value");
        if (sign == 0)
        {
            foreach (byte b in val)
            {
                if (b != 0)
                    throw new FormatException("signum-magnitude mismatch");
            }
            return BigInteger.Zero;
        }
        var mag = new BigInteger(val, isUnsigned: true, isBigEndian: true);
        return sign < 0 ? -mag : mag;
    }

    public static BigInteger CreateBigInteger(byte[] val)
    {
        if (val.Length == 0)
            throw new FormatException("Zero length BigInteger");
        return new BigInteger(val, isUnsigned: false, isBigEndian: true);
    }

    public static BigInteger CreateBigInteger(int numBits, System.Random rnd)
    {
        if (numBits < 0)
            throw new ArgumentException("numBits must be non-negative");
        if (numBits == 0)
            return BigInteger.Zero;
        int numBytes = (numBits + 7) >> 3;
        byte[] buf = new byte[numBytes];
        rnd.NextBytes(buf);
        int excessBits = (numBytes << 3) - numBits;
        buf[0] &= (byte)(0xFF >> excessBits);
        return new BigInteger(buf, isUnsigned: true, isBigEndian: true);
    }
}
