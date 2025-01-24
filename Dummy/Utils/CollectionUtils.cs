using J2N.IO;
using J2N.Text;
using Nito.Collections;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace System.Collections.Generic;

public static class CollectionUtils
{
    public static TV Put<TK, TV>(this IDictionary<TK, TV> dic, TK key, TV val)
    {
        return dic[key] = val;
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
        throw new NotImplementedException();
    }

    public static TV Compute<TK, TV>(this IDictionary<TK, TV> dic, TK key, Func<TK,TV,TV> remap)
    {
        throw new NotImplementedException();
    }
    public static TV GetOrDefault<TK, TV>(this IDictionary<TK, TV> dic, TK key, TV value)
    {
        throw new NotImplementedException();
    }
    public static void Merge<TK, TV>(this IDictionary<TK, TV> dic, TK key, TV value, Func<TV,TV,TV> merge)
    {
        throw new NotImplementedException();
    }



    public static ICollection<TV> Values<TK, TV>(this IDictionary<TK, TV> dic)
    {
        return dic.Values;
    }

    public static HashSet<TK> KeySet<TK, TV>(this IDictionary<TK, TV> dic)
    {
        return dic.Keys.ToHashSet();
    }
    public static TV ComputeIfAbsent<TK, TV>(this IDictionary<TK, TV> dic,TK key, Func<TK, TV> func)
    {
        throw new NotImplementedException();
    }
    public static HashSet<KeyValuePair<TK,TV>> EntrySet<TK, TV>(this IEnumerable<KeyValuePair<TK, TV>> dic)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();

    }
    public static void ForEach<TK>(this ICollection<TK> dic, Action<TK> action)
    {
        throw new NotImplementedException();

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
        throw new NotImplementedException();
    }
    public static TK Pop<TK>(this Deque<TK> list)
    {
        throw new NotImplementedException();
    }
    public static TK Peek<TK>(this Deque<TK> list)
    {
        throw new NotImplementedException();
    }
    public static TK Dequeue<TK>(this Deque<TK> list)
    {
        throw new NotImplementedException();
    }
    public static TK PollFirst<TK>(this Deque<TK> list)
    {
        throw new NotImplementedException();
    }
    public static IEnumerator<TK> DescendingIterator<TK>(this Deque<TK> list)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }
    public static TK GetLast<TK>(this Deque<TK> list)
    {
        throw new NotImplementedException();
    }
    public static bool IsEmpty<TK>(this ICollection<TK> list)
    {
        return !list.Any();
    }
    public static IList<TK> SubList<TK>(this ICollection<TK> list, int start, int last)
    {
        throw new NotImplementedException();
    }
    public static void ToArray<TK>(this IList<TK> list, TK[] dest)
    {
        throw new NotImplementedException();
    }
    public static TK Poll<TK>(this Queue<TK> list)
    {
        throw new NotImplementedException();
    }
    public static TK Poll<TK>(this ConcurrentQueue<TK> list)
    {
        throw new NotImplementedException();
    }
    public static void AddAll<TK>(this ICollection<TK> list, IEnumerable<TK> coll)
    {
        throw new NotImplementedException();
    }
    public static void AddAll<TK>(this Queue<TK> list, IEnumerable<TK> coll)
    {
        throw new NotImplementedException();
    }
    public static void PutAll<TK,TV>(this IDictionary<TK,TV> current, IEnumerable<KeyValuePair<TK, TV>> another)
    {
        throw new NotImplementedException();
    }
    public static TV PutIfAbsent<TK, TV>(this IDictionary<TK, TV> current, TK key, TV val)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }
    public static Stream<TK> Stream<TK>(this IEnumerable<TK> list)
    {
        throw new NotImplementedException();
    }
    public static Stream<TK> Stream<TK>(this HashSet<TK> list)
    {
        throw new NotImplementedException();
    }
    public static bool ContainsAll<TK>(this HashSet<TK> list, HashSet<TK> other)
    {
        throw new NotImplementedException();
    }
    public static bool ContainsAll<TK>(this HashSet<TK> list, IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }
    public static bool RetainAll<TK>(this ICollection<TK> list, IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }
    public static bool ContainsAll<TK>(this IList<TK> list, IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }
    public static bool RemoveAll<TK>(this IList<TK> list, IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }
    public static ListIterator<TK> ListIterator<TK>(this IList<TK> list, int count)
    {
        throw new NotImplementedException();
    }
    public static void Add<TK>(this IList<TK> list, int arg1, params TK[] args)
    {
        throw new NotImplementedException();
    }
    public static void Add<TK>(this Queue<TK> list, TK val)
    {
        throw new NotImplementedException();
    }
    public static void Add<TK>(this IList<TK> list, int index, TK val)
    {
        list.Insert(index, val);
    }
    public static bool Add<TK>(this ConcurrentQueue<TK> list, TK val)
    {
        throw new NotImplementedException();
    }
    public static void Sort<TK>(this IList<TK> list, IComparer<TK> val)
    {
        throw new NotImplementedException();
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
    public static TV RemoveAt<TK, TV>(this IDictionary<TK, TV> dic, TK key)
    {
        var val = dic[key];
        dic.Remove(key);
        return val;
    }
    public static TK Remove<TK>(this IList<TK> dic, int index)
    {
        throw new NotImplementedException();
    }
    public static TK RemoveElement<TK>(this IList<TK> dic, int index)
    {
        throw new NotImplementedException();
    }
    public static bool RemoveAll<TK>(this HashSet<TK> set, IEnumerable<TK> vals)
    {
        throw new NotImplementedException();
    }
    public static void RetainAll<TK>(this HashSet<TK> set, IEnumerable<TK> vals)
    {
        throw new NotImplementedException();
    }
    public static TK GetKey<TK, TV>(this KeyValuePair<TK, TV> kv)
    {
        return kv.Key;
    }
    public static TV GetValue<TK, TV>(this KeyValuePair<TK, TV> kv)
    {
        return kv.Value;
    }
    public static SortedDictionary<TK, TV> TailMap<TK, TV>(this SortedDictionary<TK, TV> kv, TK key)
    {
        throw new NotImplementedException();
    }
    public static TK RemoveFirstAt<TK>(this LinkedList<TK> list)
    {
        var first = list.First.Value;
        list.RemoveFirst();
        return first;
    }
    public static TK Next<TK>(this IEnumerator<TK> enu)
    {
        if (!enu.MoveNext())
            throw new Exception();
        return enu.Current;
    }
    public static IComparer<TK> ThenComparing<TK>(this IComparer<TK> first, IComparer<TK> second)
    {
        throw new NotImplementedException();
    }
    public static IComparer<TK> ThenComparing<TK>(this IComparer<TK> first, IComparable<TK> second)
    {
        throw new NotImplementedException();
    }
    public static IComparer<TK> ThenComparingInt<TK>(this IComparer<TK> first, Func<TK, int> second)
    {
        throw new NotImplementedException();
    }
    public static IComparer<TK> Reversed<TK>(this IComparer<TK> first)
    {
        throw new NotImplementedException();
    }
}
