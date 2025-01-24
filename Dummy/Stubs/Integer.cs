
using System.Numerics;

namespace System;
public class Integer
{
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
        throw new NotImplementedException();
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

    public static int NumberOfLeadingZeros(object value)
    {
        throw new NotImplementedException();
    }

    public static int NumberOfTrailingZeros(int blockBytes)
    {
        throw new NotImplementedException();
    }

    public static int ReverseBytes(int v)
    {
        throw new NotImplementedException();
    }

    public static int RotateLeft(int value, int count)
    {
        return (value << count) | (value >> (32 - count));
    }

    public static int Signum(int v1)
    {
        throw new NotImplementedException();
    }

    public static string ToBinaryString(int v)
    {
        throw new NotImplementedException();
    }

    public static string ToHexString(int v)
    {
        return v.ToString("X4");
    }
}