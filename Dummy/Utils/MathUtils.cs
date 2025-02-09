using J2N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class MathUtils
{
    //unlike Math.Abs it does not throw on edge cases
    public static long Abs(long a)
    {
        if(a > 0)
        {
            return a;
        }
        else
        {
            return -a;
        }
    }

    public static int CeilDiv(int x, int y)
    {
        int q = x / y;
        // if the signs are the same and modulo not zero, round up
        if ((x ^ y) >= 0 && (q * y != x))
        {
            return q + 1;
        }
        return q;
    }

    public static int FloorMod(long v, long gcd)
    {
        throw new NotImplementedException();
    }

    public static double Hypot(double v1, double v2)
    {
        throw new NotImplementedException();
    }

    public static double NextAfter(double start, double direction)
    {
        if (start > direction)
        { // descending
            if (start != 0.0d)
            {
                long transducer = BitConversion.DoubleToRawInt64Bits(start);
                return BitConversion.Int64BitsToDouble(transducer + ((transducer > 0L) ? -1L : 1L));
            }
            else
            { // start == 0.0d && direction < 0.0d
                return -double.MinValue;
            }
        }
        else if (start < direction)
        { // ascending
            // Add +0.0 to get rid of a -0.0 (+0.0 + -0.0 => +0.0)
            // then bitwise convert start to integer.
            long transducer = BitConversion.DoubleToRawInt64Bits(start + 0.0d);
            return BitConversion.Int64BitsToDouble(transducer + ((transducer >= 0L) ? 1L : -1L));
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

    public static double NextDown(int v)
    {
        throw new NotImplementedException();
    }
    public static float NextDown(float v)
    {
        throw new NotImplementedException();
    }

    public static double NextDown(double d)
    {
        if (double.IsNaN(d) || d == Double.NegativeInfinity)
            return d;
        else
        {
            if (d == 0.0)
                return -Double.MinValue;
            else
                return BitConversion.Int64BitsToDouble(BitConversion.DoubleToRawInt64Bits(d) +
                                               ((d > 0.0d) ? -1L : +1L));
        }
    }

    public static float NextUp(float d)
    {
        throw new NotImplementedException();
    }
    public static double NextUp(double d)
    {
        throw new NotImplementedException();
    }

    public static double ToDegrees(double minLat)
    {
        throw new NotImplementedException();
    }

    public static double ToRadians(double degrees)
    {
        return (Math.PI / 180d) * degrees;
    }

    public static float Ulp(float dval)
    {
        throw new NotImplementedException();
    }
}
