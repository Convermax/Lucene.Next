using System.Collections;

namespace Lucene.Support;

public class TreeSet<T1> : SortedSet<T1>, ISet<T1>, ICollection<T1>
{
    static readonly IComparer<T1> naturalOrder = Comparator.Natural<T1>();

    public TreeSet() : base(naturalOrder)
    {
    }

    public TreeSet(IComparer<T1> comparator) : base(comparator)
    {
    }

    public TreeSet(IEnumerable<T1> collection) : base(naturalOrder)
    {
        foreach (var item in collection)
        {
            base.Add(item);
        }
    }

    public TreeSet(TreeSet<T1> collection) : base(collection.Comparer)
    {
        foreach (var item in collection)
        {
            base.Add(item);
        }
    }

    public new virtual bool Add(T1 item)
    {
        return base.Add(item);
    }

    bool ISet<T1>.Add(T1 item)
    {
        return Add(item);
    }

    void ICollection<T1>.Add(T1 item)
    {
        Add(item);
    }

    public void AddAll(TreeSet<T1> collection)
    {
        foreach (var item in collection)
        {
            Add(item);
        }
    }

    public T1 Ceiling(T1 newEntry)
    {
        if (Count == 0 || Comparer.Compare(newEntry, Max!) > 0)
            return default!;
        return GetViewBetween(newEntry, Max!).Min!;
    }

    public IReadOnlySet<T1> HeadSet(T1 newEntry, bool inclusive)
    {
        return new HeadSetView(this, newEntry, inclusive);
    }

    private sealed class HeadSetView(TreeSet<T1> source, T1 bound, bool inclusive) : IReadOnlySet<T1>
    {
        private bool InRange(T1 item)
        {
            int cmp = source.Comparer.Compare(item, bound);
            return inclusive ? cmp <= 0 : cmp < 0;
        }

        public int Count
        {
            get
            {
                int count = 0;
                foreach (var item in source)
                {
                    if (!InRange(item))
                        break;
                    count++;
                }
                return count;
            }
        }

        public bool Contains(T1 item) => InRange(item) && source.Contains(item);

        public IEnumerator<T1> GetEnumerator()
        {
            foreach (var item in source)
            {
                if (!InRange(item))
                    yield break;
                yield return item;
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public bool IsProperSubsetOf(IEnumerable<T1> other) => new SortedSet<T1>(this, source.Comparer).IsProperSubsetOf(other);
        public bool IsProperSupersetOf(IEnumerable<T1> other) => new SortedSet<T1>(this, source.Comparer).IsProperSupersetOf(other);
        public bool IsSubsetOf(IEnumerable<T1> other) => new SortedSet<T1>(this, source.Comparer).IsSubsetOf(other);
        public bool IsSupersetOf(IEnumerable<T1> other) => new SortedSet<T1>(this, source.Comparer).IsSupersetOf(other);
        public bool Overlaps(IEnumerable<T1> other) => new SortedSet<T1>(this, source.Comparer).Overlaps(other);
        public bool SetEquals(IEnumerable<T1> other) => new SortedSet<T1>(this, source.Comparer).SetEquals(other);
    }

    public bool IsEmpty()
    {
        return this.Count == 0;
    }

    public T1 PollFirst()
    {
        if (Count == 0)
            return default!;
        var value = Min;
        this.Remove(value);
        return value;
    }

    public T1 PollLast()
    {
        if (Count == 0)
            return default!;
        var value = Max;
        this.Remove(value);
        return value;
    }

    public T1 Last()
    {
        if (Count == 0)
            throw new NoSuchElementException();
        return Max!;
    }

    public override bool Equals(object? obj) => obj is not null && Objects.SetEquals(this, obj);

    public override int GetHashCode() => Objects.SetHashCode(this);

    public override string ToString() => JavaText.FormatCollection(this);
}
