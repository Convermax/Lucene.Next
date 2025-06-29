using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class Comparator
{
    public static IComparer<T> ComparingInt<T>(Func<T, int> value)
    {
        return WrapperUtils.Create<T>((l, r) => value(l).CompareTo(value(r)));
    }
    public static IComparer<T> ComparingLong<T>(Func<T, long> value)
    {
        return WrapperUtils.Create<T>((l, r) => value(l).CompareTo(value(r)));
    }
    public static IComparer<T> ComparingDouble<T>(Func<T, double> value)
    {
        return WrapperUtils.Create<T>((l, r) => value(l).CompareTo(value(r)));
    }

    public static IComparer<T> Comparing<T>(Func<T, IComparable> value)
    {
        return WrapperUtils.Create<T>((l, r) => value(l).CompareTo(value(r)));
    }
    public static IComparer<T> Comparing<T, T2>(Func<T, IComparable<T2>> value)
    {
        throw new NotImplementedException();
    }
    public static IComparer<T> Comparing<T, K>(Func<T, K> func)
        where K: IComparable<K>
    {
        return WrapperUtils.Create<T>((l, r) => func(l).CompareTo(func(r)));
    }

    public static IComparer<T> NaturalOrder<T>()
        where T: IComparable<T>
    {
        return WrapperUtils.Create<T>((l, r) => l.CompareTo(r));
    }

    public static IComparer<T> ReverseOrder<T>()
        where T : IComparable<T>
    {
        return WrapperUtils.Create<T>((l, r) => - l.CompareTo(r));
    }
}
