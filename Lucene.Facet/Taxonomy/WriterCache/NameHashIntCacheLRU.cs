namespace Lucene.Facet.Taxonomy.WriterCache;

/// <summary>
/// An LRU cache of mapping from name to int. Used to cache Ordinals of category paths. It uses as
/// key, hash of the path instead of the path. This way the cache takes less RAM, but correctness
/// depends on assuming no collisions.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class NameHashIntCacheLRU : NameIntCacheLRU
{
    internal NameHashIntCacheLRU(int maxCacheSize) : base(maxCacheSize)
    {
    }

    internal override object Key(FacetLabel name)
    {
        return name.LongHashCode();
    }

    internal override object Key(FacetLabel name, int prefixLen)
    {
        return name.Subpath(prefixLen).LongHashCode();
    }
}
