using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public static class DelegateUtils
{
    public static void Accept<T>(this Action<T> action, T arg)
    {
        action(arg);
    }
    public static bool Test(this IntPredicate predicate, int value)
    {
        return predicate(value);
    }
    public static T Get<T>(this Func<T> func)
    {
        return func();
    }
    public static void Accept<T1,T2>(this Action<T1,T2> action, T1 arg1,T2 arg2)
    {
        action(arg1, arg2);
    }
}
