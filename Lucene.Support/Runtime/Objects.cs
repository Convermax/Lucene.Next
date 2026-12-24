using System.Collections;
using System.Runtime.CompilerServices;

namespace Lucene.Support;

public class Objects
{
    const int MaxHashInCollections = 3;

    internal interface IJavaSet { }

    internal interface IIdentityMap { }

    internal interface IJavaMap
    {
        IEnumerable<(object? Key, object? Value)> JavaEntries();
    }

    private enum CollectionKind : byte
    {
        None = 0,
        List = 1,
        Set = 2,
        Map = 3,
    }

    private static readonly ConditionalWeakTable<Type, object> KindCache = new();
    private static readonly object KindNone = (byte)CollectionKind.None;
    private static readonly object KindList = (byte)CollectionKind.List;
    private static readonly object KindSet = (byte)CollectionKind.Set;
    private static readonly object KindMap = (byte)CollectionKind.Map;

    private static CollectionKind GetKind(object obj)
    {
        if (obj is string)
            return CollectionKind.None;
        if (obj is IDictionary || obj is IJavaMap)
            return CollectionKind.Map;
        if (obj is IJavaSet)
            return CollectionKind.Set;
        if (obj is IList)
            return CollectionKind.List;
        Type type = obj.GetType();
        if (type.IsPrimitive || type.IsEnum)
            return CollectionKind.None;
        var boxed = KindCache.GetValue(type, static t =>
        {
            foreach (Type iface in t.GetInterfaces())
            {
                if (!iface.IsGenericType)
                    continue;
                Type def = iface.GetGenericTypeDefinition();
                if (def == typeof(IDictionary<,>))
                    return KindMap;
                if (def == typeof(ISet<>))
                    return KindSet;
                if (def == typeof(IList<>))
                    return KindList;
            }
            return KindNone;
        });
        return (CollectionKind)(byte)boxed;
    }

    internal static bool ListEquals(object a, object b)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (GetKind(b) != CollectionKind.List)
            return false;
        if (a is IList la && b is IList lb)
        {
            if (la.Count != lb.Count)
                return false;
            for (int i = 0; i < la.Count; i++)
            {
                if (!Equals(la[i]!, lb[i]!))
                    return false;
            }
            return true;
        }
        return SequenceEqualsBoxed((IEnumerable)a, (IEnumerable)b);
    }

    internal static int ListHashCode(object a)
    {
        var hc = new HashCode();
        int count = 0;
        foreach (object? item in (IEnumerable)a)
        {
            if (count++ == MaxHashInCollections)
                break;
            hc.Add(GetBetterHashCode(item!));
        }
        return hc.ToHashCode();
    }

    internal static bool SetEquals(object a, object b)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (GetKind(b) != CollectionKind.Set)
            return false;
        var buckets = new Dictionary<int, List<object?>>();
        int countB = 0;
        foreach (object? x in (IEnumerable)b)
        {
            countB++;
            int h = GetBetterHashCode(x!);
            if (!buckets.TryGetValue(h, out var bucket))
            {
                bucket = [];
                buckets[h] = bucket;
            }
            bucket.Add(x);
        }
        int countA = 0;
        foreach (object? xa in (IEnumerable)a)
        {
            countA++;
            if (countA > countB)
                return false;
            int h = GetBetterHashCode(xa!);
            if (!buckets.TryGetValue(h, out var bucket))
                return false;
            bool found = false;
            for (int i = 0; i < bucket.Count; i++)
            {
                if (Equals(xa!, bucket[i]!))
                {
                    found = true;
                    break;
                }
            }
            if (!found)
                return false;
        }
        return countA == countB;
    }

    internal static int SetHashCode(object a)
    {
        int hash = 0;
        foreach (object? item in (IEnumerable)a)
            hash += GetBetterHashCode(item!);
        return hash;
    }

    private static IEnumerable<(object? Key, object? Value)> ReadEntries(object map)
    {
        if (map is IJavaMap jm)
            return jm.JavaEntries();
        if (map is IDictionary d)
            return ReadDictionaryEntries(d);
        return ReadReflectedEntries(map);
    }

    private static IEnumerable<(object? Key, object? Value)> ReadDictionaryEntries(IDictionary d)
    {
        foreach (DictionaryEntry e in d)
            yield return (e.Key, e.Value);
    }

    private static IEnumerable<(object? Key, object? Value)> ReadReflectedEntries(object map)
    {
        foreach (object? entry in (IEnumerable)map)
        {
            if (entry is null)
                continue;
            Type et = entry.GetType();
            object? k = et.GetProperty("Key")?.GetValue(entry);
            object? v = et.GetProperty("Value")?.GetValue(entry);
            yield return (k, v);
        }
    }

    internal static bool MapEquals(object a, object b)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (GetKind(b) != CollectionKind.Map)
            return false;
        var buckets = new Dictionary<int, List<(object? Key, object? Value)>>();
        int countB = 0;
        foreach (var entry in ReadEntries(b))
        {
            countB++;
            int h = GetBetterHashCode(entry.Key!);
            if (!buckets.TryGetValue(h, out var bucket))
            {
                bucket = [];
                buckets[h] = bucket;
            }
            bucket.Add(entry);
        }
        int countA = 0;
        foreach (var (ka, va) in ReadEntries(a))
        {
            countA++;
            if (countA > countB)
                return false;
            int h = GetBetterHashCode(ka!);
            if (!buckets.TryGetValue(h, out var bucket))
                return false;
            bool matched = false;
            for (int i = 0; i < bucket.Count; i++)
            {
                if (Equals(ka!, bucket[i].Key!))
                {
                    if (!Equals(va!, bucket[i].Value!))
                        return false;
                    matched = true;
                    break;
                }
            }
            if (!matched)
                return false;
        }
        return countA == countB;
    }

    internal static int MapHashCode(object map)
    {
        int hash = 0;
        foreach (var (k, v) in ReadEntries(map))
            hash += GetBetterHashCode(k!) ^ GetBetterHashCode(v!);
        return hash;
    }

    private static bool SequenceEqualsBoxed(IEnumerable a, IEnumerable b)
    {
        var ea = a.GetEnumerator();
        var eb = b.GetEnumerator();
        try
        {
            while (true)
            {
                bool ma = ea.MoveNext();
                bool mb = eb.MoveNext();
                if (ma != mb)
                    return false;
                if (!ma)
                    return true;
                if (!Equals(ea.Current!, eb.Current!))
                    return false;
            }
        }
        finally
        {
            (ea as IDisposable)?.Dispose();
            (eb as IDisposable)?.Dispose();
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int CheckFromIndexSize(int fromIndex, int size, int length)
    {
        if ((length | fromIndex | size) < 0 || size > length - fromIndex)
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
        if (items is ISet<int>)
            return SetHashCode(items);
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
        return dic is IIdentityMap ? dic.GetHashCode() : MapHashCode(dic);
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
        where T : IComparable<T>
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
        where T : unmanaged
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
        if (ReferenceEquals(l, r))
            return true;
        if (l is IIdentityMap)
            return l.Equals(r);
        if (r is IIdentityMap)
            return r.Equals(l);
        CollectionKind kl = GetKind(l);
        if (kl != CollectionKind.None)
        {
            return kl switch
            {
                CollectionKind.List => ListEquals(l, r),
                CollectionKind.Set => SetEquals(l, r),
                CollectionKind.Map => MapEquals(l, r),
                _ => l.Equals(r),
            };
        }
        return l.Equals(r);
    }

    // Java's lists, sets and maps are equal when their content is; those of .NET compare references.
    public static bool Equals<T>(ICollection<T> a, ICollection<T> b)
    {
        if (a is null || b is null)
            return a is null && b is null;
        if (ReferenceEquals(a, b))
            return true;
        if (a is ISet<T> || b is ISet<T>)
            return a is ISet<T> set && b is ISet<T> && SetEquals(set, b);
        if (a.Count != b.Count)
            return false;
        return SequenceEqualsBoxed(a, b);
    }

    public static bool Equals<K, V>(IDictionary<K, V> a, IDictionary<K, V> b)
    {
        if (a is null || b is null)
            return a is null && b is null;
        if (ReferenceEquals(a, b))
            return true;
        if (a is IIdentityMap)
            return a.Equals(b);
        if (b is IIdentityMap)
            return b.Equals(a);
        if (a.Count != b.Count)
            return false;
        foreach (var entry in a)
        {
            V value;
            try
            {
                if (!b.TryGetValue(entry.Key, out value!))
                    return false;
            }
            catch (ArgumentNullException)
            {
                return false;
            }
            if (!Equals((object)entry.Value!, value!))
                return false;
        }
        return true;
    }

    public static int GetHashCode(object l)
    {
        return l?.GetHashCode() ?? 0;
    }

    private static int GetBetterHashCode(object next)
    {
        if (next is null)
            return 0;
        if (next is IIdentityMap)
            return next.GetHashCode();
        CollectionKind kind = GetKind(next);
        return kind switch
        {
            CollectionKind.Map => MapHashCode(next),
            CollectionKind.List => ListHashCode(next),
            CollectionKind.Set => SetHashCode(next),
            _ => next.GetHashCode(),
        };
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
        where T : notnull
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
        if (@in is not null)
            return @in;
        if (value is null)
            throw new NullReferenceException("supplier");
        T res = value();
        if (res is null)
            throw new NullReferenceException("supplier");
        return res;
    }

    public static string ToString(object input)
    {
        return input is null ? "null" : JavaText.Format(input);
    }
}
