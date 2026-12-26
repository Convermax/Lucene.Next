using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// <para>
/// Manages near-real-time reopen of both an IndexSearcher and a TaxonomyReader.
/// </para>
/// <para>
/// <b>NOTE</b>: If you call <see cref="DirectoryTaxonomyWriter.ReplaceTaxonomy"/> then you must open a
/// new <c>SearcherTaxonomyManager</c> afterwards.
/// </para>
/// </summary>
public class SearcherTaxonomyManager : ReferenceManager<SearcherTaxonomyManager.SearcherAndTaxonomy>
{
    /// <summary>
    /// Holds a matched pair of <see cref="IndexSearcher"/> and <see cref="TaxonomyReader"/>
    /// </summary>
    /// <param name="Searcher">Point-in-time <see cref="IndexSearcher"/>.</param>
    /// <param name="TaxonomyReader">Matching point-in-time <see cref="DirectoryTaxonomyReader"/>.</param>
    public record SearcherAndTaxonomy(IndexSearcher Searcher, DirectoryTaxonomyReader TaxonomyReader)
    {
    }

    private readonly SearcherFactory searcherFactory;
    private readonly long taxoEpoch;
    private readonly DirectoryTaxonomyWriter taxoWriter;
    private IRefreshCommitSupplier refreshCommitSupplier = new AnonymousRefreshCommitSupplier();

    private sealed class AnonymousRefreshCommitSupplier() : IRefreshCommitSupplier
    {
    }

    /// <summary>
    /// Creates near-real-time searcher and taxonomy reader from the corresponding writers.
    /// </summary>
    public SearcherTaxonomyManager(IndexWriter writer, SearcherFactory searcherFactory, DirectoryTaxonomyWriter taxoWriter) : this(writer, true, searcherFactory, taxoWriter)
    {
    }

    /// <summary>
    /// Expert: creates near-real-time searcher and taxonomy reader from the corresponding writers,
    /// controlling whether deletes should be applied.
    /// </summary>
    public SearcherTaxonomyManager(IndexWriter writer, bool applyAllDeletes, SearcherFactory searcherFactory, DirectoryTaxonomyWriter taxoWriter) : this(writer, applyAllDeletes, searcherFactory, taxoWriter, null)
    {
    }

    /// <summary>
    /// Expert: creates near-real-time searcher and taxonomy reader from the corresponding writers,
    /// controlling whether deletes should be applied.
    /// </summary>
    public SearcherTaxonomyManager(IndexWriter writer, bool applyAllDeletes, SearcherFactory searcherFactory, DirectoryTaxonomyWriter taxoWriter, IRefreshCommitSupplier refreshCommitSupplier)
    {
        if (searcherFactory == null)
        {
            searcherFactory = new SearcherFactory();
        }

        this.searcherFactory = searcherFactory;
        this.taxoWriter = taxoWriter;
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);
        current = new SearcherAndTaxonomy(SearcherManager.GetSearcher(searcherFactory, DirectoryReader.Open(writer, applyAllDeletes, false), null), taxoReader);
        this.taxoEpoch = taxoWriter.TaxonomyEpoch;
        if (refreshCommitSupplier != null)
        {
            this.refreshCommitSupplier = refreshCommitSupplier;
        }
    }

    /// <summary>
    /// <para>
    /// Creates search and taxonomy readers over the corresponding directories.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> you should only use this constructor if you commit and call <see cref="ReferenceManager{G}.MaybeRefresh()"/> in the same thread. Otherwise it could lead to an unsync'd <see cref="IndexSearcher"/> and <see cref="TaxonomyReader"/> pair.
    /// </para>
    /// </summary>
    public SearcherTaxonomyManager(Directory indexDir, Directory taxoDir, SearcherFactory searcherFactory)
    {
        if (searcherFactory == null)
        {
            searcherFactory = new SearcherFactory();
        }

        this.searcherFactory = searcherFactory;
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        current = new SearcherAndTaxonomy(SearcherManager.GetSearcher(searcherFactory, DirectoryReader.Open(indexDir), null), taxoReader);
        this.taxoWriter = null;
        taxoEpoch = -1;
    }

    /// <summary>
    /// Creates this from already opened <see cref="IndexReader"/> and <see cref="DirectoryTaxonomyReader"/>
    /// instances. Note that the incoming readers will be closed when you call <see cref="ReferenceManager{G}.Dispose()"/>.
    /// </summary>
    public SearcherTaxonomyManager(IndexReader reader, DirectoryTaxonomyReader taxoReader, SearcherFactory searcherFactory) : this(reader, taxoReader, searcherFactory, null)
    {
    }

    /// <summary>
    /// Creates this from already opened <see cref="IndexReader"/> and <see cref="DirectoryTaxonomyReader"/>
    /// instances. Note that the incoming readers will be closed when you call <see cref="ReferenceManager{G}.Dispose()"/>.
    /// </summary>
    public SearcherTaxonomyManager(IndexReader reader, DirectoryTaxonomyReader taxoReader, SearcherFactory searcherFactory, IRefreshCommitSupplier refreshCommitSupplier)
    {
        if (searcherFactory == null)
        {
            searcherFactory = new SearcherFactory();
        }

        this.searcherFactory = searcherFactory;
        current = new SearcherAndTaxonomy(SearcherManager.GetSearcher(searcherFactory, reader, null), taxoReader);
        this.taxoWriter = null;
        taxoEpoch = -1;
        if (refreshCommitSupplier != null)
        {
            this.refreshCommitSupplier = refreshCommitSupplier;
        }
    }

    protected override void DecRef(SearcherAndTaxonomy @ref)
    {
        @ref.Searcher.IndexReader.DecRef();

        // This decRef can fail, and then in theory we should
        // tryIncRef the searcher to put back the ref count
        // ... but 1) the below decRef should only fail because
        // it decRef'd to 0 and closed and hit some IOException
        // during close, in which case 2) very likely the
        // searcher was also just closed by the above decRef and
        // a tryIncRef would fail:
        @ref.TaxonomyReader.DecRef();
    }

    protected override bool TryIncRef(SearcherAndTaxonomy @ref)
    {
        if (@ref.Searcher.IndexReader.TryIncRef())
        {
            if (@ref.TaxonomyReader.TryIncRef())
            {
                return true;
            }
            else
            {
                @ref.Searcher.IndexReader.DecRef();
            }
        }

        return false;
    }

    protected override SearcherAndTaxonomy RefreshIfNeeded(SearcherAndTaxonomy @ref)
    {
        // Must re-open searcher first, otherwise we may get a
        // new reader that references ords not yet known to the
        // taxonomy reader:
        IndexReader r = @ref.Searcher.IndexReader;
        DirectoryReader dr = (DirectoryReader)r;
        IndexCommit refreshCommit = refreshCommitSupplier.GetSearcherRefreshCommit(dr);
        IndexReader newReader = DirectoryReader.OpenIfChanged(dr, refreshCommit);
        if (newReader == null)
        {
            return null;
        }
        else
        {
            DirectoryTaxonomyReader tr = null;
            // taxonomy should always be ahead of searchers. Otherwise, searchers
            // might reference ordinals that taxonomy doesn't know of.
            // To ensure this, we always refresh taxonomy on the latest commit.
            try
            {
                tr = TaxonomyReader.OpenIfChanged(@ref.TaxonomyReader);
            }
            catch (Exception)
            {
                try
                {
                    IOUtils.Dispose(newReader);
                }
                catch (Exception t2)
                {
                    t2.AddSuppressed(t2);
                }

                throw;
            }

            if (tr == null)
            {
                @ref.TaxonomyReader.IncRef();
                tr = @ref.TaxonomyReader;
            }
            else if (taxoWriter != null && taxoWriter.TaxonomyEpoch != taxoEpoch)
            {
                IOUtils.Dispose(newReader, tr);
                throw new InvalidOperationException("DirectoryTaxonomyWriter.replaceTaxonomy was called, which is not allowed when using SearcherTaxonomyManager");
            }

            return new SearcherAndTaxonomy(SearcherManager.GetSearcher(searcherFactory, newReader, r), tr);
        }
    }

    /// <summary>
    /// Return index commit generation for current searcher. pkg-private for testing
    /// </summary>
    internal virtual long GetSearcherCommitGeneration()
    {
        SearcherAndTaxonomy sat = Acquire();
        long gen = ((DirectoryReader)sat.Searcher.IndexReader).IndexCommit.Generation;
        Release(sat);
        return gen;
    }

    /// <summary>
    /// Returns <c>true</c> if no new changes have occurred since the current searcher (i.e.
    /// reader) was opened, <c>false</c> otherwise. pkg-private for testing
    /// </summary>
    /// <seealso cref="DirectoryReader.IsCurrent()"/>
    internal virtual bool IsSearcherCurrent()
    {
        SearcherAndTaxonomy sat = Acquire();
        try
        {
            IndexReader r = sat.Searcher.IndexReader;
            if (Asserts.Enabled && !(r is DirectoryReader))
                throw new InvalidOperationException("searcher's IndexReader should be a DirectoryReader, but got " + r);
            return ((DirectoryReader)r).IsCurrent();
        }
        finally
        {
            Release(sat);
        }
    }

    /// <summary>
    /// Returns <c>true</c> if no new changes have occurred since the current taxonomy reader was
    /// opened, <c>false</c> otherwise. pkg-private for testing
    /// </summary>
    /// <seealso cref="DirectoryReader.IsCurrent()"/>
    internal virtual bool IsTaxonomyCurrent
    {
        get
        {
            SearcherAndTaxonomy sat = Acquire();
            try
            {
                return sat.TaxonomyReader.InternalIndexReader.IsCurrent();
            }
            finally
            {
                Release(sat);
            }
        }
    }

    protected override int GetRefCount(SearcherAndTaxonomy reference)
    {
        return reference.Searcher.IndexReader.RefCount;
    }
}
