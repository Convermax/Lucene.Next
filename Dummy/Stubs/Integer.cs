
using System.Numerics;
using System.Globalization;

namespace J2N;
public class Integer
{
    public static int ValueOf(int v) => v;
    public static int ValueOf(string s) => int.Parse(s, CultureInfo.InvariantCulture);

    public static int BitCount(int n)
    {
        var count = 0;
        while (n != 0)
        {
            count++;
            n &= (n - 1); //walking through all the bits which are set to one
        }

        return count;
    }

    public static int CompareUnsigned(int v1, int v2)
    {
       return unchecked((uint)v1).CompareTo(unchecked((uint)v2));
    }

    public static int HighestOneBit(int i)
    {
        i |= (i >> 1);
        i |= (i >> 2);
        i |= (i >> 4);
        i |= (i >> 8);
        i |= (i >> 16);
        return i - (i >>> 1);
    }

    public static int NumberOfLeadingZeros(int value)
    {
        return BitOperations.LeadingZeroCount(unchecked((uint)value));
    }

    public static int NumberOfTrailingZeros(int blockBytes)
    {
        return BitOperations.TrailingZeroCount(blockBytes);
    }

    public static int ReverseBytes(int v)
    {
        return BitConverter.ToInt32(BitConverter.GetBytes(v).Reverse().ToArray());
    }

    public static int RotateLeft(int value, int count)
    {
        return (value << count) | (value >>> (32 - count));
    }

    public static int Signum(int i)
    {
        return (i >> 31) | (-i >>> 31);
    }

    public static string ToBinaryString(int v)
    {
        return Convert.ToString(v, 2);
    }

    public static string ToHexString(int v)
    {
        if((v & 0xff) == v)
            return v.ToString("x2", CultureInfo.InvariantCulture);
        if ((v & 0xffff) == v)
            return v.ToString("x4", CultureInfo.InvariantCulture);
        return v.ToString("x8", CultureInfo.InvariantCulture);
    }
}