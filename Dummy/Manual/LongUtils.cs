using J2N.Numerics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class LongUtils
{
    public static int BitCount(long rankWord)
    {
        throw new NotImplementedException();
    }

    public static int CompareUnsigned(long norm1, long norm2)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }

    public static long ReverseBytes(long v)
    {
        throw new NotImplementedException();
    }

    public static string ToHexString(long expectedChecksum)
    {
        throw new NotImplementedException();
    }

    public static string ToUnsignedString(long norm)
    {
        throw new NotImplementedException();
    }
}
