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
public class SmallFloat
{
    /// <summary>
    /// No instance
    /// </summary>
    private SmallFloat()
    {
    }

    /// <summary>
    /// Converts a 32 bit float to an 8 bit float. <br>
    /// Values less than zero are all mapped to zero. <br>
    /// Values are truncated (rounded down) to the nearest 8 bit value. <br>
    /// Values between zero and the smallest representable value are rounded up.
    /// </summary>
    /// <param name = "f">the 32 bit float to be converted to an 8 bit float (byte)</param>
    /// <param name = "numMantissaBits">the number of mantissa bits to use in the byte, with the remainder to be
    ///     used in the exponent</param>
    /// <param name = "zeroExp">the zero-point in the range of exponent values</param>
    /// <returns>the 8 bit float representation</returns>
    public static byte FloatToByte(float f, int numMantissaBits, int zeroExp)
    {
        // Adjustment from a float zero exponent to our zero exponent,
        // shifted over to our exponent position.
        int fzero = (63 - zeroExp) << numMantissaBits;
        int bits = FloatUtils.FloatToRawIntBits(f);
        int smallfloat = bits >> (24 - numMantissaBits);
        if (smallfloat <= fzero)
        {
            return (bits <= 0) ? (byte)(0) : (byte)(1); // underflow is mapped to smallest non-zero number.
        }
        else if (smallfloat >= fzero + 0x100)
        {
            // overflow maps to largest number
            return unchecked((byte)-1);
        }
        else
        {
            return (byte)((smallfloat - fzero));
        }
    }

    /// <summary>
    /// Converts an 8 bit float to a 32 bit float.
    /// </summary>
    public static float ByteToFloat(byte b, int numMantissaBits, int zeroExp)
    {
        // on Java1.5 & 1.6 JVMs, prebuilding a decoding array and doing a lookup
        // is only a little bit faster (anywhere from 0% to 7%)
        if (b == 0)
            return 0.0F;
        int bits = (b & 0xff) << (24 - numMantissaBits);
        bits += (63 - zeroExp) << 24;
        return FloatUtils.IntBitsToFloat(bits);
    }

    //
    // Some specializations of the generic functions follow.
    // The generic functions are just as fast with current (1.5)
    // -server JVMs, but still slower with client JVMs.
    //
    /// <summary>
    /// floatToByte(b, mantissaBits=3, zeroExponent=15) <br>
    /// smallest non-zero value = 5.820766E-10 <br>
    /// largest value = 7.5161928E9 <br>
    /// epsilon = 0.125
    /// </summary>
    public static byte FloatToByte315(float f)
    {
        int bits = FloatUtils.FloatToRawIntBits(f);
        int smallfloat = bits >> (24 - 3);
        if (smallfloat <= ((63 - 15) << 3))
        {
            return (bits <= 0) ? (byte)(0) : (byte)(1);
        }

        if (smallfloat >= ((63 - 15) << 3) + 0x100)
        {
            return unchecked((byte)-1);
        }

        return (byte)((smallfloat - ((63 - 15) << 3)));
    }

    /// <summary>
    /// byteToFloat(b, mantissaBits=3, zeroExponent=15)
    /// </summary>
    public static float Byte315ToFloat(byte b)
    {
        // on Java1.5 & 1.6 JVMs, prebuilding a decoding array and doing a lookup
        // is only a little bit faster (anywhere from 0% to 7%)
        if (b == 0)
            return 0.0F;
        int bits = (b & 0xff) << (24 - 3);
        bits += (63 - 15) << 24;
        return FloatUtils.IntBitsToFloat(bits);
    }

    /// <summary>
    /// Float-like encoding for positive longs that preserves ordering and 4 significant bits.
    /// </summary>
    public static int LongToInt4(long i)
    {
        if (i < 0)
        {
            throw new ArgumentException("Only supports positive values, got " + i);
        }

        int numBits = 64 - LongUtils.NumberOfLeadingZeros(i);
        if (numBits < 4)
        {
            // subnormal value
            return checked((int)i);
        }
        else
        {
            // normal value
            int shift = numBits - 4;
            // only keep the 5 most significant bits
            int encoded = checked((int)(i >>> shift));
            // clear the most significant bit, which is implicit
            encoded &= 0x07;
            // encode the shift, adding 1 because 0 is reserved for subnormal values
            encoded |= (shift + 1) << 3;
            return encoded;
        }
    }

    /// <summary>
    /// Decode values encoded with {@link #longToInt4(long)}.
    /// </summary>
    public static long Int4ToLong(int i)
    {
        long bits = i & 0x07;
        int shift = (i >>> 3) - 1;
        long decoded;
        if (shift == -1)
        {
            // subnormal value
            decoded = bits;
        }
        else
        {
            // normal value
            decoded = (bits | 0x08) << shift;
        }

        return decoded;
    }

    private static readonly int MAX_INT4 = LongToInt4(int.MaxValue);
    private static readonly int NUM_FREE_VALUES = 255 - MAX_INT4;
    /// <summary>
    /// Encode an integer to a byte. It is built upon {@link #longToInt4(long)} and leverages the fact
    /// that {@code longToInt4(int.MaxValue)} is less than 255 to encode low values more
    /// accurately.
    /// </summary>
    public static byte IntToByte4(int i)
    {
        if (i < 0)
        {
            throw new ArgumentException("Only supports positive values, got " + i);
        }

        if (i < NUM_FREE_VALUES)
        {
            return (byte)(i);
        }
        else
        {
            return (byte)((NUM_FREE_VALUES + LongToInt4(i - NUM_FREE_VALUES)));
        }
    }

    /// <summary>
    /// Decode values that have been encoded with {@link #intToByte4(int)}.
    /// </summary>
    public static int Byte4ToInt(byte b)
    {
        int i = (int)(uint)(b);
        if (i < NUM_FREE_VALUES)
        {
            return i;
        }
        else
        {
            long decoded = NUM_FREE_VALUES + Int4ToLong(i - NUM_FREE_VALUES);
            return checked((int)decoded);
        }
    }
}