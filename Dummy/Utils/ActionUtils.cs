using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class ActionUtils
{
    public static TOut Apply<TIn,TIn2, TOut>(this Func<TIn, TIn2, TOut> fun,TIn @in,TIn2 @in2)
    {
        return fun(@in, @in2);
    }
    public static TOut Apply<TIn, TOut>(this Func<TIn, TOut> fun, TIn @in)
    {
        return fun(@in);
    }
    public static bool Test<T>(this Predicate<T> fun, T @in)
    {
        return fun(@in);
    }
    public static Predicate<T> Negate<T>(this Predicate<T> fun)
    {
        return (a)=>!fun(a);
    }
}
