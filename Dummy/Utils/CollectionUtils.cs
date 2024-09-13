using J2N.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System.Collections.Generic;

public static class CollectionUtils
{
    public static TV Put<TK, TV>(this IDictionary<TK, TV> dic, TK key, TV val)
    {
        return dic[key] = val;
    }

    public static AbstractCollection<TV> Values<TK, TV>(this IDictionary<TK, TV> dic)
    {
        throw new NotImplementedException();
    }

    public static HashSet<TK> KeySet<TK, TV>(this IDictionary<TK, TV> dic)
    {
        throw new NotImplementedException();
    }
    public static HashSet<KeyValuePair<TK,TV>> EntrySet<TK, TV>(this IDictionary<TK, TV> dic)
    {
        throw new NotImplementedException();
    }


    public static bool IsEmpty<TK, TV>(this IDictionary<TK, TV> dic)
    {
        return !dic.Keys.Any();
    }
    public static void ForEach<TK, TV>(this IDictionary<TK, TV> dic,Action<TK,TV> action)
    {
        throw new NotImplementedException();

    }
    public static bool IsEmpty<TK>(this LinkedList<TK> list)
    {
        return !list.Any();
    }
    public static bool IsEmpty<TK>(this IList<TK> list)
    {
        return !list.Any();
    }
    public static Stream<TK> Stream<TK>(this IList<TK> list)
    {
        throw new NotImplementedException();
    }
    public static void Add<TK>(this IList<TK> list, int arg1, params TK[] args)
    {
        throw new NotImplementedException();
    }
    public static void Sort<TK>(this IList<TK> list, object val)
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
    public static TK GetKey<TK, TV>(this KeyValuePair<TK, TV> kv)
    {
        return kv.Key;
    }
    public static TV GetValue<TK, TV>(this KeyValuePair<TK, TV> kv)
    {
        return kv.Value;
    }
    public static TK RemoveFirstAt<TK>(this LinkedList<TK> list)
    {
        throw new NotImplementedException();
    }
    public static bool HasNext<TK>(this IEnumerator<TK> enu)
    {
        throw new NotImplementedException();
    }
    public static TK Next<TK>(this IEnumerator<TK> enu)
    {
        throw new NotImplementedException();
    }
}
