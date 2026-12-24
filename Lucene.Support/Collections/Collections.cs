using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Lucene.Support;

public class Collections
{
    public static void Swap<T>(IList<T> list, int i, int j)
    {
        T tmp = list[i];
        list[i] = list[j];
        list[j] = tmp;
    }

    public static FrozenViewList<T> EmptyList<T>()
    {
        return EmptyListImpl<T>.Instance;
    }

    private sealed class EmptyListImpl<T> : FrozenViewList<T>
    {
        internal static readonly EmptyListImpl<T> Instance = new();
        private EmptyListImpl() : base(Array.Empty<T>()) { }
        public override void Clear() { }
        public override bool Remove(T item) => false;
    }

    public static IDictionary<TK, TV> EmptyMap<TK, TV>()
    {
        return EmptyDictionary<TK, TV>.Instance;
    }

    private sealed class EmptyDictionary<TK, TV> : IDictionary<TK, TV>, Objects.IJavaMap
    {
        internal static readonly EmptyDictionary<TK, TV> Instance = new();
        public TV this[TK key]
        {
            get => throw new KeyNotFoundException();
            set => throw new NotSupportedException();
        }

        public ICollection<TK> Keys => Array.Empty<TK>();
        public ICollection<TV> Values => Array.Empty<TV>();
        public int Count => 0;
        public bool IsReadOnly => true;
        public void Add(TK key, TV value) => throw new NotSupportedException();
        public void Add(KeyValuePair<TK, TV> item) => throw new NotSupportedException();
        public void Clear() { }
        public bool Contains(KeyValuePair<TK, TV> item) => false;
        public bool ContainsKey(TK key) => false;
        public void CopyTo(KeyValuePair<TK, TV>[] array, int arrayIndex) { }
        public IEnumerator<KeyValuePair<TK, TV>> GetEnumerator() => Enumerable.Empty<KeyValuePair<TK, TV>>().GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public bool Remove(TK key) => false;
        public bool Remove(KeyValuePair<TK, TV> item) => false;
        public bool TryGetValue(TK key, out TV value)
        {
            value = default!;
            return false;
        }

        public override bool Equals(object? obj) => obj is not null && Objects.MapEquals(this, obj);
        public override int GetHashCode() => 0;
        public override string ToString() => "{}";
        IEnumerable<(object? Key, object? Value)> Objects.IJavaMap.JavaEntries() => [];
    }

    public static ISet<TK> EmptySet<TK>()
    {
        return EmptySetImpl<TK>.Instance;
    }

    private sealed class EmptySetImpl<T> : ISet<T>, IReadOnlySet<T>
    {
        internal static readonly EmptySetImpl<T> Instance = new();
        public int Count => 0;
        public bool IsReadOnly => true;
        public bool Add(T item) => throw new NotSupportedException();
        void ICollection<T>.Add(T item) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
        public bool Contains(T item) => false;
        public void CopyTo(T[] array, int arrayIndex) { }
        public void ExceptWith(IEnumerable<T> other) => throw new NotSupportedException();
        public IEnumerator<T> GetEnumerator() => Enumerable.Empty<T>().GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public void IntersectWith(IEnumerable<T> other) => throw new NotSupportedException();
        public bool IsProperSubsetOf(IEnumerable<T> other) => other.Any();
        public bool IsProperSupersetOf(IEnumerable<T> other) => false;
        public bool IsSubsetOf(IEnumerable<T> other) => true;
        public bool IsSupersetOf(IEnumerable<T> other) => !other.Any();
        public bool Overlaps(IEnumerable<T> other) => false;
        public bool Remove(T item) => throw new NotSupportedException();
        public bool SetEquals(IEnumerable<T> other) => !other.Any();
        public void SymmetricExceptWith(IEnumerable<T> other) => throw new NotSupportedException();
        public void UnionWith(IEnumerable<T> other) => throw new NotSupportedException();
        public override bool Equals(object? obj) => obj is not null && Objects.SetEquals(this, obj);
        public override int GetHashCode() => 0;
        public override string ToString() => "[]";
    }

    public static IComparer<T> ReverseOrder<T>(IComparer<T>? order)
    {
        if (order is null)
            return ReverseOrder<T>();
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
        return new SingletonSetImpl<T>(freq);
    }

    private sealed class SingletonSetImpl<T>(T val) : ISet<T>, IReadOnlySet<T>
    {
        private bool Matches(T other) => EqualityComparer<T>.Default.Equals(val, other);
        public int Count => 1;
        public bool IsReadOnly => true;
        public bool Add(T item) => throw new NotSupportedException();
        void ICollection<T>.Add(T item) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
        public bool Contains(T item) => Matches(item);
        public void CopyTo(T[] array, int arrayIndex) => array[arrayIndex] = val;
        public void ExceptWith(IEnumerable<T> other) => throw new NotSupportedException();
        public IEnumerator<T> GetEnumerator() { yield return val; }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public void IntersectWith(IEnumerable<T> other) => throw new NotSupportedException();
        public bool IsProperSubsetOf(IEnumerable<T> other) => new HashSet<T> { val }.IsProperSubsetOf(other);
        public bool IsProperSupersetOf(IEnumerable<T> other) => new HashSet<T> { val }.IsProperSupersetOf(other);
        public bool IsSubsetOf(IEnumerable<T> other) => other.Contains(val);
        public bool IsSupersetOf(IEnumerable<T> other) => other.All(Matches);
        public bool Overlaps(IEnumerable<T> other) => other.Contains(val);
        public bool Remove(T item) => throw new NotSupportedException();
        public bool SetEquals(IEnumerable<T> other) => new HashSet<T> { val }.SetEquals(other);
        public void SymmetricExceptWith(IEnumerable<T> other) => throw new NotSupportedException();
        public void UnionWith(IEnumerable<T> other) => throw new NotSupportedException();
        public override bool Equals(object? obj) => obj is not null && Objects.SetEquals(this, obj);
        public override int GetHashCode() => Objects.SetHashCode(this);
        public override string ToString() => JavaText.FormatCollection(this);
    }

    public static void Sort<T>(IList<T> wordList)
    {
        Sort(wordList, Comparator.Natural<T>());
    }

    public static void Sort<T>(IList<T> wordList, IComparer<T>? comparer)
    {
        T[] sorted = wordList.ToArray();
        Arrays.Sort(sorted, comparer ?? Comparator.Natural<T>());
        for (var i = 0; i < sorted.Length; i++)
        {
            wordList[i] = sorted[i];
        }
    }

    public static IDictionary<TK, TV> SynchronizedMap<TK, TV>(IDictionary<TK, TV> dictionary)
    {
        return new SynchronizedDictionary<TK, TV>(dictionary);
    }

    public static List<T> SingletonList<T>(T val)
    {
        return new List<T> { val };
    }

    public static IDictionary<TK, TV> UnmodifiableMap<TK, TV>(IDictionary<TK, TV>? mapping)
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
        return new FrozenViewCollection<T>(collection);
    }

    public static ISet<T> SynchronizedSet<T>(HashSet<T> value)
    {
        return new SynchronizedSet<T>(value);
    }

    public static HashSet<TK> NewSetFromMap<TK, TV>(ConcurrentDictionary<TK, TV> di)
    {
        return di.Keys.ToHashSet();
    }

    public static HashSet<TK> NewSetFromMap<TK, TV>(IdentityHashMap<TK, TV> weakHashMap)
    {
        return new HashSet<TK>(weakHashMap.Keys, weakHashMap.Comparer);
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
        return new SingletonDictionary<T1, T2>(v1, v2);
    }

    private sealed class SingletonDictionary<TK, TV>(TK key, TV value) : IDictionary<TK, TV>, Objects.IJavaMap
    {
        private bool KeyEquals(TK other) => EqualityComparer<TK>.Default.Equals(key, other);
        public TV this[TK k]
        {
            get => KeyEquals(k) ? value : throw new KeyNotFoundException();
            set => throw new NotSupportedException();
        }

        public ICollection<TK> Keys => UnmodifiableList([key]);
        public ICollection<TV> Values => UnmodifiableList([value]);
        public int Count => 1;
        public bool IsReadOnly => true;
        public void Add(TK k, TV v) => throw new NotSupportedException();
        public void Add(KeyValuePair<TK, TV> item) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
        public bool Contains(KeyValuePair<TK, TV> item) =>
            KeyEquals(item.Key) && EqualityComparer<TV>.Default.Equals(value, item.Value);
        public bool ContainsKey(TK k) => KeyEquals(k);
        public void CopyTo(KeyValuePair<TK, TV>[] array, int arrayIndex) => array[arrayIndex] = new(key, value);
        public IEnumerator<KeyValuePair<TK, TV>> GetEnumerator() { yield return new(key, value); }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public bool Remove(TK k) => throw new NotSupportedException();
        public bool Remove(KeyValuePair<TK, TV> item) => throw new NotSupportedException();
        public bool TryGetValue(TK k, [MaybeNullWhen(false)] out TV v)
        {
            if (KeyEquals(k))
            {
                v = value;
                return true;
            }
            v = default;
            return false;
        }

        public override bool Equals(object? obj) => obj is not null && Objects.MapEquals(this, obj);
        public override int GetHashCode() => Objects.MapHashCode(this);
        public override string ToString() => JavaText.FormatCollection(this);
        IEnumerable<(object? Key, object? Value)> Objects.IJavaMap.JavaEntries()
        {
            yield return (key, value);
        }
    }

    public static IList<T> SynchronizedList<T>(List<T> subDocs)
    {
        return new SynchronizedList<T>(subDocs);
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
        var order = Comparator.Natural<T>();
        return WrapperUtils.Create((T l, T r) => order.Compare(r, l));
    }

    public static int BinarySearch<T>(List<T> terms, T target)
    {
        return terms.BinarySearch(target, Comparator.Natural<T>());
    }

    public static IEnumerable<T> NCopies<T>(int numLevels, T value)
    {
        if (numLevels < 0)
            throw new ArgumentException("List length = " + numLevels);
        return Enumerable.Repeat(value, numLevels);
    }
}
