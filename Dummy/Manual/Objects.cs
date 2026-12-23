using System.Collections;
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Globalization;

namespace J2N;
public class Objects
{
    const int MaxHashInCollections = 3;


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int CheckFromIndexSize(int fromIndex, int size, int length)
    {
        if((length | fromIndex | size) < 0 || size > length - fromIndex)
            throw new IndexOutOfRangeException();
        return fromIndex;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long CheckFromIndexSize(long fromIndex, long size, long length)
    {
        if ((length | fromIndex | size) < 0 || size > length - fromIndex)
            throw new IndexOutOfRangeException();
        return fromIndex;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int CheckFromToIndex(int fromIndex, int toIndex, int length)
    {
        if (fromIndex < 0 || fromIndex > toIndex || toIndex > length)
            throw new IndexOutOfRangeException();
        return fromIndex;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int CheckIndex(int index, int length)
    {
        if (index < 0) throw new IndexOutOfRangeException();
        if (length < 0) throw new IndexOutOfRangeException();
        if (index >= length) throw new IndexOutOfRangeException();
        return index;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long CheckIndex(long index, long length)
    {
        if (index < 0 || index >= length)
            throw new IndexOutOfRangeException();
        return index;
    }
    public static int Hash(params int[] items)
    {
        if (items is null)
            return 0;
        var hc = new HashCode();
        foreach (var item in items)
        {
            hc.Add(item);
        }
        return hc.ToHashCode();
    }
    public static int Hash(IEnumerable<int> items)
    {
        if (items is null)
            return 0;
        var hc = new HashCode();
        var maxItems = MaxHashInCollections;
        foreach (var item in items)
        {
            if (maxItems-- == 0)
                break;
            hc.Add(item);
        }
        return hc.ToHashCode();
    }
    public static int Hash(params object[] objList)
    {
        if (objList is null)
            return 0;
        var hc = new HashCode();
        foreach (var item in objList) 
        {
            hc.Add(GetBetterHashCode(item));
        }
        return hc.ToHashCode();
    }
    public static int Hash(IDictionary dic)
    {
        if (dic is null)
            return 0;
        int hash = 0;
        foreach (DictionaryEntry entry in dic)
        {
            hash += HashCode.Combine(GetBetterHashCode(entry.Key), GetBetterHashCode(entry.Value));
        }
        return hash;
    }
    public static int Hash(params IEquatable<object>[] objList)
    {
        if (objList is null)
            return 0;
        var hc = new HashCode();
        foreach (var item in objList)
        {
            hc.Add(item?.GetHashCode() ?? 0);
        }
        return hc.ToHashCode();
    }
    public static int Hash<T>(IList<T> objList)
        where T: IComparable<T>
    {
        if (objList is null)
            return 0;
        var hc = new HashCode();
        var maxItems = MaxHashInCollections;
        foreach (var item in objList)
        {
            if (maxItems-- == 0)
                break;
            hc.Add(item is null ? 0 : item.GetHashCode());
        }
        return hc.ToHashCode();
    }
    public static int Hash<T>(params T[] objList)
        where T : IComparable<T>
    {
        if (objList is null)
            return 0;
        var hc = new HashCode();
        foreach (var item in objList)
        {
            hc.Add(item is null ? 0 : item.GetHashCode());
        }
        return hc.ToHashCode();
    }

    public static int Hash(string str)
    {
        return str?.GetHashCode() ?? 0;
    }
    public static int Hash<T>(T primitive)
        where T: unmanaged
    {
        return primitive.GetHashCode();
    }
    public static int Hash<A, B>(A a, B b)
        where A : unmanaged
        where B : unmanaged
    {
        var hc = new HashCode();
        hc.Add(a.GetHashCode());
        hc.Add(b.GetHashCode());
        return hc.ToHashCode();
    }

    public static bool Equals(object l, object r)
    {
        if (l is null || r is null)
            return l is null && r is null;
        return l.Equals(r);
    }
    // Java's lists, sets and maps are equal when their content is; those of .NET compare references.
    public static bool Equals<T>(ICollection<T> a, ICollection<T> b)
    {
        if (a is null || b is null)
            return a is null && b is null;
        if (a.Equals(b))
            return true;
        if (a is ISet<T> || b is ISet<T>)
            return a is ISet<T> set && b is ISet<T> && set.SetEquals(b);
        return Enumerable.SequenceEqual(a, b);
    }
    public static bool Equals<K, V>(IDictionary<K, V> a, IDictionary<K, V> b)
    {
        if (a is null || b is null)
            return a is null && b is null;
        return a.Count == b.Count && a.All(entry => b.TryGetValue(entry.Key, out V value) && Equals((object)entry.Value, value));
    }
    public static int GetHashCode(object l)
    {
        return l?.GetHashCode() ?? 0;
    }
    private static int GetBetterHashCode(object next)
    {
        if (next is null)
        {
            return 0;
        }
        if(next is IDictionary dic)
        {
            return Hash(dic);
        }
        if (next is IList list)
        {
            var hc = new HashCode();
            foreach (var item in list.Cast<object>().Take(MaxHashInCollections))
            {
                hc.Add(GetBetterHashCode(item));
            }
            return hc.ToHashCode();
        }
        if (next is IReadOnlyCollection<object> set)
        {
            return set.Sum(item => (long)GetBetterHashCode(item)).GetHashCode();
        }
        return next.GetHashCode();
    }

    public static bool IsNull<T>(T val)
    {
        return val is null;
    }

    public static bool NonNull<T>(T val)
    {
        return val is not null;
    }

    public static T RequireNonNull<T>(T? @in)
        where T: notnull
    {
        if (@in is null)
            throw new NullReferenceException();
        return @in;
    }

    public static T RequireNonNull<T>(T @in, string message)
    {
        if (@in is null)
            throw new NullReferenceException(message);
        return @in;
    }

    public static T RequireNonNullElseGet<T>(T? @in, Func<T> value)
    {
        if (@in is null)
            return value();
        return @in;
    }

    public static string ToString(object input)
    {
        return Convert.ToString(input, CultureInfo.InvariantCulture);
    }
}