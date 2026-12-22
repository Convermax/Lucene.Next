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
using System.Collections.Frozen;
using J2N;
using System.Collections.Concurrent;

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

    public static IDictionary<TK, TV> EmptyMap<TK,TV>()
    {
        return FrozenDictionary<TK, TV>.Empty;
    }

    public static ISet<TK> EmptySet<TK>()
    {
        return FrozenSet<TK>.Empty;
    }

    public static IComparer<T> ReverseOrder<T>(IComparer<T> order)
    {
        return WrapperUtils.Create((T l, T r) => order.Compare(r, l));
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

    public static ISet<T> Singleton<T>(T freq)
    {
        return new HashSet<T> { freq }.ToFrozenSet();
    }

    public static void Sort<T>(IList<T> wordList)
    {
        Sort(wordList, typeof(T) == typeof(string) ? (IComparer<T>)StringComparer.Ordinal : Comparer<T>.Default);
    }
    public static void Sort<T>(IList<T> wordList,IComparer<T> comparer)
    {
        // Java's sort is stable; List<T>.Sort is not.
        comparer ??= typeof(T) == typeof(string) ? (IComparer<T>)StringComparer.Ordinal : Comparer<T>.Default;
        var sorted = wordList.OrderBy(x => x, comparer).ToArray();
        for (var i = 0; i < sorted.Length; i++)
        {
            wordList[i] = sorted[i];
        }
    }

    public static Dictionary<TK, TV> SynchronizedMap<TK,TV>(Dictionary<TK, TV> dictionary)
    {
        //TODO: make syncronized
        return dictionary;
    }

    public static List<T> SingletonList<T>(T val)
    {
        return new List<T> { val };
    }

    public static IDictionary<TK,TV> UnmodifiableMap<TK, TV>(IDictionary<TK, TV>? mapping)
    {
        return new FrozenViewMap<TK, TV>(mapping);
    }

    public static ISet<T> UnmodifiableSet<T>(ISet<T> hashSet)
    {
        return new FrozenViewSet<T>(hashSet);
    }

    public static FrozenViewList<T> UnmodifiableList<T>(IList<T> fields)
    {
        return new FrozenViewList<T>(fields);
    }

    public static ICollection<T>? UnmodifiableCollection<T>(ICollection<T> collection)
    {
        //TODO: make unmodifiable
        return collection;
    }

    public static ISet<T> SynchronizedSet<T>(HashSet<T> value)
    {
        //TODO: make syncronized
        return value;
    }

    public static ISet<T> SynchronizedSet<T>(LinkedHashSet<T> value)
    {
        //TODO: make syncronized
        return value;
    }


    public static HashSet<TK> NewSetFromMap<TK, TV>(WeakHashMap<TK, TV> weakHashMap)
    {
        return weakHashMap.Keys.ToHashSet();
    }
    public static HashSet<TK> NewSetFromMap<TK, TV>(ConcurrentDictionary<TK, TV> di)
    {
        return di.Keys.ToHashSet();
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
        foreach (var reader in readers)
        {
            completeReaderSet.Add(reader);
        }
    }

    public static IEnumerator<T> EmptyIterator<T>()
    {
        return Enumerable.Empty<T>().GetEnumerator();
    }

    public static IDictionary<T1, T2> SingletonMap<T1, T2>(T1 v1, T2 v2)
    {
        return new FrozenViewMap<T1, T2>(new Dictionary<T1, T2> { { v1, v2 } });
    }

    public static IList<T> SynchronizedList<T>(List<T> subDocs)
    {
        //TODO: make syncronized
        return subDocs;
    }

    public static void Reverse<T>(IList<T> cleanupQueue)
    {
        for (int i = 0, j = cleanupQueue.Count - 1; i < j; i++, j--)
        {
            Swap(cleanupQueue, i, j);
        }
    }

    public static IComparer<T> ReverseOrder<T>()
    {
        return WrapperUtils.Create((T l, T r) => Comparer<T>.Default.Compare(r, l));
    }

    public static int BinarySearch<T>(List<T> terms, T target)
    {
        return terms.BinarySearch(target);
    }

    public static IEnumerable<T> NCopies<T>(int numLevels, T value)
    {
        return Enumerable.Repeat(value, numLevels);
    }
}