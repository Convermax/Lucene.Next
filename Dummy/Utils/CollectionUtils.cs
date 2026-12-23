using J2N;
using J2N.Collections.Generic;
using J2N.IO;
using J2N.Text;
using Nito.Collections;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Collections.Generic;

public static class CollectionUtils
{
    public static string MapToString<TK, TV>(this IDictionary<TK, TV> map)
    {
        return "{" + string.Join(", ", map.Select(kv => $"{kv.Key}={kv.Value}")) + "}";
    }
    public static TV? Put<TK, TV>(this IDictionary<TK, TV> dic, TK key, TV val)
        where TV: class
    {
        if(dic.TryGetValue(key, out TV? old))
        {
            dic[key] = val;
            return old;
        }
        dic[key] = val;
        return null;
    }
    public static TV? Put<TK, TV>(this IDictionary<TK, TV> dic, TK key, TV val, TV? def = null)
        where TV : struct
    {
        if (dic.TryGetValue(key, out TV old))
        {
            dic[key] = val;
            return old;
        }
        dic[key] = val;
        return null;
    }
    public static TV[][][] Init<TV>(this TV[][][] arr, params int[] vals)
    {
        var slice = vals.Skip(1).ToArray();
        for (var i = 0; i < arr.Length; i++)
        {
            arr[i] = new TV[vals[0]][];
            for (var j = 0; j < vals[0]; j++)
            {
                arr[i][j] = new TV[vals[1]];
            }
        }

        return arr;
    }
    public static TV[][] Init<TV>(this TV[][] arr, params int[] vals)
    {
        var slice = vals.Skip(1).ToArray();
        for(var i = 0; i < arr.Length; i++)
        {
            arr[i] = new TV[vals[0]];
        }

        return arr;
    }
    public static TK FirstKey<TK, TV>(this SortedDictionary<TK, TV> dic)
    {
        throw new NotImplementedException();
    }

    public static TK LastKey<TK, TV>(this SortedDictionary<TK, TV> dic)
    {
        if (dic.Count == 0)
            throw new NoSuchElementException();
        using var e = dic.Keys.GetEnumerator();
        TK last = default!;
        while (e.MoveNext())
            last = e.Current;
        return last;
    }

    private const int ConcurrentLockStripes = 32;
    private static readonly ConditionalWeakTable<object, Lock[]> ConcurrentLocks = new();

    private static Lock LockFor<TK, TV>(ConcurrentDictionary<TK, TV> dic, TK key)
    {
        var stripes = ConcurrentLocks.GetValue(dic, static _ =>
        {
            var arr = new Lock[ConcurrentLockStripes];
            for (int i = 0; i < arr.Length; i++)
            {
                arr[i] = new Lock();
            }

            return arr;
        });
        int hash = key is null ? 0 : dic.Comparer.GetHashCode(key);
        return stripes[hash & (ConcurrentLockStripes - 1)];
    }

    public static TV Compute<TK, TV>(this IDictionary<TK, TV> dic, TK key, Func<TK,TV,TV> remap)
        where TV: class
    {
        if (dic is ConcurrentDictionary<TK, TV> concurrent)
        {
            lock (LockFor(concurrent, key))
            {
                concurrent.TryGetValue(key, out var existing);
                var computed = remap(key, existing);
                if (computed is null)
                {
                    if (existing is not null)
                    {
                        concurrent.TryRemove(key, out _);
                    }

                    return null;
                }

                concurrent[key] = computed;
                return computed;
            }
        }

        var existingValue = dic.GetValueOrDefaultNullable(key);
        var val = remap(key, existingValue);
        if(val is null)
        {
            if (existingValue is null)
                return null;
            dic.Remove(key);
            return val;
        }
        dic[key] = val;
        return val;
    }
    public static TV Compute<TK, TV>(this IDictionary<TK, TV> dic, TK key, Func<TK, TV?, TV> remap, TV dummy = default)
        where TV : struct
    {
        if (dic is ConcurrentDictionary<TK, TV> concurrent)
        {
            lock (LockFor(concurrent, key))
            {
                TV? existing = concurrent.TryGetValue(key, out var found) ? found : null;
                var computed = remap(key, existing);
                concurrent[key] = computed;
                return computed;
            }
        }

        var existingValue = dic.GetValueOrDefaultNullable(key, null);
        var val = remap(key, existingValue);
        dic[key] = val;
        return val;
    }
    public static TV? Compute<TK, TV>(this IDictionary<TK, TV> dic, TK key, Func<TK, TV?, TV?> remap)
        where TV : struct
    {
        if (dic is ConcurrentDictionary<TK, TV> concurrent)
        {
            lock (LockFor(concurrent, key))
            {
                bool hasExisting = concurrent.TryGetValue(key, out var found);
                TV? existing = hasExisting ? found : null;
                var computed = remap(key, existing);
                if (computed is null)
                {
                    if (hasExisting)
                    {
                        concurrent.TryRemove(key, out _);
                    }

                    return null;
                }

                concurrent[key] = computed.Value;
                return computed;
            }
        }

        var existingValue = dic.GetValueOrDefaultNullable(key, null);
        var val = remap(key, existingValue);
        if (val is null)
        {
            if (existingValue is null)
                return null;
            dic.Remove(key);
            return val;
        }
        dic[key] = val.Value;
        return val;
    }
    public static TV GetOrDefault<TK, TV>(this IDictionary<TK, TV> dic, TK key, TV value)
    {
        return dic.TryGetValue(key, out var res) ? res : value;
    }
    public static void Merge<TK, TV>(this IDictionary<TK, TV> dic, TK key, TV value, Func<TV,TV,TV> merge)
    {
        if (dic is ConcurrentDictionary<TK, TV> concurrent)
        {
            lock (LockFor(concurrent, key))
            {
                if (concurrent.TryGetValue(key, out var existing))
                {
                    var merged = merge(existing, value);
                    if (merged is null)
                    {
                        concurrent.TryRemove(key, out _);
                    }
                    else
                    {
                        concurrent[key] = merged;
                    }
                }
                else if (value is not null)
                {
                    concurrent[key] = value;
                }
            }

            return;
        }

        if(!dic.TryAdd(key, value))
        {
            dic[key] = merge(dic[key], value);
        }
    }



    public static ICollection<TV> Values<TK, TV>(this IDictionary<TK, TV> dic)
    {
        return dic.Values;
    }

    public static ISet<TK> KeySet<TK, TV>(this IDictionary<TK, TV> dic)
    {
        return new KeySetView<TK, TV>(dic);
    }
    public static TV ComputeIfAbsent<TK, TV>(this IDictionary<TK, TV> dic,TK key, Func<TK, TV> func)
    {
        if (dic is ConcurrentDictionary<TK, TV> concurrent)
        {
            return concurrent.ComputeIfAbsent(key, func);
        }

        if(dic.TryGetValue(key, out var val))
        {
            return val;
        }
        var res = func(key);
        dic[key] = res;
        return res;
    }
    public static TV ComputeIfAbsent<TK, TV>(this ConcurrentDictionary<TK, TV> dic, TK key, Func<TK, TV> func)
    {
        if (dic.TryGetValue(key, out var val))
        {
            return val;
        }

        lock (LockFor(dic, key))
        {
            if (dic.TryGetValue(key, out val))
            {
                return val;
            }

            var res = func(key);
            if (res is not null)
            {
                dic[key] = res;
            }

            return res;
        }
    }
    public static IEnumerable<KeyValuePair<TK,TV>> EntrySet<TK, TV>(this IEnumerable<KeyValuePair<TK, TV>> dic)
    {
        return dic;
    }


    public static bool IsEmpty<TK>(this Queue<TK> dic)
    {
        return !dic.Any();
    }
    public static bool IsEmpty<TK, TV>(this IDictionary<TK, TV> dic)
    {
        return !dic.Keys.Any();
    }
    public static void ForEach<TK, TV>(this IDictionary<TK, TV> dic,Action<TK,TV> action)
    {
        foreach(var elem in dic)
        {
            action(elem.Key, elem.Value);
        }
    }
    public static void ForEach<TK>(this ICollection<TK> dic, Action<TK> action)
    {
        foreach(var elem in dic)
        {
            action(elem);
        }

    }
    public static TK? PollFirst<TK>(this LinkedList<TK> list)
        where TK : class
    {
        var first = list.First;
        if (first is null)
        {
            return null;
        }
        list.Remove(first);
        return first.Value;
    }

    public static TK? PollFirst<TK>(this LinkedList<TK> list, TK? dummy = null)
        where TK: struct
    {
        var first = list.First;
        if(first is null)
        {
            return null;
        }
        list.Remove(first);
        return first.Value;
    }
    public static TK? GetFirst<TK>(this LinkedList<TK> list)
        where TK : class
    {
        return list.First?.Value;
    }
    public static bool IsEmpty<TK>(this LinkedList<TK> list)
    {
        return !list.Any();
    }
    public static void Add<TK>(this LinkedList<TK> list, TK val)
    {
        list.AddLast(val);
    }
    public static void Add<TK>(this Deque<TK> list, TK val)
    {
        list.AddToBack(val);
    }
    public static void Push<TK>(this Deque<TK> list, TK val)
    {
        list.AddToFront(val);
    }
    public static TK Pop<TK>(this Deque<TK> list)
    {
        return list.RemoveFirst();
    }
    public static TK Peek<TK>(this Deque<TK> list)
    {
        return list[0];
    }
    public static TK Dequeue<TK>(this Deque<TK> list)
    {
        return list.RemoveFirst();
    }
    public static TK? PollFirst<TK>(this Deque<TK> list)
    {
        return list.Count == 0 ? default : list.RemoveFromFront();
    }
    public static IEnumerator<TK> DescendingIterator<TK>(this Deque<TK> list)
    {
        return list.Reverse().GetEnumerator();
    }
    public static void AddFirst<TK>(this Deque<TK> list, TK val)
    {
        list.AddToFront(val);
    }
    public static void AddLast<TK>(this Deque<TK> list, TK val)
    {
        list.AddToBack(val);
    }
    public static TK RemoveFirst<TK>(this Deque<TK> list)
    {
        return list.RemoveFromFront();
    }
    public static TK RemoveLast<TK>(this Deque<TK> list)
    {
        return list.RemoveFromBack();
    }
    public static TK GetFirst<TK>(this Deque<TK> list)
    {
        return list.Peek();
    }
    public static TK GetLast<TK>(this Deque<TK> list)
    {
        return list[list.Count - 1];
    }
    public static TK GetFirst<TK>(this IList<TK> list)
    {
        return list[0];
    }
    public static TK GetLast<TK>(this IList<TK> list)
    {
        return list[list.Count - 1];
    }
    public static TK RemoveFirst<TK>(this IList<TK> list)
    {
        var item = list[0];
        list.RemoveAt(0);
        return item;
    }
    public static bool IsEmpty<TK>(this ICollection<TK> list)
    {
        return !list.Any();
    }
    public static IList<TK> SubList<TK>(this IList<TK> list, int start, int last)
    {
        return new Sublist<TK>(list, start, last);
    }
    public static TK? Poll<TK>(this Queue<TK> list)
    {
        return list.Count == 0 ? default : list.Dequeue();
    }
    public static TK? Poll<TK>(this ConcurrentQueue<TK> list)
    {
        return list.TryDequeue(out var obj) ? obj : default;
    }
    public static void AddAll<TK>(this ICollection<TK> list, IEnumerable<TK> coll)
    {
        foreach (var item in coll)
        {
            list.Add(item);
        }
    }
    public static void AddAll<TK>(this Queue<TK> list, IEnumerable<TK> coll)
    {
        foreach(var item in coll)
        {
            list.Enqueue(item);
        }
    }
    public static void PutAll<TK,TV>(this IDictionary<TK,TV> current, IEnumerable<KeyValuePair<TK, TV>> another)
    {
        foreach (var item in another)
        {
            current[item.Key] = item.Value;
        }
    }
    public static TV PutIfAbsent<TK, TV>(this IDictionary<TK, TV> current, TK key, TV val)
    {
        if (current is ConcurrentDictionary<TK, TV> concurrent)
        {
            while (true)
            {
                if (concurrent.TryGetValue(key, out var existing))
                {
                    return existing;
                }
                if (concurrent.TryAdd(key, val))
                {
                    return default;
                }
            }
        }
        if(current.TryGetValue(key, out var old))
        {
            return old;
        }
        current.Add(key, val);
        return default;
    }
    public static IEnumerable<TK> Spliterator<TK>(this IEnumerable<TK> coll)
    {
        return coll;
    }
    public static bool IsEmpty<TK>(this IEnumerable<TK> list)
    {
        return !list.Any();
    }
    public static Stream<TK> Stream<TK>(this IList<TK> list)
    {
        return new Stream<TK>(list);
    }
    public static Stream<TK> Stream<TK>(this IEnumerable<TK> list)
    {
        return new Stream<TK>(list);
    }
    public static Stream<TK> Stream<TK>(this HashSet<TK> list)
    {
        return new Stream<TK>(list);
    }
    public static bool ContainsAll<TK>(this ISet<TK> list, HashSet<TK> other)
    {
        return list.IsSupersetOf(other);
    }
    public static bool ContainsAll<TK>(this ISet<TK> list, IEnumerable<TK> other)
    {
        return list.IsSupersetOf(other);
    }
    public static bool RemoveIf<TK>(this ISet<TK> list, Func<TK, bool> cb)
    {
        List<TK>? toRemove = null;
        foreach (var item in list)
        {
            if (cb(item))
                (toRemove ??= new List<TK>()).Add(item);
        }
        if (toRemove is null)
            return false;
        bool removed = false;
        foreach (var item in toRemove)
            removed |= list.Remove(item);
        return removed;
    }
    public static bool RemoveIf<TK>(this IList<TK> list, Func<TK, bool> cb)
    {
        var kept = 0;
        for (var i = 0; i < list.Count; i++)
        {
            var item = list[i];
            if (!cb(item))
                list[kept++] = item;
        }
        var removed = list.Count > kept;
        while (list.Count > kept)
        {
            list.RemoveAt(list.Count - 1);
        }
        return removed;
    }
    public static bool ContainsAll<TK>(this ICollection<TK> list, IEnumerable<TK> other)
    {
        foreach(var item in other)
        {
            if (!list.Contains(item))
                return false;
        }
        return true;
    }
    public static bool RetainAll<TK>(this ICollection<TK> list, IEnumerable<TK> other)
    {
        var elements = new List<TK>();
        foreach (var element in list)
            elements.Add(element);
        var removed = false;
        foreach (var element in elements)
        {
            if (!other.Contains(element))
                removed |= list.Remove(element);
        }
        return removed;
    }
    public static bool RemoveAll<TK>(this IList<TK> list, IEnumerable<TK> other)
    {
        var toRemove = other is ISet<TK> s ? s : new System.Collections.Generic.HashSet<TK>(other);
        bool removed = false;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (toRemove.Contains(list[i]))
            {
                list.RemoveAt(i);
                removed = true;
            }
        }
        return removed;
    }
    public static ListIterator ListIterator(this System.Collections.IList list, int count)
    {
        return new ListIterator(list, count);
    }
    public static void Add<TK>(this IList<TK> list, int arg1, params TK[] args)
    {
        throw new NotImplementedException();
    }
    public static void Add<TK>(this Queue<TK> list, TK val)
    {
        list.Enqueue(val);
    }
    public static void Add<TK>(this IList<TK> list, int index, TK val)
    {
        list.Insert(index, val);
    }
    public static bool Add<TK>(this ConcurrentQueue<TK> list, TK val)
    {
        list.Enqueue(val);
        return true;
    }
    public static void Sort<TK>(this IList<TK> list, IComparer<TK> val)
    {
        Collections.Sort(list, val);
    }
    //public static bool IsEmpty<TK, TV>(this AbstractMap<TK,TV> list)
    //{
    //    throw new NotImplementedException();
    //}
    public static char CharAt(this string str, int index)
    {
        return str[index];
    }
    public static char CharAt(this ICharSequence str, int index)
    {
        return str[index];
    }
    public static char CharAt(this StringBuffer str, int index)
    {
        return str[index];
    }
    public static TV? RemoveAt<TK, TV>(this IDictionary<TK, TV> dic, TK key)
    {
        if (dic.TryGetValue(key, out var val))
        {
            dic.Remove(key);
        }
        return val;
    }
    public static TK Remove<TK>(this IList<TK> dic, int index)
    {
        var result = dic[index];
        dic.RemoveAt(index);
        return result;
    }
    public static TK RemoveElement<TK>(this IList<TK> dic, int index)
    {
        var val = dic[index];
        dic.Remove(val);
        return val;
    }
    public static bool RemoveAll<TK>(this ISet<TK> set, IEnumerable<TK> vals)
    {
        if (set.IsReadOnly)
            throw new NotSupportedException();
        // As in Java, the smaller side is walked, so the larger one says what is equal.
        if (vals is ICollection<TK> others && set.Count <= others.Count)
        {
            var found = set.Where(others.Contains).ToList();
            found.ForEach(item => set.Remove(item));
            return found.Count > 0;
        }

        var removed = false;
        foreach(var item in vals)
        {
            removed = set.Remove(item) || removed;
        }
        return removed;
    }
    public static void RetainAll<TK>(this HashSet<TK> set, IEnumerable<TK> vals)
    {
        set.IntersectWith(vals);
    }
    public static TK GetKey<TK, TV>(this KeyValuePair<TK, TV> kv)
    {
        return kv.Key;
    }
    public static TV GetValue<TK, TV>(this KeyValuePair<TK, TV> kv)
    {
        return kv.Value;
    }
    public static SortedDictionary<TK, TV> TailMap<TK, TV>(this SortedDictionary<TK, TV> kv, TK key, bool inclusive = true)
    {;
        var binarySearchResult = kv.Keys.ToList().BinarySearch(key);
        if (binarySearchResult < 0)
            binarySearchResult = ~binarySearchResult;
        else if (!inclusive)
            binarySearchResult++;

        var kvs = kv.Keys.Skip(binarySearchResult).Zip(kv.Values.Skip(binarySearchResult)).Select(i => new KeyValuePair<TK, TV>(i.First, i.Second));
        var dic = new SortedDictionary<TK, TV>();
        dic.AddAll(kvs);
        return dic;
    }
    public static TV GetValueOrDefaultNullable<TK, TV>(this IDictionary<TK, TV> dic, TK key, TV def = default)
        where TV : class
    {
        if (dic.TryGetValue(key, out var value))
        {
            return value;
        }
        return def;
    }
    public static Nullable<TV> GetValueOrDefaultNullable<TK, TV>(this IReadOnlyDictionary<TK, TV> dic, TK key, Nullable<TV> def = null)
        where TV: struct
    {
        if(dic.TryGetValue(key, out var value))
        {
            return value;
        }
        return def;
    }
    public static Nullable<TV> GetValueOrDefaultNullable<TK, TV>(this IDictionary<TK, TV> dic, TK key, Nullable<TV> def = null)
        where TV : struct
    {
        if (dic.TryGetValue(key, out var value))
        {
            return value;
        }
        return def;
    }
    public static Nullable<TV> GetValueOrDefaultNullable<TK, TV>(this Dictionary<TK, TV> dic, TK key, Nullable<TV> def = null)
        where TV : struct
    {
        if (dic.TryGetValue(key, out var value))
        {
            return value;
        }
        return def;
    }
    public static Nullable<TV> GetValueOrDefault<TK, TV>(this TreeMap<TK, TV> dic, TK key, Nullable<TV> def = null)
        where TV : struct
    {
        if (dic.TryGetValue(key, out var value))
        {
            return value;
        }
        return def;
    }
    public static TK RemoveFirstAt<TK>(this LinkedList<TK> list)
    {
        var first = list.First.Value;
        list.RemoveFirst();
        return first;
    }
    public static TK Next<TK>(this IEnumerator<TK> enu)
    {
        if (enu is IPeekableEnumerator<TK> pe)
            return pe.Next();    
        if (!enu.MoveNext())
           throw new NoSuchElementException();
        return enu.Current;
    }
    public static IComparer<TK> ThenComparing<TK>(this IComparer<TK> first, IComparer<TK> second)
    {
        return WrapperUtils.Create((TK c1, TK c2) =>
        {
            int res = first.Compare(c1, c2);
            return (res != 0) ? res : second.Compare(c1, c2);
        });
    }
    public static IComparer<TK> ThenComparingInt<TK>(this IComparer<TK> first, Func<TK, int> second)
    {
        return WrapperUtils.Create((TK c1, TK c2) =>
        {
            int res = first.Compare(c1, c2);
            return (res != 0) ? res : second(c1).CompareTo(second(c2));
        });
    }
    public static IComparer<TK> ThenComparingLong<TK>(this IComparer<TK> first, Func<TK, long> second)
    {
        return WrapperUtils.Create((TK c1, TK c2) =>
        {
            int res = first.Compare(c1, c2);
            return (res != 0) ? res : second(c1).CompareTo(second(c2));
        });
    }
    public static IComparer<TK> ThenComparingDouble<TK>(this IComparer<TK> first, Func<TK, double> second)
    {
        return WrapperUtils.Create((TK c1, TK c2) =>
        {
            int res = first.Compare(c1, c2);
            return (res != 0) ? res : DoubleUtils.Compare(second(c1), second(c2));
        });
    }
    public static IComparer<TK> Reversed<TK>(this IComparer<TK> first)
    {
        return Comparer<TK>.Create((l, r) => first.Compare(r, l));
    }
    public static bool Equals<TKey, TValue>(this Dictionary<TKey, TValue> dict1, Dictionary<TKey, TValue> dict2, Func<TValue, TValue, bool> comparer)
    {
        if (dict1 == dict2) return true;
        if ((dict1 == null) || (dict2 == null)) return false;
        if (dict1.Count != dict2.Count) return false;

        var valueComparer = EqualityComparer<TValue>.Default;
        foreach (var kvp in dict1)
        {
            if (!dict2.TryGetValue(kvp.Key, out var value2)) return false;
            if (!comparer(kvp.Value, value2)) return false;
        }
        return true;
    }
}
