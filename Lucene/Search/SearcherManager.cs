using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Utility class to safely share <see cref="IndexSearcher"/> instances across multiple threads, while
/// periodically reopening. This class ensures each searcher is closed only once all threads have
/// finished using it.
/// </para>
/// <para>
/// Use <c>Acquire</c> to obtain the current searcher, and <c>Release</c> to release it, like
/// this:
/// </para>
/// <code>
/// IndexSearcher s = manager.acquire();
/// try {
///   // Do searching, doc retrieval, etc. with s
/// } finally {
///   manager.release(s);
/// }
/// // Do not use s after this!
/// s = null;
/// </code>
/// <para>
/// In addition you should periodically call <c>MaybeRefresh</c>. While it's possible to call
/// this just before running each query, this is discouraged since it penalizes the unlucky queries
/// that need to refresh. It's better to use a separate background thread, that periodically calls
/// <c>MaybeRefresh</c>. Finally, be sure to call <c>Dispose</c> once you are done.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="SearcherFactory"/>
public sealed class SearcherManager : ReferenceManager<IndexSearcher>
{
    private readonly SearcherFactory searcherFactory;
    private IRefreshCommitSupplier refreshCommitSupplier = new AnonymousRefreshCommitSupplier();

    class AnonymousRefreshCommitSupplier : IRefreshCommitSupplier
    {
    }

    /// <summary>
    /// Creates and returns a new SearcherManager from the given <see cref="IndexWriter"/>.
    /// </summary>
    /// <param name="writer">the IndexWriter to open the IndexReader from.</param>
    /// <param name="searcherFactory">An optional <see cref="SearcherFactory"/>. Pass <c>null</c> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public SearcherManager(IndexWriter writer, SearcherFactory searcherFactory) : this(writer, true, false, searcherFactory)
    {
    }

    /// <summary>
    /// Expert: creates and returns a new SearcherManager from the given <see cref="IndexWriter"/>,
    /// controlling whether past deletions should be applied.
    /// </summary>
    /// <param name="writer">the IndexWriter to open the IndexReader from.</param>
    /// <param name="applyAllDeletes">If <c>true</c>, all buffered deletes will be applied (made
    ///     visible) in the <see cref="IndexSearcher"/> / <see cref="DirectoryReader"/>. If <c>false</c>, the
    ///     deletes may or may not be applied, but remain buffered (in IndexWriter) so that they will
    ///     be applied in the future. Applying deletes can be costly, so if your app can tolerate
    ///     deleted documents being returned you might gain some performance by passing <c>false</c>. See <c>DirectoryReader.OpenIfChanged(DirectoryReader, IndexWriter, bool)</c>.</param>
    /// <param name="writeAllDeletes">If <c>true</c>, new deletes will be forcefully written to index
    ///     files.</param>
    /// <param name="searcherFactory">An optional <see cref="SearcherFactory"/>. Pass <c>null</c> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public SearcherManager(IndexWriter writer, bool applyAllDeletes, bool writeAllDeletes, SearcherFactory searcherFactory) : this(writer, applyAllDeletes, writeAllDeletes, searcherFactory, null)
    {
    }

    /// <summary>
    /// Expert: creates and returns a new SearcherManager from the given <see cref="IndexWriter"/>,
    /// controlling whether past deletions should be applied.
    /// </summary>
    /// <param name="writer">the IndexWriter to open the IndexReader from.</param>
    /// <param name="applyAllDeletes">If <c>true</c>, all buffered deletes will be applied (made
    ///     visible) in the <see cref="IndexSearcher"/> / <see cref="DirectoryReader"/>. If <c>false</c>, the
    ///     deletes may or may not be applied, but remain buffered (in IndexWriter) so that they will
    ///     be applied in the future. Applying deletes can be costly, so if your app can tolerate
    ///     deleted documents being returned you might gain some performance by passing <c>false</c>. See <c>DirectoryReader.OpenIfChanged(DirectoryReader, IndexWriter, bool)</c>.</param>
    /// <param name="writeAllDeletes">If <c>true</c>, new deletes will be forcefully written to index
    ///     files.</param>
    /// <param name="searcherFactory">An optional <see cref="SearcherFactory"/>. Pass <c>null</c> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <param name="refreshCommitSupplier">supplier for providing the commit to refresh on</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public SearcherManager(IndexWriter writer, bool applyAllDeletes, bool writeAllDeletes, SearcherFactory searcherFactory, IRefreshCommitSupplier refreshCommitSupplier)
    {
        if (searcherFactory == null)
        {
            searcherFactory = new SearcherFactory();
        }

        this.searcherFactory = searcherFactory;
        current = GetSearcher(searcherFactory, DirectoryReader.Open(writer, applyAllDeletes, writeAllDeletes), null);
        if (refreshCommitSupplier != null)
        {
            this.refreshCommitSupplier = refreshCommitSupplier;
        }
    }

    /// <summary>
    /// Creates and returns a new SearcherManager from the given <see cref="Lucene.Store.Directory"/>.
    /// </summary>
    /// <param name="dir">the directory to open the DirectoryReader on.</param>
    /// <param name="searcherFactory">An optional <see cref="SearcherFactory"/>. Pass <c>null</c> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public SearcherManager(Directory dir, SearcherFactory searcherFactory)
    {
        if (searcherFactory == null)
        {
            searcherFactory = new SearcherFactory();
        }

        this.searcherFactory = searcherFactory;
        current = GetSearcher(searcherFactory, DirectoryReader.Open(dir), null);
    }

    /// <summary>
    /// Creates and returns a new SearcherManager from an existing <see cref="DirectoryReader"/>. Note that
    /// this steals the incoming reference.
    /// </summary>
    /// <param name="reader">the DirectoryReader.</param>
    /// <param name="searcherFactory">An optional <see cref="SearcherFactory"/>. Pass <c>null</c> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public SearcherManager(DirectoryReader reader, SearcherFactory searcherFactory) : this(reader, searcherFactory, null)
    {
    }

    /// <summary>
    /// Creates and returns a new SearcherManager from an existing <see cref="DirectoryReader"/>. Note that
    /// this steals the incoming reference.
    /// </summary>
    /// <param name="reader">the DirectoryReader.</param>
    /// <param name="searcherFactory">An optional <see cref="SearcherFactory"/>. Pass <c>null</c> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <param name="refreshCommitSupplier">supplier for providing the commit to refresh on</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public SearcherManager(DirectoryReader reader, SearcherFactory searcherFactory, IRefreshCommitSupplier refreshCommitSupplier)
    {
        if (searcherFactory == null)
        {
            searcherFactory = new SearcherFactory();
        }

        this.searcherFactory = searcherFactory;
        this.current = GetSearcher(searcherFactory, reader, null);
        if (refreshCommitSupplier != null)
        {
            this.refreshCommitSupplier = refreshCommitSupplier;
        }
    }

    protected override void DecRef(IndexSearcher reference)
    {
        reference.GetIndexReader().DecRef();
    }

    protected override IndexSearcher RefreshIfNeeded(IndexSearcher referenceToRefresh)
    {
        IndexReader r = referenceToRefresh.GetIndexReader();
        if (Asserts.Enabled && !(r is DirectoryReader))
            throw new InvalidOperationException("searcher's IndexReader should be a DirectoryReader, but got " + r);
        DirectoryReader dr = (DirectoryReader)r;
        IndexCommit refreshCommit = refreshCommitSupplier.GetSearcherRefreshCommit(dr);
        IndexReader newReader = DirectoryReader.OpenIfChanged(dr, refreshCommit);
        if (newReader == null)
        {
            return null;
        }
        else
        {
            return GetSearcher(searcherFactory, newReader, r);
        }
    }

    protected override bool TryIncRef(IndexSearcher reference)
    {
        return reference.GetIndexReader().TryIncRef();
    }

    protected override int GetRefCount(IndexSearcher reference)
    {
        return reference.GetIndexReader().GetRefCount();
    }

    /// <summary>
    /// Return index commit generation for current searcher. pkg-private for testing
    /// </summary>
    internal long GetSearcherCommitGeneration()
    {
        IndexSearcher s = Acquire();
        long gen = ((DirectoryReader)s.GetIndexReader()).GetIndexCommit().GetGeneration();
        Release(s);
        return gen;
    }

    /// <summary>
    /// Returns <c>true</c> if no changes have occurred since this searcher ie. reader was
    /// opened, otherwise <c>false</c>. pkg-private for testing
    /// </summary>
    /// <remarks>See <c>DirectoryReader.IsCurrent()</c></remarks>
    internal bool IsSearcherCurrent()
    {
        IndexSearcher searcher = Acquire();
        try
        {
            IndexReader r = searcher.GetIndexReader();
            if (Asserts.Enabled && !(r is DirectoryReader))
                throw new InvalidOperationException("searcher's IndexReader should be a DirectoryReader, but got " + r);
            return ((DirectoryReader)r).IsCurrent();
        }
        finally
        {
            Release(searcher);
        }
    }

    /// <summary>
    /// Expert: creates a searcher from the provided <see cref="IndexReader"/> using the provided <see cref="SearcherFactory"/>. NOTE: this decRefs incoming reader on throwing an exception.
    /// </summary>
    public static IndexSearcher GetSearcher(SearcherFactory searcherFactory, IndexReader reader, IndexReader previousReader)
    {
        IndexSearcher searcher;
        try
        {
            searcher = searcherFactory.NewSearcher(reader, previousReader);
            if (searcher.GetIndexReader() != reader)
            {
                throw new InvalidOperationException("SearcherFactory must wrap exactly the provided reader (got " + searcher.GetIndexReader() + " but expected " + reader + ")");
            }
        }
        catch (Exception)
        {
            reader.DecRef();
            throw;
        }

        return searcher;
    }
}
