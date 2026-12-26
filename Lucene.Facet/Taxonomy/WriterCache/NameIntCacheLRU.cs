namespace Lucene.Facet.Taxonomy.WriterCache;

/// <summary>
/// An LRU cache of mapping from name to int. Used to cache Ordinals of category paths.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
// Note: Nothing in this class is synchronized. The caller is assumed to be
// synchronized so that no two methods of this class are called concurrently.
public class NameIntCacheLRU
{
    private LRUHashMap<object, int> lruCache;
    private Dictionary<object, int> unboundedCache;
    internal long nMisses = 0; // for debug
    internal long nHits = 0; // for debug
    private int maxCacheSize;

    internal NameIntCacheLRU(int maxCacheSize)
    {
        this.maxCacheSize = maxCacheSize;
        CreateCache(maxCacheSize);
    }

    /// <summary>
    /// Maximum number of cache entries before eviction.
    /// </summary>
    public virtual int MaxSize => maxCacheSize;

    /// <summary>
    /// Number of entries currently in the cache.
    /// </summary>
    public virtual int Size => lruCache != null ? lruCache.Count : unboundedCache.Count;

    private void CreateCache(int maxSize)
    {
        if (maxSize < int.MaxValue)
        {
            // Eviction is performed in batches of 1/3 by MakeRoomLRU(), matching Java's behavior.
            lruCache = new LRUHashMap<object, int>(int.MaxValue);
        }
        else
        {
            unboundedCache = new Dictionary<object, int>(1000);
        }
    }

    internal virtual int? Get(FacetLabel name)
    {
        object key = Key(name);
        int value;
        bool found = lruCache != null ? lruCache.TryGetValue(key, out value) : unboundedCache.TryGetValue(key, out value);
        if (!found)
        {
            nMisses++;
            return null;
        }

        nHits++;
        return value;
    }

    /// <summary>
    /// Subclasses can override this to provide caching by e.g. hash of the string.
    /// </summary>
    internal virtual object Key(FacetLabel name)
    {
        return name;
    }

    internal virtual object Key(FacetLabel name, int prefixLen)
    {
        return name.Subpath(prefixLen);
    }

    /// <summary>
    /// Add a new value to cache. Return true if cache became full and some room need to be made.
    /// </summary>
    internal virtual bool Put(FacetLabel name, int? val)
    {
        PutKey(Key(name), val);
        return IsCacheFull;
    }

    internal virtual bool Put(FacetLabel name, int prefixLen, int? val)
    {
        PutKey(Key(name, prefixLen), val);
        return IsCacheFull;
    }

    private void PutKey(object key, int? val)
    {
        if (lruCache != null)
        {
            if (val.HasValue) lruCache.Put(key, val.Value);
            else lruCache.Remove(key);
        }
        else
        {
            if (val.HasValue) unboundedCache[key] = val.Value;
            else unboundedCache.Remove(key);
        }
    }

    private bool IsCacheFull => Size > maxCacheSize;

    internal virtual void Clear()
    {
        if (lruCache != null) lruCache.Clear();
        else unboundedCache.Clear();
    }

    internal virtual string Stats()
    {
        return "#miss=" + nMisses + " #hit=" + nHits;
    }

    /// <summary>
    /// <para>
    /// If cache is full remove least recently used entries from cache. Return true if anything was
    /// removed, false otherwise.
    /// </para>
    /// <para>
    /// See comment in DirectoryTaxonomyWriter.addToCache(CategoryPath, int) for an explanation why
    /// we clean 1/3rd of the cache, and not just one entry.
    /// </para>
    /// </summary>
    internal virtual bool MakeRoomLRU()
    {
        if (!IsCacheFull || lruCache == null)
        {
            return false;
        }

        int n = lruCache.Count - (int)((2L * maxCacheSize) / 3);
        if (n <= 0)
        {
            return false;
        }

        for (int i = 0; i < n; i++)
        {
            if (!lruCache.RemoveEldest())
            {
                break;
            }
        }

        return true;
    }
}
