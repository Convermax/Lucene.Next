using J2N.IO;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ConcurrentCollections;

namespace System.Collections.Generic;
public class Collections
{
    public static void Swap<T>(ICollection<T> list, int i, int j)
    {
        throw new NotImplementedException();
    }

    public static List<T> EmptyList<T>()
    {
        throw new NotImplementedException();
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

    public static void Shuffle<T>(IList<T> values, Random random)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }

    public static List<T> UnmodifiableList<T>(IList<T> fields)
    {
        throw new NotImplementedException();
    }

    public static ICollection<T>? UnmodifiableCollection<T>(ICollection<T> collection)
    {
        throw new NotImplementedException();
    }

    public static ConcurrentHashSet<T> SynchronizedSet<T>(HashSet<T> value)
    {
        return new ConcurrentHashSet<T>();
    }

    public static ISet<T> SynchronizedSet<T>(LinkedHashSet<T> value)
    {
        throw new NotImplementedException();
    }


    public static HashSet<TK> NewSetFromMap<TK, TV>(WeakHashMap<TK, TV> weakHashMap)
    {
        throw new NotImplementedException();
    }
    public static HashSet<TK> NewSetFromMap<TK, TV>(IdentityHashMap<TK, TV> weakHashMap)
    {
        throw new NotImplementedException();
    }

    public static void AddAll<T>(ISet<T> completeReaderSet, T[] readers)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }

    public static int BinarySearch<T>(IList<T> terms, T target)
    {
        throw new NotImplementedException();
    }
}