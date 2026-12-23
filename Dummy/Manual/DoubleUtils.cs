using J2N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class DoubleUtils
{
    public static int Compare(double d1, double d2)
    {
        if (d1 < d2)
            return -1;
        if (d1 > d2)
            return 1;
        return DoubleToInt64Bits(d1).CompareTo(DoubleToInt64Bits(d2));
    }

    public static long DoubleToInt64Bits(double value)
    {
        if (double.IsNaN(value))
            return 0x7ff8000000000000L;

        return DoubleToRawInt64Bits(value);
    }
    public static long DoubleToRawInt64Bits(double value)
    {
        var bytes = BitConverter.GetBytes(value);
        return BitConverter.ToInt64(bytes, 0);
    }

    internal static double LongBitsToDouble(long v)
    {
        var bytes = BitConverter.GetBytes(v);
        return BitConverter.ToDouble(bytes);
    }
}
