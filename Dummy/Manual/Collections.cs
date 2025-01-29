using J2N.IO;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ConcurrentCollections;
using J2N.Collections.Generic;
using System.Diagnostics.Tracing;

namespace System.Collections.Generic;
public class Collections
{
    public static void Swap<T>(IList<T> list, int i, int j)
    {
        T tmp = list[i];
        list[i] = list[j];
        list[j] = tmp;
    }

    public static List<T> EmptyList<T>()
    {
        return new List<T>();
    }

    public static Dictionary<TK, TV> EmptyMap<TK,TV>()
    {
        return new Dictionary<TK, TV>();
    }

    public static HashSet<TK> EmptySet<TK>()
    {
        return new HashSet<TK>();
    }

    public static IComparer<T> ReverseOrder<T>(IComparer<T> order)
    {
        throw new NotImplementedException();
    }

    public static void Shuffle<T>(IList<T> list, Random rng)
    {
        int n = list.Count;
        while (n > 1)
        {
            n--;
            int k = rng.Next(n + 1);
            T value = list[k];
            list[k] = list[n];
            list[n] = value;
        }
    }

    public static HashSet<T> Singleton<T>(T freq)
    {
        return new HashSet<T> { freq };
    }

    public static void Sort<T>(IList<T> wordList)
    {
        if(wordList is List<T> list)
        {
            list.Sort();
            return;
        }
        throw new NotImplementedException();
    }
    public static void Sort<T>(IList<T> wordList,IComparer<T> comparer)
    {
        if(wordList is List<T> realList)
        {
            realList.Sort(comparer);
        }
        else
        {
            throw new NotImplementedException();
        }
    }

    public static Dictionary<TK, TV> SynchronizedMap<TK,TV>(Dictionary<TK, TV> dictionary)
    {
        //TODO: make syncronized
        return dictionary.ToDictionary();
    }

    public static List<T> SingletonList<T>(T val)
    {
        return new List<T> { val };
    }

    public static Dictionary<TK,TV> UnmodifiableMap<TK, TV>(IDictionary<TK, TV>? mapping)
    {
        //TODO: make unmodifiable
        return mapping.ToDictionary();
    }

    public static HashSet<T> UnmodifiableSet<T>(ISet<T> hashSet)
    {
        return hashSet.ToHashSet();
    }

    public static List<T> UnmodifiableList<T>(IList<T> fields)
    {
        //TODO: make unmodifiable
        return fields.ToList();
    }

    public static ICollection<T>? UnmodifiableCollection<T>(ICollection<T> collection)
    {
        //TODO: make unmodifiable
        return collection.ToList();
    }

    public static ConcurrentHashSet<T> SynchronizedSet<T>(HashSet<T> value)
    {
        return new ConcurrentHashSet<T>();
    }

    public static ConcurrentHashSet<T> SynchronizedSet<T>(LinkedHashSet<T> value)
    {
        return new ConcurrentHashSet<T>(value);
    }


    public static HashSet<TK> NewSetFromMap<TK, TV>(WeakHashMap<TK, TV> weakHashMap)
    {
        return weakHashMap.Keys.ToHashSet();
    }
    public static HashSet<TK> NewSetFromMap<TK, TV>(IdentityHashMap<TK, TV> weakHashMap)
    {
        return weakHashMap.Keys.ToHashSet();
    }

    public static void AddAll<T>(ISet<T> completeReaderSet, T[] readers)
    {
        foreach (var reader in readers)
        {
            completeReaderSet.Add(reader);
        }
    }
    public static void AddAll<T>(IList<T> completeReaderSet, T[] readers)
    {
        throw new NotImplementedException();
    }

    public static IEnumerator<T> EmptyIterator<T>()
    {
        throw new NotImplementedException();
    }

    public static Dictionary<T1, T2> SingletonMap<T1, T2>(T1 v1, T2 v2)
    {
        return new Dictionary<T1, T2> { { v1, v2 } };
    }

    public static IList<T> SynchronizedList<T>(List<T> subDocs)
    {
        throw new NotImplementedException();
    }

    public static void Reverse<T>(IList<T> cleanupQueue)
    {
        throw new NotImplementedException();
    }

    public static IComparer<T> ReverseOrder<T>()
    {
        return WrapperUtils.Create((T l, T r) => Comparer<T>.Default.Compare(r, l));
    }

    public static int BinarySearch<T>(IList<T> terms, T target)
    {
        throw new NotImplementedException();
    }
}