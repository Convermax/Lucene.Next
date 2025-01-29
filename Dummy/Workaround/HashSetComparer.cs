using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class HashSetComparer<T> : IEqualityComparer<HashSet<T>>
{
    public bool Equals(HashSet<T>? x, HashSet<T>? y)
    {
        if(x is not HashSet<T> xset || y is not HashSet<T> yset)
        {
            return false;
        }
        return xset.SetEquals(yset);
    }

    public int GetHashCode([DisallowNull] HashSet<T> obj)
    {
        return obj.Count;
    }
}
