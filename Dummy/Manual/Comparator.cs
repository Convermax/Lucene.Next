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
        throw new NotImplementedException();
    }
    public static IComparer<T> ComparingLong<T>(Func<T, long> value)
    {
        throw new NotImplementedException();
    }
    public static IComparer<T> ComparingDouble<T>(Func<T, double> value)
    {
        throw new NotImplementedException();
    }

    public static IComparer<T> Comparing<T>(Func<T, IComparable> value)
    {
        throw new NotImplementedException();
    }
    public static IComparer<T> Comparing<T, T2>(Func<T, IComparable<T2>> value)
    {
        throw new NotImplementedException();
    }
    public static IComparer<T> Comparing<T, K>(Func<T, K> value)
        where K: IComparable<K>
    {
        throw new NotImplementedException();
    }

    public static IComparer<T> NaturalOrder<T>()
        where T: IComparable<T>
    {
        return WrapperUtils.Create<T>((l, r) => l.CompareTo(r));
    }
}
