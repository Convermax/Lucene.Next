namespace Lucene.Support;

public class TreeMap<T1, T2> : SortedDictionary<T1, T2>
{
    static readonly IComparer<T1> naturalOrder = Comparator.Natural<T1>();

    public TreeMap(IComparer<T1> comparer) : base(comparer)
    {
    }

    public TreeMap() : base(naturalOrder)
    {
    }

    public TreeMap(Dictionary<T1, T2> fieldAndWeights) : base(fieldAndWeights, naturalOrder)
    {
    }

    public KeyValuePair<T1, T2>? LowerEntry(T1 v)
    {
        KeyValuePair<T1, T2>? prev = null;
        foreach (var kv in this)
        {
            if (Comparer.Compare(kv.Key, v) >= 0)
                break;
            prev = kv;
        }
        return prev;
    }

    public T2 ComputeIfAbsent(T1 key, Func<T1, T2> cb)
    {
        if (TryGetValue(key, out var val) && val is not null)
            return val;
        val = cb(key);
        if (val is not null)
            this[key] = val;
        return val;
    }

    public override bool Equals(object? obj) => obj is not null && Objects.MapEquals(this, obj);

    public override int GetHashCode() => Objects.MapHashCode(this);

    public override string ToString() => JavaText.FormatCollection(this);
}
