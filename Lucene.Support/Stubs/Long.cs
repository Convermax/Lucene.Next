using System.Globalization;
using System.Numerics;

namespace Lucene.Support;

/// <summary>
/// Java's Long. As an object it is the output of an FST, which compares outputs by reference: equal small numbers are the same
/// object, so that 0, "no output", always is
/// </summary>
public sealed class Long : IEquatable<Long>, IComparable<Long>
{
    private static readonly Long[] Small = [.. Enumerable.Range(-128, 256).Select(value => new Long(value))];
    private readonly long value;

    private Long(long value) => this.value = value;

    public static implicit operator Long(long value) => value is >= -128 and < 128 ? Small[value + 128] : new Long(value);
    public static implicit operator long(Long number) => number.value;

    public long LongValue() => value;
    public int IntValue() => (int)value;
    public bool Equals(Long? other) => other is not null && value == other.value;
    public override bool Equals(object? other) => other is Long number && value == number.value;
    public override int GetHashCode() => value.GetHashCode();
    public int CompareTo(Long? other) => other is null ? 1 : value.CompareTo(other.value);
    public override string ToString() => value.ToString(CultureInfo.InvariantCulture);

    public static int Compare(long a, long b) => a.CompareTo(b);
    public static long ValueOf(long v) => v;
    public static long ValueOf(string s) => long.Parse(s, CultureInfo.InvariantCulture);
    public static int NumberOfTrailingZeros(long v) => BitOperations.TrailingZeroCount(unchecked((ulong)v));
    public static int NumberOfLeadingZeros(long v) => BitOperations.LeadingZeroCount(unchecked((ulong)v));
    public static int BitCount(long v) => BitOperations.PopCount(unchecked((ulong)v));
}
