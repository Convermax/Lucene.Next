using System.Numerics;

namespace Lucene.Util;

/// <summary>
/// <para>
/// Helper APIs to encode numeric values as sortable bytes and vice-versa.
/// </para>
/// <para>
/// To also index floating point numbers, this class supplies two methods to convert them to
/// integer values by changing their bit layout: <c>DoubleToSortableLong</c>, <c>FloatToSortableInt</c>. You will have no precision loss by converting floating point numbers to
/// integers and back (only that the integer form is not usable). Other data types like dates can
/// easily converted to longs or ints (e.g. date to long: <c>java.util.Date.GetTime</c>).
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class NumericUtils
{
    // no instance!
    private NumericUtils()
    {
    }

    /// <summary>
    /// Converts a <c>double</c> value to a sortable signed <c>long</c>. The value is
    /// converted by getting their IEEE 754 floating-point &quot;double format&quot; bit layout and
    /// then some bits are swapped, to be able to compare the result as long. By this the precision is
    /// not reduced, but the value can easily used as a long. The sort order (including <c>double.NaN</c>) is defined by <c>double.CompareTo</c>; <c>NaN</c> is greater than positive
    /// infinity.
    /// </summary>
    /// <seealso cref="SortableLongToDouble"/>
    public static long DoubleToSortableLong(double value)
    {
        return SortableDoubleBits(DoubleUtils.DoubleToInt64Bits(value));
    }

    /// <summary>
    /// Converts IEEE 754 representation of a double to sortable order (or back to the original)
    /// </summary>
    private static long SortableDoubleBits(object value)
    {
        throw new NotImplementedException();
    }

    /// <summary>
    /// Converts a sortable <c>long</c> back to a <c>double</c>.
    /// </summary>
    /// <seealso cref="DoubleToSortableLong"/>
    public static double SortableLongToDouble(long encoded)
    {
        return BitConverter.Int64BitsToDouble(SortableDoubleBits(encoded));
    }

    /// <summary>
    /// Converts a <c>float</c> value to a sortable signed <c>int</c>. The value is
    /// converted by getting their IEEE 754 floating-point &quot;float format&quot; bit layout and then
    /// some bits are swapped, to be able to compare the result as int. By this the precision is not
    /// reduced, but the value can easily be used as an int. The sort order (including <c>float.NaN</c>) is defined by <c>float.CompareTo</c>; <c>NaN</c> is greater than positive
    /// infinity.
    /// </summary>
    /// <seealso cref="SortableIntToFloat"/>
    public static int FloatToSortableInt(float value)
    {
        return SortableFloatBits(FloatUtils.FloatToIntBits(value));
    }

    /// <summary>
    /// Converts a sortable <c>int</c> back to a <c>float</c>.
    /// </summary>
    /// <seealso cref="FloatToSortableInt"/>
    public static float SortableIntToFloat(int encoded)
    {
        return FloatUtils.IntBitsToFloat(SortableFloatBits(encoded));
    }

    /// <summary>
    /// Converts IEEE 754 representation of a double to sortable order (or back to the original)
    /// </summary>
    public static long SortableDoubleBits(long bits)
    {
        return bits ^ ((bits >> 63) & 0x7fffffffffffffffL);
    }

    /// <summary>
    /// Converts IEEE 754 representation of a float to sortable order (or back to the original)
    /// </summary>
    public static int SortableFloatBits(int bits)
    {
        return bits ^ ((bits >> 31) & 0x7fffffff);
    }

    /// <summary>
    /// Result = a - b, where a &gt;= b, else <c>IllegalArgumentException</c> is thrown.
    /// </summary>
    public static void Subtract(int bytesPerDim, int dim, byte[] a, byte[] b, byte[] result)
    {
        int start = dim * bytesPerDim;
        int end = start + bytesPerDim;
        int borrow = 0;
        int i;
        int limit = start + (bytesPerDim & ~3);
        for (i = end - 1; i >= limit; i--)
        {
            int diff = (int)((uint)a[i] - (uint)b[i] - borrow);
            if (diff < 0)
            {
                borrow = 1;
            }
            else
            {
                borrow = 0;
            }

            result[i - start] = (byte)diff;
        }

        for (i -= 3; i >= start; i -= 4)
        {
            int aInt = (int)BitUtil.VH_BE_INT.Get(a, i);
            int bInt = (int)BitUtil.VH_BE_INT.Get(b, i);
            long diff = (long)(uint)aInt - (uint)bInt - borrow;
            if (diff < 0)
            {
                borrow = 1;
            }
            else
            {
                borrow = 0;
            }

            BitUtil.VH_BE_INT.Set(result, i - start, (int)diff);
        }

        if (borrow != 0)
        {
            throw new ArgumentException("a < b");
        }
    }

    /// <summary>
    /// Result = a + b, where a and b are unsigned. If there is an overflow, <c>IllegalArgumentException</c> is thrown.
    /// </summary>
    public static void Add(int bytesPerDim, int dim, byte[] a, byte[] b, byte[] result)
    {
        int start = dim * bytesPerDim;
        int end = start + bytesPerDim;
        int carry = 0;
        int i;
        int limit = start + (bytesPerDim & ~3);
        for (i = end - 1; i >= limit; i--)
        {
            int digitSum = (int)((uint)a[i] + (uint)b[i] + carry);
            if (digitSum >= 256)
            {
                carry = 1;
            }
            else
            {
                carry = 0;
            }

            result[i - start] = (byte)digitSum;
        }

        for (i -= 3; i >= start; i -= 4)
        {
            int aInt = (int)BitUtil.VH_BE_INT.Get(a, i);
            int bInt = (int)BitUtil.VH_BE_INT.Get(b, i);
            long digitSum = (long)(uint)aInt + (uint)bInt + carry;
            if (digitSum >= 0x100000000L)
            {
                carry = 1;
            }
            else
            {
                carry = 0;
            }

            BitUtil.VH_BE_INT.Set(result, i - start, (int)digitSum);
        }

        if (carry != 0)
        {
            throw new ArgumentException("a + b overflows bytesPerDim=" + bytesPerDim);
        }
    }

    /// <summary>
    /// Encodes an integer <c>value</c> such that unsigned byte order comparison is consistent with
    /// <c>int.Compare(int, int)</c>
    /// </summary>
    /// <seealso cref="SortableBytesToInt(byte[], int)"/>
    public static void IntToSortableBytes(int value, byte[] result, int offset)
    {
        // Flip the sign bit, so negative ints sort before positive ints correctly:
        value ^= unchecked((int)0x80000000);
        BitUtil.VH_BE_INT.Set(result, offset, value);
    }

    /// <summary>
    /// Decodes an integer value previously written with <see cref="IntToSortableBytes"/>
    /// </summary>
    /// <seealso cref="IntToSortableBytes(int, byte[], int)"/>
    public static int SortableBytesToInt(byte[] encoded, int offset)
    {
        int x = (int)BitUtil.VH_BE_INT.Get(encoded, offset);
        // Re-flip the sign bit to restore the original value:
        return unchecked((int)(x ^ unchecked((int)0x80000000)));
    }

    /// <summary>
    /// Encodes an long <c>value</c> such that unsigned byte order comparison is consistent with
    /// <c>long.Compare(long, long)</c>
    /// </summary>
    /// <seealso cref="SortableBytesToLong(byte[], int)"/>
    public static void LongToSortableBytes(long value, byte[] result, int offset)
    {
        // Flip the sign bit so negative longs sort before positive longs:
        value ^= unchecked((long)0x8000000000000000L);
        BitUtil.VH_BE_LONG.Set(result, offset, value);
    }

    /// <summary>
    /// Decodes a long value previously written with <see cref="LongToSortableBytes"/>
    /// </summary>
    /// <seealso cref="LongToSortableBytes(long, byte[], int)"/>
    public static long SortableBytesToLong(byte[] encoded, int offset)
    {
        long v = (long)BitUtil.VH_BE_LONG.Get(encoded, offset);
        // Flip the sign bit back
        v ^= unchecked((long)0x8000000000000000L);
        return v;
    }

    /// <summary>
    /// Encodes a BigInteger <c>value</c> such that unsigned byte order comparison is consistent with
    /// <c>BigInteger.CompareTo(BigInteger)</c>. This also sign-extends the value to <c>bigIntSize</c> bytes if necessary: useful to create a fixed-width size.
    /// </summary>
    /// <seealso cref="SortableBytesToBigInt(byte[], int, int)"/>
    public static void BigIntToSortableBytes(BigInteger bigInt, int bigIntSize, byte[] result, int offset)
    {
        byte[] bigIntBytes = bigInt.ToByteArray(isBigEndian: true);
        byte[] fullBigIntBytes;
        if (bigIntBytes.Length < bigIntSize)
        {
            fullBigIntBytes = new byte[bigIntSize];
            Array.Copy(bigIntBytes, 0, fullBigIntBytes, bigIntSize - bigIntBytes.Length, bigIntBytes.Length);
            if ((bigIntBytes[0] & 0x80) != 0)
            {
                // sign extend
                Arrays.Fill(fullBigIntBytes, 0, bigIntSize - bigIntBytes.Length, (byte)0xff);
            }
        }
        else if (bigIntBytes.Length == bigIntSize)
        {
            fullBigIntBytes = bigIntBytes;
        }
        else
        {
            throw new ArgumentException("BigInteger: " + bigInt + " requires more than " + bigIntSize + " bytes storage");
        }

        // Flip the sign bit so negative bigints sort before positive bigints:
        fullBigIntBytes[0] ^= unchecked((byte)0x80);
        Array.Copy(fullBigIntBytes, 0, result, offset, bigIntSize);
        if (Asserts.Enabled && !SortableBytesToBigInt(result, offset, bigIntSize).Equals(bigInt))
            throw new InvalidOperationException("bigInt=" + bigInt + " converted=" + SortableBytesToBigInt(result, offset, bigIntSize));
    }

    /// <summary>
    /// Decodes a BigInteger value previously written with <see cref="BigIntToSortableBytes"/>
    /// </summary>
    /// <seealso cref="BigIntToSortableBytes(BigInteger, int, byte[], int)"/>
    public static BigInteger SortableBytesToBigInt(byte[] encoded, int offset, int length)
    {
        byte[] bigIntBytes = ArrayUtil.CopyOfSubArray(encoded, offset, offset + length);
        // Flip the sign bit back to the original
        bigIntBytes[0] ^= unchecked((byte)0x80);
        return NumberUtils.CreateBigInteger(bigIntBytes);
    }
}
