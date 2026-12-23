using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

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

    public static IComparer<T> Comparing<T, K>(Func<T, K> value)
        where K: IComparable<K>
    {
        var order = Natural<K>();
        return WrapperUtils.Create<T>((l, r) => order.Compare(value(l), value(r)));
    }


    public static IComparer<T> Comparing<T, K>(Func<T, K> value, IComparer<K> comparer)
    {
        return WrapperUtils.Create<T>((l, r) => comparer.Compare( value(l), value(r)));
    }
    public static IComparer<T> NaturalOrder<T>()
        where T: IComparable<T>
    {
        return Natural<T>();
    }

    public static IComparer<T> ReverseOrder<T>()
        where T : IComparable<T>
    {
        var order = Natural<T>();
        return WrapperUtils.Create<T>((l, r) => order.Compare(r, l));
    }

    // Java orders strings by UTF-16 code unit; .NET's default string comparer is culture-sensitive.
    internal static IComparer<T> Natural<T>()
    {
        return typeof(T) == typeof(string) ? (IComparer<T>)StringComparer.Ordinal : Comparer<T>.Default;
    }
}
