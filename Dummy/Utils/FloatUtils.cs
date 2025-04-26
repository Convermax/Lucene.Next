using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class FloatUtils
{
    public static float MIN_NORMAL = J2N.Numerics.Single.MinNormal;

    public static int FloatToIntBits(float f)
    {
        if (float.IsNaN(f))
            return 0x7fc00000;
        return FloatToRawIntBits(f);
    }

    public static int FloatToRawIntBits(float v)
    {
        byte[] bytes = BitConverter.GetBytes(v);

        int result = BitConverter.ToInt32(bytes, 0);

        return result;
    }

    public static float IntBitsToFloat(int v)
    {
        var bytes = BitConverter.GetBytes(v);
        return BitConverter.ToSingle(bytes);
    }

    public static float NextDown(float f)
    {
        throw new NotImplementedException();
    }

    public static float NextUp(float f)
    {
        throw new NotImplementedException();
    }
}
