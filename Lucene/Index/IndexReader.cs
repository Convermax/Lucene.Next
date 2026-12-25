using System.Runtime.CompilerServices;

namespace Lucene.Index;

/// <summary>
/// <para>
/// IndexReader is an abstract class, providing an interface for accessing a point-in-time view of an
/// index. Any changes made to the index via <see cref="IndexWriter"/> will not be visible until a new
/// <c>IndexReader</c> is opened. It's best to use <see cref="DirectoryReader.Open(IndexWriter)"/> to
/// obtain an <c>IndexReader</c>, if your <see cref="IndexWriter"/> is in-process. When you need to
/// re-open to see changes to the index, it's best to use <see cref="DirectoryReader.OpenIfChanged(DirectoryReader)"/> since the new reader will share resources with
/// the previous one when possible. Search of an index is done entirely through this abstract
/// interface, so that any subclass which implements it is searchable.
/// </para>
/// <para>
/// There are two different types of IndexReaders:
/// </para>
/// <list type="bullet">
/// <item><description><see cref="LeafReader"/>: These indexes do not consist of several sub-readers, they are atomic.
///       They support retrieval of stored fields, doc values, terms, and postings.</description></item>
/// <item><description><see cref="CompositeReader"/>: Instances (like <see cref="DirectoryReader"/>) of this reader can only
///       be used to get stored fields from the underlying LeafReaders, but it is not possible to
///       directly retrieve postings. To do that, get the sub-readers via <see cref="CompositeReader.GetSequentialSubReaders"/>.</description></item>
/// </list>
/// <para>
/// IndexReader instances for indexes on disk are usually constructed with a call to one of the
/// static <c>DirectoryReader.open()</c> methods, e.g. <see cref="DirectoryReader.Open(Directory)"/>. <see cref="DirectoryReader"/> implements the
/// <see cref="CompositeReader"/> interface, it is not possible to directly get postings.
/// </para>
/// <para>
/// For efficiency, in this API documents are often referred to via <i>document numbers</i>,
/// non-negative integers which each name a unique document in the index. These document numbers are
/// ephemeral -- they may change as documents are added to and deleted from an index. Clients should
/// thus not rely on a given document having the same number between sessions.
/// </para>
/// <para>
/// <b>NOTE</b>: <see cref="IndexReader"/> instances are completely thread safe, meaning multiple
/// threads can call any of its methods, concurrently. If your application requires external
/// synchronization, you should <b>not</b> synchronize on the <c>IndexReader</c> instance; use
/// your own (non-Lucene) objects instead.
/// </para>
/// </summary>
public abstract class IndexReader : IDisposable
{
    private bool closed = false;
    private bool closedByChild = false;
    private readonly AtomicInt32 refCount = new AtomicInt32(1);
    internal IndexReader()
    {
    }

    /// <summary>
    /// <para>
    /// A utility class that gives hooks in order to help build a cache based on the data that is
    /// contained in this index.
    /// </para>
    /// <para>
    /// Example: cache the number of documents that match a query per reader.
    /// </para>
    /// <code>
    /// public class QueryCountCache {
    ///
    ///   private final Query query;
    ///   private final Map&lt;IndexReader.CacheKey, Integer&gt; counts = new ConcurrentHashMap&lt; &gt;();
    ///
    ///   // Create a cache of query counts for the given query
    ///   public QueryCountCache(Query query) {
    ///     this.query = query;
    ///   }
    ///
    ///   // Count the number of matches of the query on the given IndexSearcher
    ///   public int count(IndexSearcher searcher) throws IOException {
    ///     IndexReader.CacheHelper cacheHelper = searcher.getIndexReader().getReaderCacheHelper();
    ///     if (cacheHelper == null) {
    ///       // reader doesn't support caching
    ///       return searcher.count(query);
    ///     } else {
    ///       // make sure the cache entry is cleared when the reader is closed
    ///       cacheHelper.addClosedListener(counts::remove);
    ///       return counts.computeIfAbsent(cacheHelper.getKey(), cacheKey -&gt; {
    ///         try {
    ///           return searcher.count(query);
    ///         } catch (IOException e) {
    ///           throw new UncheckedIOException(e);
    ///         }
    ///       });
    ///     }
    ///   }
    ///
    /// }
    /// </code>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public interface ICacheHelper
    {
        /// <summary>
        /// Get a key that the resource can be cached on. The given entry can be compared using identity,
        /// ie. <c>object.Equals</c> is implemented as <c>==</c> and <c>object.GetHashCode</c> is
        /// implemented as <c>System.IdentityHashCode</c>.
        /// </summary>
        IndexReader.CacheKey GetKey();
        /// <summary>
        /// Add a <see cref="Lucene.Index.IndexReader.ClosedListener"/> which will be called when the resource guarded by <c>GetKey()</c> is closed.
        /// </summary>
        void AddClosedListener(IndexReader.ClosedListener listener);
    }

    /// <summary>
    /// A cache key identifying a resource that is being cached on.
    /// </summary>
    public sealed class CacheKey
    {
        // only instantiable by core impls
        /// <summary>
        /// Default constructor.
        /// </summary>
        public CacheKey()
        {
        }
    }

    /// <summary>
    /// A listener that is called when a resource gets closed.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <summary>
    /// Invoked when the resource (segment core, or index reader) that is being cached on is closed.
    /// </summary>
    public delegate void ClosedListener(IndexReader.CacheKey key);

    /// <summary>
    /// For test framework use only.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    protected virtual void NotifyReaderClosedListeners()
    {
    }

    /// <summary>
    /// Expert: returns the current refCount for this reader
    /// </summary>
    public int GetRefCount()
    {
        // NOTE: don't ensureOpen, so that callers can see
        // refCount is 0 (reader is closed)
        return refCount.Get();
    }

    /// <summary>
    /// Expert: increments the refCount of this IndexReader instance. RefCounts are used to determine
    /// when a reader can be closed safely, i.e. as soon as there are no more references. Be sure to
    /// always call a corresponding <see cref="DecRef"/>, in a finally clause; otherwise the reader may
    /// never be closed. Note that <see cref="Dispose"/> simply calls decRef(), which means that the
    /// IndexReader will not really be closed until <see cref="DecRef"/> has been called for all outstanding
    /// references.
    /// </summary>
    /// <seealso cref="DecRef"/>
    /// <seealso cref="TryIncRef"/>
    public void IncRef()
    {
        if (!TryIncRef())
        {
            EnsureOpen();
        }
    }

    /// <summary>
    /// <para>
    /// Expert: increments the refCount of this IndexReader instance only if the IndexReader has not
    /// been closed yet and returns <c>true</c> iff the refCount was successfully incremented,
    /// otherwise <c>false</c>. If this method returns <c>false</c> the reader is either
    /// already closed or is currently being closed. Either way this reader instance shouldn't be used
    /// by an application unless <c>true</c> is returned.
    /// </para>
    /// <para>
    /// RefCounts are used to determine when a reader can be closed safely, i.e. as soon as there
    /// are no more references. Be sure to always call a corresponding <see cref="DecRef"/>, in a finally
    /// clause; otherwise the reader may never be closed. Note that <see cref="Dispose"/> simply calls
    /// decRef(), which means that the IndexReader will not really be closed until <see cref="DecRef"/> has
    /// been called for all outstanding references.
    /// </para>
    /// </summary>
    /// <seealso cref="DecRef"/>
    /// <seealso cref="IncRef"/>
    public bool TryIncRef()
    {
        int count;
        while ((count = refCount.Get()) > 0)
        {
            if (refCount.CompareAndSet(count, count + 1))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Expert: decreases the refCount of this IndexReader instance. If the refCount drops to 0, then
    /// this reader is closed. If an exception is hit, the refCount is unchanged.
    /// </summary>
    /// <exception cref="IOException">in case an IOException occurs in doClose()</exception>
    /// <seealso cref="IncRef"/>
    public void DecRef()
    {
        // only check refcount here (don't call ensureOpen()), so we can
        // still close the reader if it was made invalid by a child:
        if (refCount.Get() <= 0)
        {
            throw new ObjectDisposedException("this IndexReader is closed");
        }

        int rc = refCount.DecrementAndGet();
        if (rc == 0)
        {
            closed = true;
            using (IDisposable _ = WrapperUtils.Create(this.NotifyReaderClosedListeners))
            {
                DoClose();
            }
        }
        else if (rc < 0)
        {
            throw new InvalidOperationException("too many decRef calls: refCount is " + rc + " after decrement");
        }
    }

    /// <summary>
    /// Throws AlreadyClosedException if this IndexReader or any of its child readers is closed,
    /// otherwise returns.
    /// </summary>
    protected internal void EnsureOpen()
    {
        if (refCount.Get() <= 0)
        {
            throw new ObjectDisposedException("this IndexReader is closed");
        }

        // the happens before rule on reading the refCount, which must be after the fake write,
        // ensures that we see the value:
        if (closedByChild)
        {
            throw new ObjectDisposedException("this IndexReader cannot be used anymore as one of its child readers was closed");
        }
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// <c>IndexReader</c> subclasses are not allowed to implement equals/hashCode, so methods are
    /// declared final.
    /// </para>
    /// </summary>
    public override bool Equals(object obj)
    {
        return (this == obj);
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// <c>IndexReader</c> subclasses are not allowed to implement equals/hashCode, so methods are
    /// declared final.
    /// </para>
    /// </summary>
    public override int GetHashCode()
    {
        return RuntimeHelpers.GetHashCode(this);
    }

    /// <summary>
    /// <para>
    /// Returns a <see cref="Lucene.Index.TermVectors"/> reader for the term vectors of this index.
    /// </para>
    /// <para>
    /// This call never returns <c>null</c>, even if no term vectors were indexed. The returned
    /// instance should only be used by a single thread.
    /// </para>
    /// <para>
    /// Example:
    /// </para>
    /// <code>
    /// TopDocs hits = searcher.search(query, 10);
    /// TermVectors termVectors = reader.termVectors();
    /// for (ScoreDoc hit : hits.scoreDocs) {
    ///   Fields vector = termVectors.get(hit.doc);
    /// }
    /// </code>
    /// </summary>
    /// <exception cref="IOException">If there is a low-level IO error</exception>
    public abstract TermVectors TermVectors();
    /// <summary>
    /// <para>
    /// Returns the number of documents in this index.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: This operation may run in O(maxDoc). Implementations that can't return this
    /// number in constant-time should cache it.
    /// </para>
    /// </summary>
    public abstract int NumDocs();
    /// <summary>
    /// Returns one greater than the largest possible document number. This may be used to, e.g.,
    /// determine how big to allocate an array which will have an element for every document number in
    /// an index.
    /// </summary>
    public abstract int MaxDoc();
    /// <summary>
    /// <para>
    /// Returns the number of deleted documents.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: This operation may run in O(maxDoc).
    /// </para>
    /// </summary>
    public int NumDeletedDocs()
    {
        return MaxDoc() - NumDocs();
    }

    /// <summary>
    /// <para>
    /// Returns a <see cref="Lucene.Index.StoredFields"/> reader for the stored fields of this index.
    /// </para>
    /// <para>
    /// This call never returns <c>null</c>, even if no stored fields were indexed. The returned
    /// instance should only be used by a single thread.
    /// </para>
    /// <para>
    /// Example:
    /// </para>
    /// <code>
    /// TopDocs hits = searcher.search(query, 10);
    /// StoredFields storedFields = reader.storedFields();
    /// for (ScoreDoc hit : hits.scoreDocs) {
    ///   Document doc = storedFields.document(hit.doc);
    /// }
    /// </code>
    /// </summary>
    /// <exception cref="IOException">If there is a low-level IO error</exception>
    public abstract StoredFields StoredFields();
    /// <summary>
    /// Returns true if any documents have been deleted. Implementers should consider overriding this
    /// method if <see cref="MaxDoc()"/> or <see cref="NumDocs()"/> are not constant-time operations.
    /// </summary>
    public virtual bool HasDeletions()
    {
        return NumDeletedDocs() > 0;
    }

    /// <summary>
    /// Closes files associated with this index. Also saves any new deletions to disk. No other methods
    /// should be called after this has been called.
    /// </summary>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    public void Dispose()
    {
        lock (this)
        {
            if (!closed)
            {
                DecRef();
                closed = true;
            }
        }
    }

    /// <summary>
    /// Implements close.
    /// </summary>
    protected internal abstract void DoClose();
    /// <summary>
    /// <para>
    /// Expert: Returns the root <see cref="IndexReaderContext"/> for this <see cref="IndexReader"/>'s sub-reader
    /// tree.
    /// </para>
    /// <para>
    /// Iff this reader is composed of sub readers, i.e. this reader being a composite reader, this
    /// method returns a <see cref="CompositeReaderContext"/> holding the reader's direct children as well as
    /// a view of the reader tree's atomic leaf contexts. All sub- <see cref="IndexReaderContext"/> instances
    /// referenced from this readers top-level context are private to this reader and are not shared
    /// with another context tree. For example, IndexSearcher uses this API to drive searching by one
    /// atomic leaf reader at a time. If this reader is not composed of child readers, this method
    /// returns an <see cref="LeafReaderContext"/>.
    /// </para>
    /// <para>
    /// Note: Any of the sub-<see cref="CompositeReaderContext"/> instances referenced from this top-level
    /// context do not support <see cref="CompositeReaderContext.Leaves()"/>. Only the top-level context
    /// maintains the convenience leaf-view for performance reasons.
    /// </para>
    /// </summary>
    public abstract IndexReaderContext GetContext();
    /// <summary>
    /// Returns the reader's leaves, or itself if this reader is atomic. This is a convenience method
    /// calling <c>this.getContext().leaves()</c>.
    /// </summary>
    /// <seealso cref="IndexReaderContext.Leaves()"/>
    public IList<LeafReaderContext> Leaves()
    {
        return GetContext().Leaves();
    }

    /// <summary>
    /// <para>
    /// Optional method: Return a <see cref="ICacheHelper"/> that can be used to cache based on the content of
    /// this reader. Two readers that have different data or different sets of deleted documents will
    /// be considered different.
    /// </para>
    /// <para>
    /// A return value of <c>null</c> indicates that this reader is not suited for caching, which
    /// is typically the case for short-lived wrappers that alter the content of the wrapped reader.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract ICacheHelper GetReaderCacheHelper();
    /// <summary>
    /// Returns the number of documents containing the <c>term</c>. This method returns 0 if the
    /// term or field does not exists. This method does not take into account deleted documents that
    /// have not yet been merged away.
    /// </summary>
    /// <seealso cref="TermsEnum.DocFreq()"/>
    public abstract int DocFreq(Term term);
    /// <summary>
    /// Returns the total number of occurrences of <c>term</c> across all documents (the sum of the
    /// freq() for each doc that has this term). Note that, like other term measures, this measure does
    /// not take deleted documents into account.
    /// </summary>
    public abstract long TotalTermFreq(Term term);
    /// <summary>
    /// Returns the sum of <see cref="TermsEnum.DocFreq()"/> for all terms in this field. Note that, just
    /// like other term measures, this measure does not take deleted documents into account.
    /// </summary>
    /// <seealso cref="Terms.GetSumDocFreq()"/>
    public abstract long GetSumDocFreq(string field);
    /// <summary>
    /// Returns the number of documents that have at least one term for this field. Note that, just
    /// like other term measures, this measure does not take deleted documents into account.
    /// </summary>
    /// <seealso cref="Terms.GetDocCount()"/>
    public abstract int GetDocCount(string field);
    /// <summary>
    /// Returns the sum of <see cref="TermsEnum.TotalTermFreq"/> for all terms in this field. Note that, just
    /// like other term measures, this measure does not take deleted documents into account.
    /// </summary>
    /// <seealso cref="Terms.GetSumTotalTermFreq()"/>
    public abstract long GetSumTotalTermFreq(string field);
}
