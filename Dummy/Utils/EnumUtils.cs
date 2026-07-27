using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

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
        return Array.IndexOf(Enum.GetValues<T>(), eval);
    }

    public static bool Subsumes<T>(this T eval, T otherVal)
        where T : struct, Enum
    {
        throw new NotImplementedException();
    }
}
