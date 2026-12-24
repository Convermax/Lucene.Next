namespace Lucene.Support;

public class MathUtils
{
    //unlike Math.Abs it does not throw on edge cases
    public static long Abs(long a)
    {
        if (a > 0)
        {
            return a;
        }
        else
        {
            return -a;
        }
    }

    public static int ToIntExact(long value)
    {
        return checked((int)value);
    }

    // Java rounds a half up, Math.Round of .NET rounds it to the even neighbour.
    public static long Round(double value)
    {
        long longBits = DoubleUtils.DoubleToRawInt64Bits(value);
        long biasedExp = (longBits & 0x7FF0000000000000L) >> 52;
        long shift = (52 + 1023 - 1) - biasedExp;
        if ((shift & -64) == 0)
        {
            long r = (longBits & 0x000FFFFFFFFFFFFFL) | 0x0010000000000000L;
            if (longBits < 0)
                r = -r;
            return ((r >> (int)shift) + 1) >> 1;
        }
        return (long)value;
    }

    public static int Round(float value)
    {
        int intBits = FloatUtils.FloatToRawIntBits(value);
        int biasedExp = (intBits & 0x7F800000) >> 23;
        int shift = (23 + 127 - 1) - biasedExp;
        if ((shift & -32) == 0)
        {
            int r = (intBits & 0x007FFFFF) | 0x00800000;
            if (intBits < 0)
                r = -r;
            return ((r >> shift) + 1) >> 1;
        }
        return (int)value;
    }

    public static int CeilDiv(int x, int y)
    {
        if (x == int.MinValue && y == -1)
            return int.MinValue;
        int q = x / y;
        // if the signs are the same and modulo not zero, round up
        if ((x ^ y) >= 0 && (q * y != x))
        {
            return q + 1;
        }
        return q;
    }

    public static long CeilDiv(long x, long y)
    {
        if (x == long.MinValue && y == -1L)
            return long.MinValue;
        long q = x / y;
        // if the signs are the same and modulo not zero, round up
        if ((x ^ y) >= 0 && (q * y != x))
        {
            return q + 1;
        }
        return q;
    }

    public static long FloorDiv(long x, long y)
    {
        if (x == long.MinValue && y == -1L)
            return long.MinValue;
        long q = x / y;
        // if the signs are different and modulo not zero, round down
        if ((x ^ y) < 0 && (q * y != x))
        {
            return q - 1;
        }
        return q;
    }

    public static long FloorMod(long x, long y)
    {
        if (x == long.MinValue && y == -1L)
            return 0L;
        long r = x % y;
        if ((x ^ y) < 0 && r != 0)
        {
            return r + y;
        }
        return r;
    }

    public static double Hypot(double v1, double v2)
    {
        return Double.Hypot(v1, v2);
    }

    public static double NextAfter(double start, double direction)
    {
        if (start > direction)
        { // descending
            if (start != 0.0d)
            {
                long transducer = DoubleUtils.DoubleToRawInt64Bits(start);
                return BitConverter.Int64BitsToDouble(transducer + ((transducer > 0L) ? -1L : 1L));
            }
            else
            { // start == 0.0d && direction < 0.0d
                return -double.Epsilon;
            }
        }
        else if (start < direction)
        { // ascending
            // Add +0.0 to get rid of a -0.0 (+0.0 + -0.0 => +0.0)
            // then bitwise convert start to integer.
            long transducer = DoubleUtils.DoubleToRawInt64Bits(start + 0.0d);
            return BitConverter.Int64BitsToDouble(transducer + ((transducer >= 0L) ? 1L : -1L));
        }
        else if (start == direction)
        {
            return direction;
        }
        else
        { // isNaN(start) || isNaN(direction)
            return start + direction;
        }
    }

    public static float NextDown(float d)
    {
        if (float.IsNaN(d) || d == float.NegativeInfinity)
            return d;
        else
        {
            if (d == 0.0)
                return -float.Epsilon;
            else
                return BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(d) +
                                               ((d > 0.0d) ? -1 : +1));
        }
    }

    public static double NextDown(double d)
    {
        if (double.IsNaN(d) || d == Double.NegativeInfinity)
            return d;
        else
        {
            if (d == 0.0)
                return -double.Epsilon;
            else
                return BitConverter.Int64BitsToDouble(DoubleUtils.DoubleToRawInt64Bits(d) +
                                               ((d > 0.0d) ? -1L : +1L));
        }
    }

    public static float NextUp(float f)
    {
        if (f < float.PositiveInfinity)
        {
            int transducer = FloatUtils.FloatToRawIntBits(f + 0.0F);
            return FloatUtils.IntBitsToFloat(transducer + ((transducer >= 0) ? 1 : -1));
        }
        else
        {
            return f;
        }
    }

    public static double NextUp(double d)
    {
        if (d < double.PositiveInfinity)
        {
            long transducer = DoubleUtils.DoubleToRawInt64Bits(d + 0.0D);
            return DoubleUtils.LongBitsToDouble(transducer + ((transducer >= 0) ? 1L : -1L));
        }
        else
        {
            return d;
        }
    }

    public static double ToDegrees(double angrad)
    {
        return angrad * (180d / Math.PI);
    }

    public static double ToRadians(double degrees)
    {
        return (Math.PI / 180d) * degrees;
    }

    public static int SIGNIFICAND_WIDTH = 24;
    public static int EXP_BIAS = 127;
    public static int EXP_BIT_MASK = 0x7F800000;
    public static int MAX_EXPONENT = 127;
    public static int MIN_EXPONENT = -126;
    public static int GetExponent(float f)
    {
        /*
         * Bitwise convert f to integer, mask out exponent bits, shift
         * to the right and then subtract out float's bias adjust to
         * get true exponent value
         */
        return ((FloatUtils.FloatToRawIntBits(f) & EXP_BIT_MASK) >>
                (SIGNIFICAND_WIDTH - 1)) - EXP_BIAS;
    }

    public static float Ulp(float f)
    {
        int exp = GetExponent(f);

        switch (exp)
        {
            case 128: return Math.Abs(f);
            case -127: return float.Epsilon;
            default:
                {
                    exp = exp - (SIGNIFICAND_WIDTH - 1);
                    if (exp >= MIN_EXPONENT)
                    {
                        return PowerOfTwoF(exp);
                    }
                    else
                    {
                        return FloatUtils.IntBitsToFloat(1 <<
                                (exp - (MIN_EXPONENT - (SIGNIFICAND_WIDTH - 1))));
                    }
                }
        }
        ;
    }
    static float PowerOfTwoF(int n)
    {
        return FloatUtils.IntBitsToFloat(((n + EXP_BIAS) <<
                                     (SIGNIFICAND_WIDTH - 1))
                                    & EXP_BIT_MASK);
    }

    public static int getExponent(double d)
    {
        /*
         * Bitwise convert d to long, mask out exponent bits, shift
         * to the right and then subtract out double's bias adjust to
         * get true exponent value.
         */
        return (int)(((DoubleUtils.DoubleToRawInt64Bits(d) & D_EXP_BIT_MASK) >>
                      (D_SIGNIFICAND_WIDTH - 1)) - D_EXP_BIAS);
    }

    public const int D_MAX_EXPONENT = 1023;
    public const int D_MIN_EXPONENT = -1022;
    public static int D_SIGNIFICAND_WIDTH = 53;
    public static int D_EXP_BIAS = 1023;
    public static long D_EXP_BIT_MASK = 0x7FF0000000000000L;
    public static double Ulp(double d)
    {
        int exp = getExponent(d);

        switch (exp)
        {
            case D_MAX_EXPONENT + 1: return Math.Abs(d);      // NaN or infinity
            case D_MIN_EXPONENT - 1: return Double.Epsilon; // zero or subnormal
            default:
                {
                    // ulp(x) is usually 2^(SIGNIFICAND_WIDTH-1)*(2^ilogb(x))
                    exp = exp - (D_SIGNIFICAND_WIDTH - 1);
                    if (exp >= D_MIN_EXPONENT)
                    {
                        return PowerOfTwoD(exp);
                    }
                    else
                    {
                        // return a subnormal result; left shift integer
                        // representation of Double.MIN_VALUE appropriate
                        // number of positions
                        return DoubleUtils.LongBitsToDouble(1L <<
                                (exp - (D_MIN_EXPONENT - (D_SIGNIFICAND_WIDTH - 1))));
                    }
                }
        }
        ;
    }
    static double PowerOfTwoD(int n)
    {
        return DoubleUtils.LongBitsToDouble(((long)(n + D_EXP_BIAS) << (D_SIGNIFICAND_WIDTH - 1)) & D_EXP_BIT_MASK);
    }

    public static float Scalb(float f, int scaleFactor) => MathF.ScaleB(f, scaleFactor);

    public static double Log1p(double v)
    {
        if (double.IsPositiveInfinity(v))
            return v;
        if (v > 1e16)
            return Math.Log(v);
        var u = 1.0 + v;
        // Kahan's correction for the rounding of 1 + v
        return u == 1.0 ? v : v * Math.Log(u) / (u - 1.0);
    }
}
