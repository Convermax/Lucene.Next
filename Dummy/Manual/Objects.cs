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
        var hc = new HashCode();
        var maxKeys = MaxHashInCollections;
        foreach (var key in dic.Keys)
        {
            if (maxKeys-- == 0)
                break;
            hc.Add(GetBetterHashCode(key));
        }
        var maxValues = MaxHashInCollections;
        foreach (var val in dic.Values)
        {
            if (maxValues-- == 0)
                break;
            hc.Add(GetBetterHashCode(val));
        }
        return hc.ToHashCode();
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
        if (l is null && r is null)
            return true;
        if (l is null || r is null)
            return false;
        return l.Equals(r);
    }
    public static bool Equals<T>(IComparable<T> a,T  b)
        where T: class
    {
        if (a is null && b is null)
            return true;
        if (a is null || b is null)
            return false;
        return a.CompareTo(b) == 0;
    }
    public static bool Equals<T>(IList<T> a, IList<T> b)
        where T : class
    {
        if (a is null && b is null)
            return true;
        if (a is null || b is null)
            return false;
        return Enumerable.SequenceEqual(a, b);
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
        if(next is IReadOnlyCollection<object> coll)
        {
            var hc = new HashCode();
            var maxItems = MaxHashInCollections;
            foreach (var item in coll)
            {
                if (maxItems-- == 0)
                    break;
                hc.Add(GetBetterHashCode(item));
            }
            return hc.ToHashCode();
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