using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class FloatUtils
{
    public static float MIN_NORMAL = J2N.Numerics.Single.MinNormal;

    public static int Compare(float f1, float f2)
    {
        if (f1 < f2)
            return -1;
        if (f1 > f2)
            return 1;
        return FloatToIntBits(f1).CompareTo(FloatToIntBits(f2));
    }

    public static int FloatToIntBits(float f)
    {
        if (float.IsNaN(f))
            return 0x7fc00000;
        return FloatToRawIntBits(f);
    }

    public static int FloatToRawIntBits(float v)
    {
        return BitConverter.SingleToInt32Bits(v);
    }

    public static float IntBitsToFloat(int v)
    {
        return BitConverter.Int32BitsToSingle(v);
    }

    public static float Float16ToFloat(short floatBinary16)
    {
        return (float)BitConverter.Int16BitsToHalf(floatBinary16);
    }

    public static short FloatToFloat16(float f)
    {
        return BitConverter.HalfToInt16Bits((Half)f);
    }

    public static float NextDown(float f)
    {
        return MathUtils.NextDown(f);
    }

    public static float NextUp(float f)
    {
        return MathUtils.NextUp(f);
    }
}
