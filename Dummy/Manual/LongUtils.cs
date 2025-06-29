using J2N;
using J2N.Numerics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace System;

public class LongUtils
{
    public static int BitCount(long n)
    {
        var count = 0;
        while (n != 0)
        {
            count++;
            n &= (n - 1); //walking through all the bits which are set to one
        }

        return count;
    }

    public static int CompareUnsigned(long norm1, long norm2)
    {
        return unchecked((ulong)norm1).CompareTo(unchecked((ulong)norm2));
    }

    public static int NumberOfLeadingZeros(int weight)
    {
        return BitOperation.LeadingZeroCount(weight);
    }
    public static int NumberOfLeadingZeros(long weight)
    {
        return BitOperation.LeadingZeroCount(weight);
    }

    public static int NumberOfTrailingZeros(long v)
    {
        return BitOperations.TrailingZeroCount(v);
    }

    public static long ReverseBytes(long v)
    {
        return BitConverter.ToInt64(BitConverter.GetBytes(v).Reverse().ToArray());
    }

    public static long RotateLeft(long k1, int v)
    {
        throw new NotImplementedException();
    }

    public static string ToHexString(long expectedChecksum)
    {
        return expectedChecksum.ToString("X8");
    }

    public static long ToInt64(string v, int maxRadix)
    {
        return J2N.Numerics.Int64.Parse(v, maxRadix);
    }

    public static string ToString(long i, int radix)
    {
         return i.ToString(radix);
    }

    public static string ToUnsignedString(long norm)
    {
        throw new NotImplementedException();
    }
}
