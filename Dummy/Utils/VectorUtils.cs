using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class VectorUtils
{
    public static Vector<T> Mul<T>(this Vector<T> vec, Vector<T> another)
    {
        return vec * another;
    }
    public static Vector<T> Add<T>(this Vector<T> vec, Vector<T> another)
    {
        return vec + another;
    }
    public static Vector<T> Sub<T>(this Vector<T> vec, Vector<T> another)
    {
        return vec - another;
    }
    public static Vector<T> ConvertShape<T>(this Vector<T> vec, Vector<T> another)
    {
        return vec * another;
    }
    public static Vector<TB> ConvertShape<TA,TB>(this Vector<TA> vec, VectorOperators operation, VectorSpecies<TB> another, int part)
    {
        throw new NotImplementedException();
    }
    public static Vector<TB> ConvertShape<TB>(this ShortVector vec, VectorOperators operation, VectorSpecies<TB> another, int part)
    {
        throw new NotImplementedException();
    }
    public static ShortVector ReinterpretAsShorts(this Vector<short> vec)
    {
        throw new NotImplementedException();
    }
    public static IntVector ReinterpretAsInts(this Vector<int> vec)
    {
        throw new NotImplementedException();
    }


}
