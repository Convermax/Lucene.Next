using System.Numerics;
using System.Runtime.CompilerServices;
using System.Globalization;

namespace J2N;

public class LongUtils
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int BitCount(long n)
    {
        return BitOperations.PopCount((ulong)n);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int CompareUnsigned(long norm1, long norm2)
    {
        return unchecked((ulong)norm1).CompareTo(unchecked((ulong)norm2));
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int NumberOfLeadingZeros(int weight)
    {
        return BitOperations.LeadingZeroCount((uint)weight);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int NumberOfLeadingZeros(long weight)
    {
        return BitOperations.LeadingZeroCount((ulong)weight);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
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
        return (long)BitOperations.RotateLeft((ulong)k1, v);
    }

    public static string ToHexString(long expectedChecksum)
    {
        return expectedChecksum.ToString("X8", CultureInfo.InvariantCulture);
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
        return ((ulong)norm).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
