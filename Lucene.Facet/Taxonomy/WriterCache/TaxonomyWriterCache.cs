using Lucene.Facet.Taxonomy.Directories;

namespace Lucene.Facet.Taxonomy.WriterCache;

/// <summary>
/// <para>
/// TaxonomyWriterCache is a relatively simple interface for a cache of category-&gt;ordinal
/// mappings, used in TaxonomyWriter implementations (such as <see cref="DirectoryTaxonomyWriter"/>).
/// </para>
/// <para>
/// It basically has put() methods for adding a mapping, and get() for looking a mapping up the
/// cache. The cache does <b>not</b> guarantee to hold everything that has been put into it, and
/// might in fact selectively delete some of the mappings (e.g., the ones least recently used). This
/// means that if get() returns a negative response, it does not necessarily mean that the category
/// doesn't exist - just that it is not in the cache. The caller can only infer that the category
/// doesn't exist if it knows the cache to be complete (because all the categories were loaded into
/// the cache, and since then no put() returned true).
/// </para>
/// <para>
/// However, if it does so, it should clear out large parts of the cache at once, because the user
/// will typically need to work hard to recover from every cache cleanup (see <see cref="Put(FacetLabel, int)"/>'s return value).
/// </para>
/// <para>
/// <b>NOTE:</b> the cache may be accessed concurrently by multiple threads, therefore cache
/// implementations should take this into consideration.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface ITaxonomyWriterCache
{
    /// <summary>
    /// Let go of whatever resources the cache is holding. After a close(), this object can no longer
    /// be used.
    /// </summary>
    void Dispose();

    /// <summary>
    /// <para>
    /// Lookup a category in the cache, returning its ordinal, or a negative number if the category is
    /// not in the cache.
    /// </para>
    /// <para>
    /// It is up to the caller to remember what a negative response means: If the caller knows the
    /// cache is <i>complete</i> (it was initially fed with all the categories, and since then put()
    /// never returned true) it means the category does not exist. Otherwise, the category might still
    /// exist, but just be missing from the cache.
    /// </para>
    /// </summary>
    int Get(FacetLabel categoryPath);

    /// <summary>
    /// <para>
    /// Add a category to the cache, with the given ordinal as the value.
    /// </para>
    /// <para>
    /// If the implementation keeps only a partial cache (e.g., an LRU cache) and finds that its
    /// cache is full, it should clear up part of the cache and return <c>true</c>. Otherwise, it
    /// should return <c>false</c>.
    /// </para>
    /// <para>
    /// The reason why the caller needs to know if part of the cache was cleared is that in that
    /// case it will have to commit its on-disk index (so that all the latest category additions can be
    /// searched on disk, if we can't rely on the cache to contain them).
    /// </para>
    /// <para>
    /// Ordinals should be non-negative. Currently there is no defined way to specify that a cache
    /// should remember a category does NOT exist. It doesn't really matter, because normally the next
    /// thing we do after finding that a category does not exist is to add it.
    /// </para>
    /// </summary>
    bool Put(FacetLabel categoryPath, int ordinal);

    /// <summary>
    /// Returns true if the cache is full, such that the next <see cref="Put"/> will evict entries from it,
    /// false otherwise.
    /// </summary>
    bool IsFull { get; }

    /// <summary>
    /// Clears the content of the cache. Unlike <see cref="Dispose()"/>, the caller can assume that the cache
    /// is still operable after this method returns.
    /// </summary>
    void Clear();

    /// <summary>
    /// How many labels are currently stored in the cache.
    /// </summary>
    int Count { get; }
}
