using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class EnumUtils
{
    public static string Name<T>(this T eval)
        where T: struct, Enum
    {
        return Enum.GetName<T>( eval);
    }
    public static int Ordinal<T>(this T eval)
        where T : struct, Enum
    {
        throw new NotImplementedException();
    }
    public static bool IsCompatibleWith<T, TOther>(this T eval, TOther compatCheck)
        where T : struct, Enum
        where TOther: struct, Enum
    {
        throw new NotImplementedException();
    }
}
