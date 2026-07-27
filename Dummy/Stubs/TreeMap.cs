
namespace J2N;
public class TreeMap<T1, T2> : SortedDictionary<T1, T2>
{
    static Comparer<T1> comparer = Comparer<T1>.Default;
    public TreeMap()
    {
    }
    public TreeMap(Dictionary<T1, T2> fieldAndWeights)
    {
        throw new NotImplementedException();
    }

    public KeyValuePair<T1, T2>? LowerEntry(T1 v)
    {
        var item =  this.Where(kv => comparer.Compare(kv.Key, v) < 0).TakeLast(1).ToList();
        if(item.Count == 0)
        {
            return null;
        }
        return item[0];
    }

    public T2 ComputeIfAbsent(T1 key, Func<T1, T2> cb)
    {
        if(TryGetValue(key, out var val))
        {
            return val;
        }
        val = cb(key);
        Add(key, val);
        return val;
    }
}