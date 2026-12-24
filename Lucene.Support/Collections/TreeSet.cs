namespace Lucene.Support;

public class TreeSet<T1> : SortedSet<T1>, ISet<T1>, ICollection<T1>
{
    // Java orders strings by UTF-16 code unit; .NET's default string comparer is culture-sensitive.
    static readonly IComparer<T1> naturalOrder = typeof(T1) == typeof(string) ? (IComparer<T1>)StringComparer.Ordinal : Comparer<T1>.Default;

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
        var res = this.SkipWhile(v => this.Comparer.Compare(v, newEntry) < 0).FirstOrDefault();
        return res;
    }

    public IReadOnlySet<T1> HeadSet(T1 newEntry, bool inclusive)
    {
        var res = new SortedSet<T1>(this.TakeWhile(v =>
        {
            var result = this.Comparer.Compare(v, newEntry);
            if (inclusive)
            {
                return result <= 0;
            }
            else
            {
                return result < 0;
            }
        }), this.Comparer);
        return res;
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
            throw new InvalidOperationException("set is empty");
        return Max!;
    }
}
