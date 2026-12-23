using System.Numerics;
using System.Globalization;

namespace System;
public class Long
{
    public static long ValueOf(long v) => v;
    public static long ValueOf(string s) => long.Parse(s, CultureInfo.InvariantCulture);
    public static int NumberOfTrailingZeros(long v) => BitOperations.TrailingZeroCount(unchecked((ulong)v));
    public static int NumberOfLeadingZeros(long v) => BitOperations.LeadingZeroCount(unchecked((ulong)v));
    public static int BitCount(long v) => BitOperations.PopCount(unchecked((ulong)v));
}