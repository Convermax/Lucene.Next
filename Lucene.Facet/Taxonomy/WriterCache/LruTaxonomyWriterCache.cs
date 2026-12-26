namespace Lucene.Facet.Taxonomy.WriterCache;

/// <summary>
/// LRU <see cref="ITaxonomyWriterCache"/> - good choice for huge taxonomies.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class LruTaxonomyWriterCache : ITaxonomyWriterCache
{
    /// <summary>
    /// Determines cache type. For guaranteed correctness - not relying on no-collisions in the hash
    /// function, LRU_STRING should be used.
    /// </summary>
    public enum LRUType
    {
        /// <summary>
        /// Use only the label's 64 bit longHashCode as the hash key. Do not check equals, unlike most
        /// hash maps. Note that while these hashes are very likely to be unique, the chance of a
        /// collision is still greater than zero. If such an unlikely event occurs, your document will
        /// get an incorrect facet.
        /// </summary>
        LruHashed, /** Use the label as the hash key; this is always correct but will usually use more RAM. */ LruString
    }

    private NameIntCacheLRU cache;

    /// <summary>
    /// Creates this with <see cref="LRUType.LruString"/> method.
    /// </summary>
    public LruTaxonomyWriterCache(int cacheSize) : this(cacheSize, LRUType.LruString)
    {
        // TODO (Facet): choose between NameHashIntCacheLRU and NameIntCacheLRU.
        // For guaranteed correctness - not relying on no-collisions in the hash
        // function, NameIntCacheLRU should be used:
        // On the other hand, NameHashIntCacheLRU takes less RAM but if there
        // are collisions two different paths would be mapped to the same
        // ordinal...
    }

    /// <summary>
    /// Creates this with the specified method.
    /// </summary>
    public LruTaxonomyWriterCache(int cacheSize, LRUType lruType)
    {
        // TODO (Facet): choose between NameHashIntCacheLRU and NameIntCacheLRU.
        // For guaranteed correctness - not relying on no-collisions in the hash
        // function, NameIntCacheLRU should be used:
        // On the other hand, NameHashIntCacheLRU takes less RAM but if there
        // are collisions two different paths would be mapped to the same
        // ordinal...
        if (lruType == LRUType.LruHashed)
        {
            this.cache = new NameHashIntCacheLRU(cacheSize);
        }
        else
        {
            this.cache = new NameIntCacheLRU(cacheSize);
        }
    }

    public virtual bool IsFull
    {
        get
        {
            lock (this)
            {
                return cache.Size == cache.MaxSize;
            }
        }
    }

    public virtual void Clear()
    {
        lock (this)
        {
            cache.Clear();
        }
    }

    public virtual void Dispose()
    {
        lock (this)
        {
            cache.Clear();
            cache = null;
        }
    }

    public virtual int Count => cache.Size;

    public virtual int Get(FacetLabel categoryPath)
    {
        lock (this)
        {
            int? res = cache.Get(categoryPath);
            if (res == null)
            {
                return -1;
            }

            return res.IntValue();
        }
    }

    public virtual bool Put(FacetLabel categoryPath, int ordinal)
    {
        lock (this)
        {
            bool ret = cache.Put(categoryPath, ordinal);
            // If the cache is full, we need to clear one or more old entries
            // from the cache. However, if we delete from the cache a recent
            // addition that isn't yet in our reader, for this entry to be
            // visible to us we need to make sure that the changes have been
            // committed and we reopen the reader. Because this is a slow
            // operation, we don't delete entries one-by-one but rather in bulk
            // (put() removes the 1/3rd oldest entries).
            if (ret)
            {
                cache.MakeRoomLRU();
            }

            return ret;
        }
    }
}
