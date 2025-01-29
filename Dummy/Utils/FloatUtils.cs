using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class FloatUtils
{
    public static float MIN_NORMAL { get{ throw new NotImplementedException(); } }

    public static int FloatToIntBits(float f)
    {
        return BitConverter.ToInt32(BitConverter.GetBytes(f), 0);
    }
    public static int FloatToIntBits(float? v)
    {
        throw new NotImplementedException();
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
