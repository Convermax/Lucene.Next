using System.Diagnostics.CodeAnalysis;

namespace Lucene.Support;

public class HashSetComparer<T> : IEqualityComparer<HashSet<T>>
{
    public bool Equals(HashSet<T>? x, HashSet<T>? y)
    {
        if (x is not HashSet<T> xset || y is not HashSet<T> yset)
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
