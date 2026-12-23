using Lucene.Index;
using Lucene.Store;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
public sealed class SearcherManager : ReferenceManager<IndexSearcher>
{
    private readonly SearcherFactory searcherFactory;
    private RefreshCommitSupplier refreshCommitSupplier = new AnonymousRefreshCommitSupplier();

    class AnonymousRefreshCommitSupplier: RefreshCommitSupplier { 
    
    }
    /// <summary>
    /// Creates and returns a new SearcherManager from the given {@link IndexWriter}.
    /// </summary>
    /// <param name = "writer">the IndexWriter to open the IndexReader from.</param>
    /// <param name = "searcherFactory">An optional {@link SearcherFactory}. Pass <code>null</code> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public SearcherManager(Lucene.Index.IndexWriter writer, SearcherFactory searcherFactory) : this(writer, true, false, searcherFactory)
    {
    }

    /// <summary>
    /// Expert: creates and returns a new SearcherManager from the given {@link IndexWriter},
    /// controlling whether past deletions should be applied.
    /// </summary>
    /// <param name = "writer">the IndexWriter to open the IndexReader from.</param>
    /// <param name = "applyAllDeletes">If <code>true</code>, all buffered deletes will be applied (made
    ///     visible) in the {@link IndexSearcher} / {@link DirectoryReader}. If <code>false</code>, the
    ///     deletes may or may not be applied, but remain buffered (in IndexWriter) so that they will
    ///     be applied in the future. Applying deletes can be costly, so if your app can tolerate
    ///     deleted documents being returned you might gain some performance by passing <code>false
    ///     </code>. See {@link DirectoryReader#openIfChanged(DirectoryReader, IndexWriter, boolean)}.</param>
    /// <param name = "writeAllDeletes">If <code>true</code>, new deletes will be forcefully written to index
    ///     files.</param>
    /// <param name = "searcherFactory">An optional {@link SearcherFactory}. Pass <code>null</code> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public SearcherManager(Lucene.Index.IndexWriter writer, bool applyAllDeletes, bool writeAllDeletes, SearcherFactory searcherFactory) : this(writer, applyAllDeletes, writeAllDeletes, searcherFactory, null)
    {
    }

    /// <summary>
    /// Expert: creates and returns a new SearcherManager from the given {@link IndexWriter},
    /// controlling whether past deletions should be applied.
    /// </summary>
    /// <param name = "writer">the IndexWriter to open the IndexReader from.</param>
    /// <param name = "applyAllDeletes">If <code>true</code>, all buffered deletes will be applied (made
    ///     visible) in the {@link IndexSearcher} / {@link DirectoryReader}. If <code>false</code>, the
    ///     deletes may or may not be applied, but remain buffered (in IndexWriter) so that they will
    ///     be applied in the future. Applying deletes can be costly, so if your app can tolerate
    ///     deleted documents being returned you might gain some performance by passing <code>false
    ///     </code>. See {@link DirectoryReader#openIfChanged(DirectoryReader, IndexWriter, boolean)}.</param>
    /// <param name = "writeAllDeletes">If <code>true</code>, new deletes will be forcefully written to index
    ///     files.</param>
    /// <param name = "searcherFactory">An optional {@link SearcherFactory}. Pass <code>null</code> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <param name = "refreshCommitSupplier">supplier for providing the commit to refresh on</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public SearcherManager(Lucene.Index.IndexWriter writer, bool applyAllDeletes, bool writeAllDeletes, SearcherFactory searcherFactory, RefreshCommitSupplier refreshCommitSupplier)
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
    /// Creates and returns a new SearcherManager from the given {@link Directory}.
    /// </summary>
    /// <param name = "dir">the directory to open the DirectoryReader on.</param>
    /// <param name = "searcherFactory">An optional {@link SearcherFactory}. Pass <code>null</code> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public SearcherManager(Lucene.Store.Directory dir, SearcherFactory searcherFactory)
    {
        if (searcherFactory == null)
        {
            searcherFactory = new SearcherFactory();
        }

        this.searcherFactory = searcherFactory;
        current = GetSearcher(searcherFactory, DirectoryReader.Open(dir), null);
    }

    /// <summary>
    /// Creates and returns a new SearcherManager from an existing {@link DirectoryReader}. Note that
    /// this steals the incoming reference.
    /// </summary>
    /// <param name = "reader">the DirectoryReader.</param>
    /// <param name = "searcherFactory">An optional {@link SearcherFactory}. Pass <code>null</code> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public SearcherManager(Lucene.Index.DirectoryReader reader, SearcherFactory searcherFactory) : this(reader, searcherFactory, null)
    {
    }

    /// <summary>
    /// Creates and returns a new SearcherManager from an existing {@link DirectoryReader}. Note that
    /// this steals the incoming reference.
    /// </summary>
    /// <param name = "reader">the DirectoryReader.</param>
    /// <param name = "searcherFactory">An optional {@link SearcherFactory}. Pass <code>null</code> if you don't
    ///     require the searcher to be warmed before going live or other custom behavior.</param>
    /// <param name = "refreshCommitSupplier">supplier for providing the commit to refresh on</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public SearcherManager(Lucene.Index.DirectoryReader reader, SearcherFactory searcherFactory, RefreshCommitSupplier refreshCommitSupplier)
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
        if (Asserts.Enabled && !(r is Lucene.Index.DirectoryReader))
            throw new InvalidOperationException("searcher's IndexReader should be a DirectoryReader, but got " + r);
        Lucene.Index.DirectoryReader dr = (Lucene.Index.DirectoryReader)(r);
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
        long gen = ((Lucene.Index.DirectoryReader)(s.GetIndexReader())).GetIndexCommit().GetGeneration();
        Release(s);
        return gen;
    }

    /// <summary>
    /// Returns <code>true</code> if no changes have occurred since this searcher ie. reader was
    /// opened, otherwise <code>false</code>. pkg-private for testing
    /// </summary>
    /// <remarks>@seeDirectoryReader#isCurrent()</remarks>
    internal bool IsSearcherCurrent()
    {
        IndexSearcher searcher = Acquire();
        try
        {
            IndexReader r = searcher.GetIndexReader();
            if (Asserts.Enabled && !(r is Lucene.Index.DirectoryReader))
                throw new InvalidOperationException("searcher's IndexReader should be a DirectoryReader, but got " + r);
            return ((Lucene.Index.DirectoryReader)(r)).IsCurrent();
        }
        finally
        {
            Release(searcher);
        }
    }

    /// <summary>
    /// Expert: creates a searcher from the provided {@link IndexReader} using the provided {@link
    /// SearcherFactory}. NOTE: this decRefs incoming reader on throwing an exception.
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
        catch (Exception t)
        {
            reader.DecRef();
            throw;
        }

        return searcher;
    }
}