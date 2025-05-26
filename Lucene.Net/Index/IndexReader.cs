using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Index;
public abstract class IndexReader : IDisposable
{
    private bool closed = false;
    private bool closedByChild = false;
    private readonly AtomicInt32 refCount = new AtomicInt32(1);
    internal IndexReader()
    {
    }

    /// <summary>
    /// A utility class that gives hooks in order to help build a cache based on the data that is
    /// contained in this index.
    /// 
    /// <p>Example: cache the number of documents that match a query per reader.
    /// 
    /// <pre class="prettyprint">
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
    /// </pre>
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public interface CacheHelper
    {
        /// <summary>
        /// Get a key that the resource can be cached on. The given entry can be compared using identity,
        /// ie. {@link Object#equals} is implemented as {@code ==} and {@link Object#hashCode} is
        /// implemented as {@link System#identityHashCode}.
        /// </summary>
        Org.Apache.Lucene.Index.IndexReader.CacheKey GetKey();
        /// <summary>
        /// Add a {@link ClosedListener} which will be called when the resource guarded by {@link
        /// #getKey()} is closed.
        /// </summary>
        void AddClosedListener(Org.Apache.Lucene.Index.IndexReader.ClosedListener listener);
    }

    /// <summary>
    /// A cache key identifying a resource that is being cached on.
    /// </summary>
    public sealed class CacheKey
    {
        // only instantiable by core impls
        internal CacheKey()
        {
        }
    }

    /// <summary>
    /// A listener that is called when a resource gets closed.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public interface ClosedListener
    {
        /// <summary>
        /// Invoked when the resource (segment core, or index reader) that is being cached on is closed.
        /// </summary>
        void OnClose(Org.Apache.Lucene.Index.IndexReader.CacheKey key);
    }

    private readonly HashSet<IndexReader> parentReaders = Collections.SynchronizedSet(Collections.NewSetFromMap(new WeakHashMap<IndexReader, bool>()));
    /// <summary>
    /// Expert: This method is called by {@code IndexReader}s which wrap other readers (e.g. {@link
    /// CompositeReader} or {@link FilterLeafReader}) to register the parent at the child (this reader)
    /// on construction of the parent. When this reader is closed, it will mark all registered parents
    /// as closed, too. The references to parent readers are weak only, so they can be GCed once they
    /// are no longer in use.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public void RegisterParentReader(IndexReader reader)
    {
        EnsureOpen();
        parentReaders.Add(reader);
    }

    /// <summary>
    /// For test framework use only.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    protected virtual void NotifyReaderClosedListeners()
    {
    }

    private void ReportCloseToParentReaders()
    {
        lock (parentReaders)
        {
            foreach (IndexReader parent in parentReaders)
            {
                parent.closedByChild = true;
                // cross memory barrier by a fake write:
                parent.refCount.AddAndGet(0);
                // recurse:
                parent.ReportCloseToParentReaders();
            }
        }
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
    /// always call a corresponding {@link #decRef}, in a finally clause; otherwise the reader may
    /// never be closed. Note that {@link #close} simply calls decRef(), which means that the
    /// IndexReader will not really be closed until {@link #decRef} has been called for all outstanding
    /// references.
    /// </summary>
    /// <remarks>
    /// @see#decRef
    /// @see#tryIncRef
    /// </remarks>
    public void IncRef()
    {
        if (!TryIncRef())
        {
            EnsureOpen();
        }
    }

    /// <summary>
    /// Expert: increments the refCount of this IndexReader instance only if the IndexReader has not
    /// been closed yet and returns <code>true</code> iff the refCount was successfully incremented,
    /// otherwise <code>false</code>. If this method returns <code>false</code> the reader is either
    /// already closed or is currently being closed. Either way this reader instance shouldn't be used
    /// by an application unless <code>true</code> is returned.
    /// 
    /// <p>RefCounts are used to determine when a reader can be closed safely, i.e. as soon as there
    /// are no more references. Be sure to always call a corresponding {@link #decRef}, in a finally
    /// clause; otherwise the reader may never be closed. Note that {@link #close} simply calls
    /// decRef(), which means that the IndexReader will not really be closed until {@link #decRef} has
    /// been called for all outstanding references.
    /// </summary>
    /// <remarks>
    /// @see#decRef
    /// @see#incRef
    /// </remarks>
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
    /// <exception cref = "IOException">in case an IOException occurs in doClose()</exception>
    /// <remarks>@see#incRef</remarks>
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
            using (IDisposable finalizer = this.ReportCloseToParentReaders())
            using (IDisposable finalizer1 = this.NotifyReaderClosedListeners())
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
    protected void EnsureOpen()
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
    /// {@inheritDoc}
    /// 
    /// <p>{@code IndexReader} subclasses are not allowed to implement equals/hashCode, so methods are
    /// declared final.
    /// </summary>
    public override bool Equals(object obj)
    {
        return (this == obj);
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>{@code IndexReader} subclasses are not allowed to implement equals/hashCode, so methods are
    /// declared final.
    /// </summary>
    public override int GetHashCode()
    {
        return System.IdentityHashCode(this);
    }

    /// <summary>
    /// Returns a {@link TermVectors} reader for the term vectors of this index.
    /// 
    /// <p>This call never returns {@code null}, even if no term vectors were indexed. The returned
    /// instance should only be used by a single thread.
    /// 
    /// <p>Example:
    /// 
    /// <pre class="prettyprint">
    /// TopDocs hits = searcher.search(query, 10);
    /// TermVectors termVectors = reader.termVectors();
    /// for (ScoreDoc hit : hits.scoreDocs) {
    ///   Fields vector = termVectors.get(hit.doc);
    /// }
    /// </pre>
    /// </summary>
    /// <exception cref = "IOException">If there is a low-level IO error</exception>
    public abstract TermVectors TermVectors();
    /// <summary>
    /// Returns the number of documents in this index.
    /// 
    /// <p><b>NOTE</b>: This operation may run in O(maxDoc). Implementations that can't return this
    /// number in constant-time should cache it.
    /// </summary>
    public abstract int NumDocs();
    /// <summary>
    /// Returns one greater than the largest possible document number. This may be used to, e.g.,
    /// determine how big to allocate an array which will have an element for every document number in
    /// an index.
    /// </summary>
    public abstract int MaxDoc();
    /// <summary>
    /// Returns the number of deleted documents.
    /// 
    /// <p><b>NOTE</b>: This operation may run in O(maxDoc).
    /// </summary>
    public int NumDeletedDocs()
    {
        return MaxDoc() - NumDocs();
    }

    /// <summary>
    /// Returns a {@link StoredFields} reader for the stored fields of this index.
    /// 
    /// <p>This call never returns {@code null}, even if no stored fields were indexed. The returned
    /// instance should only be used by a single thread.
    /// 
    /// <p>Example:
    /// 
    /// <pre class="prettyprint">
    /// TopDocs hits = searcher.search(query, 10);
    /// StoredFields storedFields = reader.storedFields();
    /// for (ScoreDoc hit : hits.scoreDocs) {
    ///   Document doc = storedFields.document(hit.doc);
    /// }
    /// </pre>
    /// </summary>
    /// <exception cref = "IOException">If there is a low-level IO error</exception>
    public abstract StoredFields StoredFields();
    /// <summary>
    /// Returns true if any documents have been deleted. Implementers should consider overriding this
    /// method if {@link #maxDoc()} or {@link #numDocs()} are not constant-time operations.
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
    protected abstract void DoClose();
    /// <summary>
    /// Expert: Returns the root {@link IndexReaderContext} for this {@link IndexReader}'s sub-reader
    /// tree.
    /// 
    /// <p>Iff this reader is composed of sub readers, i.e. this reader being a composite reader, this
    /// method returns a {@link CompositeReaderContext} holding the reader's direct children as well as
    /// a view of the reader tree's atomic leaf contexts. All sub- {@link IndexReaderContext} instances
    /// referenced from this readers top-level context are private to this reader and are not shared
    /// with another context tree. For example, IndexSearcher uses this API to drive searching by one
    /// atomic leaf reader at a time. If this reader is not composed of child readers, this method
    /// returns an {@link LeafReaderContext}.
    /// 
    /// <p>Note: Any of the sub-{@link CompositeReaderContext} instances referenced from this top-level
    /// context do not support {@link CompositeReaderContext#leaves()}. Only the top-level context
    /// maintains the convenience leaf-view for performance reasons.
    /// </summary>
    public abstract IndexReaderContext GetContext();
    /// <summary>
    /// Returns the reader's leaves, or itself if this reader is atomic. This is a convenience method
    /// calling {@code this.getContext().leaves()}.
    /// </summary>
    /// <remarks>@seeIndexReaderContext#leaves()</remarks>
    public IList<LeafReaderContext> Leaves()
    {
        return GetContext().Leaves();
    }

    /// <summary>
    /// Optional method: Return a {@link CacheHelper} that can be used to cache based on the content of
    /// this reader. Two readers that have different data or different sets of deleted documents will
    /// be considered different.
    /// 
    /// <p>A return value of {@code null} indicates that this reader is not suited for caching, which
    /// is typically the case for short-lived wrappers that alter the content of the wrapped reader.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract CacheHelper GetReaderCacheHelper();
    /// <summary>
    /// Returns the number of documents containing the <code>term</code>. This method returns 0 if the
    /// term or field does not exists. This method does not take into account deleted documents that
    /// have not yet been merged away.
    /// </summary>
    /// <remarks>@seeTermsEnum#docFreq()</remarks>
    public abstract int DocFreq(Term term);
    /// <summary>
    /// Returns the total number of occurrences of {@code term} across all documents (the sum of the
    /// freq() for each doc that has this term). Note that, like other term measures, this measure does
    /// not take deleted documents into account.
    /// </summary>
    public abstract long TotalTermFreq(Term term);
    /// <summary>
    /// Returns the sum of {@link TermsEnum#docFreq()} for all terms in this field. Note that, just
    /// like other term measures, this measure does not take deleted documents into account.
    /// </summary>
    /// <remarks>@seeTerms#getSumDocFreq()</remarks>
    public abstract long GetSumDocFreq(string field);
    /// <summary>
    /// Returns the number of documents that have at least one term for this field. Note that, just
    /// like other term measures, this measure does not take deleted documents into account.
    /// </summary>
    /// <remarks>@seeTerms#getDocCount()</remarks>
    public abstract int GetDocCount(string field);
    /// <summary>
    /// Returns the sum of {@link TermsEnum#totalTermFreq} for all terms in this field. Note that, just
    /// like other term measures, this measure does not take deleted documents into account.
    /// </summary>
    /// <remarks>@seeTerms#getSumTotalTermFreq()</remarks>
    public abstract long GetSumTotalTermFreq(string field);
}