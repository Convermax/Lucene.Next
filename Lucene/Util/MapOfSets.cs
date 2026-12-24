namespace Lucene.Util;

/// <summary>
/// Helper class for keeping Lists of Objects associated with keys. <b>WARNING: THIS CLASS IS NOT
/// THREAD SAFE</b>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class MapOfSets<K, V>
{
    private readonly Dictionary<K, HashSet<V>> theMap;
    /// <summary>
    /// </summary>
    /// <param name = "m">the backing store for this object</param>
    public MapOfSets(Dictionary<K, HashSet<V>> m)
    {
        theMap = m;
    }

    /// <summary>
    /// </summary>
    /// <returns>direct access to the map backing this object.</returns>
    public virtual Dictionary<K, HashSet<V>> GetMap()
    {
        return theMap;
    }

    /// <summary>
    /// Adds val to the Set associated with key in the Map. If key is not already in the map, a new Set
    /// will first be created.
    /// </summary>
    /// <returns>the size of the Set associated with key once val is added to it.</returns>
    public virtual int Put(K key, V val)
    {
        HashSet<V> theSet = theMap.ComputeIfAbsent(key, (_) => new HashSet<V>(23));
        theSet.Add(val);
        return theSet.Count;
    }

    /// <summary>
    /// Adds multiple vals to the Set associated with key in the Map. If key is not already in the map,
    /// a new Set will first be created.
    /// </summary>
    /// <returns>the size of the Set associated with key once val is added to it.</returns>
    public virtual int PutAll(K key, ICollection<V> vals)
    {
        HashSet<V> theSet = theMap.ComputeIfAbsent(key, (_) => new HashSet<V>(23));
        theSet.AddAll(vals);
        return theSet.Count;
    }
}
