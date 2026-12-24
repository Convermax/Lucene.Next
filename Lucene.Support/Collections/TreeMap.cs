namespace Lucene.Support;

public class TreeMap<T1, T2> : SortedDictionary<T1, T2>
{
    // Java orders strings by UTF-16 code unit; .NET's default string comparer is culture-sensitive.
    static readonly IComparer<T1> naturalOrder = typeof(T1) == typeof(string) ? (IComparer<T1>)StringComparer.Ordinal : Comparer<T1>.Default;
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
        var item = this.Where(kv => Comparer.Compare(kv.Key, v) < 0).TakeLast(1).ToList();
        if (item.Count == 0)
        {
            return null;
        }
        return item[0];
    }

    public T2 ComputeIfAbsent(T1 key, Func<T1, T2> cb)
    {
        if (TryGetValue(key, out var val))
        {
            return val;
        }
        val = cb(key);
        Add(key, val);
        return val;
    }
}
