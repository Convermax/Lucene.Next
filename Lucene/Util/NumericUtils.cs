using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Util;
public sealed class NumericUtils
{
    // no instance!
    private NumericUtils()
    {
    }

    /// <summary>
    /// Converts a <code>double</code> value to a sortable signed <code>long</code>. The value is
    /// converted by getting their IEEE 754 floating-point &quot;double format&quot; bit layout and
    /// then some bits are swapped, to be able to compare the result as long. By this the precision is
    /// not reduced, but the value can easily used as a long. The sort order (including {@link
    /// Double#NaN}) is defined by {@link Double#compareTo}; {@code NaN} is greater than positive
    /// infinity.
    /// </summary>
    /// <remarks>@see#sortableLongToDouble</remarks>
    public static long DoubleToSortableLong(double value)
    {
        return SortableDoubleBits(DoubleUtils.DoubleToInt64Bits(value));
    }

    private static long SortableDoubleBits(object value)
    {
        throw new NotImplementedException();
    }

    /// <summary>
    /// Converts a sortable <code>long</code> back to a <code>double</code>.
    /// </summary>
    /// <remarks>@see#doubleToSortableLong</remarks>
    public static double SortableLongToDouble(long encoded)
    {
        return BitConverter.Int64BitsToDouble(SortableDoubleBits(encoded));
    }

    /// <summary>
    /// Converts a <code>float</code> value to a sortable signed <code>int</code>. The value is
    /// converted by getting their IEEE 754 floating-point &quot;float format&quot; bit layout and then
    /// some bits are swapped, to be able to compare the result as int. By this the precision is not
    /// reduced, but the value can easily be used as an int. The sort order (including {@link
    /// Float#NaN}) is defined by {@link Float#compareTo}; {@code NaN} is greater than positive
    /// infinity.
    /// </summary>
    /// <remarks>@see#sortableIntToFloat</remarks>
    public static int FloatToSortableInt(float value)
    {
        return SortableFloatBits(FloatUtils.FloatToIntBits(value));
    }

    /// <summary>
    /// Converts a sortable <code>int</code> back to a <code>float</code>.
    /// </summary>
    /// <remarks>@see#floatToSortableInt</remarks>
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
    /// Result = a - b, where a &gt;= b, else {@code IllegalArgumentException} is thrown.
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
            int diff = (int)((uint)(a[i]) - (uint)(b[i]) - borrow);
            if (diff < 0)
            {
                borrow = 1;
            }
            else
            {
                borrow = 0;
            }

            result[i - start] = (byte)(diff);
        }

        for (i -= 3; i >= start; i -= 4)
        {
            int aInt = (int)(BitUtil.VH_BE_INT.Get(a, i));
            int bInt = (int)(BitUtil.VH_BE_INT.Get(b, i));
            long diff = unchecked((long)(ulong)aInt) - unchecked((long)(ulong)bInt) - borrow;
            if (diff < 0)
            {
                borrow = 1;
            }
            else
            {
                borrow = 0;
            }

            BitUtil.VH_BE_INT.Set(result, i - start, (int)(diff));
        }

        if (borrow != 0)
        {
            throw new ArgumentException("a < b");
        }
    }

    /// <summary>
    /// Result = a + b, where a and b are unsigned. If there is an overflow, {@code
    /// IllegalArgumentException} is thrown.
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
            int digitSum = (int)((uint)(a[i]) + (uint)(b[i]) + carry);
            if (digitSum >= 256)
            {
                carry = 1;
            }
            else
            {
                carry = 0;
            }

            result[i - start] = (byte)(digitSum);
        }

        for (i -= 3; i >= start; i -= 4)
        {
            int aInt = (int)(BitUtil.VH_BE_INT.Get(a, i));
            int bInt = (int)(BitUtil.VH_BE_INT.Get(b, i));
            long digitSum = (long)(unchecked((ulong)aInt) + unchecked((ulong)bInt)) + (long)carry;
            if (digitSum >= 0x100000000L)
            {
                carry = 1;
            }
            else
            {
                carry = 0;
            }

            BitUtil.VH_BE_INT.Set(result, i - start, (int)(digitSum));
        }

        if (carry != 0)
        {
            throw new ArgumentException("a + b overflows bytesPerDim=" + bytesPerDim);
        }
    }

    /// <summary>
    /// Encodes an integer {@code value} such that unsigned byte order comparison is consistent with
    /// {@link Integer#compare(int, int)}
    /// </summary>
    /// <remarks>@see#sortableBytesToInt(byte[], int)</remarks>
    public static void IntToSortableBytes(int value, byte[] result, int offset)
    {
        // Flip the sign bit, so negative ints sort before positive ints correctly:
        value ^= unchecked((int)0x80000000);
        BitUtil.VH_BE_INT.Set(result, offset, value);
    }

    /// <summary>
    /// Decodes an integer value previously written with {@link #intToSortableBytes}
    /// </summary>
    /// <remarks>@see#intToSortableBytes(int, byte[], int)</remarks>
    public static int SortableBytesToInt(byte[] encoded, int offset)
    {
        int x = (int)(BitUtil.VH_BE_INT.Get(encoded, offset));
        // Re-flip the sign bit to restore the original value:
        return unchecked((int)(x ^ unchecked((int)0x80000000)));
    }

    /// <summary>
    /// Encodes an long {@code value} such that unsigned byte order comparison is consistent with
    /// {@link Long#compare(long, long)}
    /// </summary>
    /// <remarks>@see#sortableBytesToLong(byte[], int)</remarks>
    public static void LongToSortableBytes(long value, byte[] result, int offset)
    {
        // Flip the sign bit so negative longs sort before positive longs:
        value ^= unchecked((long)0x8000000000000000L);
        BitUtil.VH_BE_LONG.Set(result, offset, value);
    }

    /// <summary>
    /// Decodes a long value previously written with {@link #longToSortableBytes}
    /// </summary>
    /// <remarks>@see#longToSortableBytes(long, byte[], int)</remarks>
    public static long SortableBytesToLong(byte[] encoded, int offset)
    {
        long v = (long)(BitUtil.VH_BE_LONG.Get(encoded, offset));
        // Flip the sign bit back
        v ^= unchecked((long)0x8000000000000000L);
        return v;
    }

    /// <summary>
    /// Encodes a BigInteger {@code value} such that unsigned byte order comparison is consistent with
    /// {@link BigInteger#compareTo(BigInteger)}. This also sign-extends the value to {@code
    /// bigIntSize} bytes if necessary: useful to create a fixed-width size.
    /// </summary>
    /// <remarks>@see#sortableBytesToBigInt(byte[], int, int)</remarks>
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
                DummyArrays.Fill(fullBigIntBytes, 0, bigIntSize - bigIntBytes.Length, (byte)(0xff));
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
        if (!(SortableBytesToBigInt(result, offset, bigIntSize).Equals(bigInt)))
            throw new InvalidOperationException("bigInt=" + bigInt + " converted=" + SortableBytesToBigInt(result, offset, bigIntSize));
    }

    /// <summary>
    /// Decodes a BigInteger value previously written with {@link #bigIntToSortableBytes}
    /// </summary>
    /// <remarks>@see#bigIntToSortableBytes(BigInteger, int, byte[], int)</remarks>
    public static BigInteger SortableBytesToBigInt(byte[] encoded, int offset, int length)
    {
        byte[] bigIntBytes = ArrayUtil.CopyOfSubArray(encoded, offset, offset + length);
        // Flip the sign bit back to the original
        bigIntBytes[0] ^= unchecked((byte)0x80);
        return NumberUtils.CreateBigInteger(bigIntBytes);
    }
}