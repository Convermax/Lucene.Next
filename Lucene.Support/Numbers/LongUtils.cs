using System.Numerics;
using System.Runtime.CompilerServices;
using System.Globalization;

namespace Lucene.Support;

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
        return System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(v);
    }

    public static long RotateLeft(long k1, int v)
    {
        return (long)BitOperations.RotateLeft((ulong)k1, v);
    }

    public static string ToHexString(long expectedChecksum)
    {
        return expectedChecksum.ToString("x", CultureInfo.InvariantCulture);
    }

    /// <summary>The number that a text means, with digits and letters up to the radix</summary>
    public static long ToInt64(string v, int radix)
    {
        if (v is null)
            throw new FormatException("Cannot parse null string");
        if (radix < 2 || radix > 36)
            throw new FormatException($"radix {radix} out of range");
        bool negative = v.StartsWith('-');
        ReadOnlySpan<char> digits = v.AsSpan(negative || v.StartsWith('+') ? 1 : 0);
        if (digits.IsEmpty)
            throw new FormatException($"For input string: \"{v}\"");
        long value = 0;
        foreach (char c in digits)
        {
            int digit = Character.Digit(c, radix);
            if (digit < 0)
                throw new FormatException($"For input string: \"{v}\"");
            value = checked(value * radix - digit); // below zero there is room for one more
        }

        return negative ? value : checked(-value);
    }

    public static string ToString(long i, int radix)
    {
        if (radix < 2 || radix > 36)
            radix = 10;
        Span<char> text = stackalloc char[65];
        int at = text.Length;
        long rest = i;
        do
        {
            long digit = Math.Abs(rest % radix);
            text[--at] = (char)(digit < 10 ? '0' + digit : 'a' + digit - 10);
            rest /= radix;
        } while (rest != 0);
        if (i < 0)
            text[--at] = '-';
        return new string(text[at..]);
    }

    public static string ToUnsignedString(long norm)
    {
        return ((ulong)norm).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
