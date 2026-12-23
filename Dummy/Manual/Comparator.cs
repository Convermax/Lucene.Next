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
        return WrapperUtils.Create<T>((l, r) => DoubleUtils.Compare(value(l), value(r)));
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

    private static readonly IComparer<double> doubleOrder = Comparer<double>.Create(DoubleUtils.Compare);
    private static readonly IComparer<float> floatOrder = Comparer<float>.Create(FloatUtils.Compare);

    // Java orders strings by UTF-16 code unit, floats and doubles with NaN last and -0.0 before 0.0. .NET does neither.
    internal static IComparer<T> Natural<T>()
    {
        if (typeof(T) == typeof(string))
            return (IComparer<T>)StringComparer.Ordinal;
        if (typeof(T) == typeof(double))
            return (IComparer<T>)doubleOrder;
        if (typeof(T) == typeof(float))
            return (IComparer<T>)floatOrder;
        return Comparer<T>.Default;
    }
}
