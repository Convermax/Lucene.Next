namespace Lucene.Index;

/// <summary>
/// <para>
/// A FilterDirectoryReader wraps another DirectoryReader, allowing implementations to transform or
/// extend it.
/// </para>
/// <para>
/// Subclasses should implement doWrapDirectoryReader to return an instance of the subclass.
/// </para>
/// <para>
/// If the subclass wants to wrap the DirectoryReader's subreaders, it should also implement a
/// SubReaderWrapper subclass, and pass an instance to its super constructor.
/// </para>
/// </summary>
public abstract class FilterDirectoryReader : DirectoryReader
{
    /// <summary>
    /// Get the wrapped instance by <c>reader</c> as long as this reader is an instance of <see cref="Lucene.Index.FilterDirectoryReader"/>.
    /// </summary>
    public static DirectoryReader Unwrap(DirectoryReader reader)
    {
        while (reader is FilterDirectoryReader fdr)
        {
            reader = fdr.GetDelegate();
        }

        return reader;
    }

    /// <summary>
    /// Factory class passed to FilterDirectoryReader constructor that allows subclasses to wrap the
    /// filtered DirectoryReader's subreaders. You can use this to, e.g., wrap the subreaders with
    /// specialised FilterLeafReader implementations.
    /// </summary>
    public abstract class SubReaderWrapper
    {
        /// <summary>
        /// Wraps a list of LeafReaders
        /// </summary>
        /// <returns>an array of wrapped LeafReaders. The returned array might contain less elements
        ///     compared to the given reader list if an entire reader is filtered out.</returns>
        public virtual LeafReader[] Wrap(IReadOnlyList<LeafReader> readers)
        {
            LeafReader[] wrapped = new LeafReader[readers.Count];
            int i = 0;
            foreach (LeafReader reader in readers)
            {
                LeafReader wrap = Wrap(reader);
                if (Asserts.Enabled && !(wrap != null))
                    throw new InvalidOperationException("wrap!=null");
                wrapped[i++] = wrap;
            }

            return wrapped;
        }

        /// <summary>
        /// Constructor
        /// </summary>
        public SubReaderWrapper()
        {
        }

        /// <summary>
        /// Wrap one of the parent DirectoryReader's subreaders
        /// </summary>
        /// <param name = "reader">the subreader to wrap</param>
        /// <returns>a wrapped/filtered LeafReader</returns>
        public abstract LeafReader Wrap(LeafReader reader);
    }

    /// <summary>
    /// The filtered DirectoryReader
    /// </summary>
    protected readonly DirectoryReader @in;
    /// <summary>
    /// Create a new FilterDirectoryReader that filters a passed in DirectoryReader, using the supplied
    /// SubReaderWrapper to wrap its subreader.
    /// </summary>
    /// <param name = "in">the DirectoryReader to filter</param>
    /// <param name = "wrapper">the SubReaderWrapper to use to wrap subreaders</param>
    public FilterDirectoryReader(DirectoryReader @in, FilterDirectoryReader.SubReaderWrapper wrapper) : base(@in.Directory(), wrapper.Wrap(@in.GetSequentialSubReaders()), null)
    {
        this.@in = @in;
    }

    /// <summary>
    /// <para>
    /// Called by the doOpenIfChanged() methods to return a new wrapped DirectoryReader.
    /// </para>
    /// <para>
    /// Implementations should just return an instantiation of themselves, wrapping the passed in
    /// DirectoryReader.
    /// </para>
    /// </summary>
    /// <param name="in">the DirectoryReader to wrap</param>
    /// <returns>the wrapped DirectoryReader</returns>
    protected abstract DirectoryReader DoWrapDirectoryReader(DirectoryReader @in);
    private DirectoryReader WrapDirectoryReader(DirectoryReader @in)
    {
        return @in == null ? null : DoWrapDirectoryReader(@in);
    }

    internal override DirectoryReader DoOpenIfChanged()
    {
        return WrapDirectoryReader(@in.DoOpenIfChanged());
    }

    internal override DirectoryReader DoOpenIfChanged(ExecutorService executorService)
    {
        return WrapDirectoryReader(@in.DoOpenIfChanged(executorService));
    }

    internal override DirectoryReader DoOpenIfChanged(IndexCommit commit)
    {
        return WrapDirectoryReader(@in.DoOpenIfChanged(commit));
    }

    internal override DirectoryReader DoOpenIfChanged(IndexCommit commit, ExecutorService executorService)
    {
        return WrapDirectoryReader(@in.DoOpenIfChanged(commit, executorService));
    }

    internal override DirectoryReader DoOpenIfChanged(IndexWriter writer, bool applyAllDeletes)
    {
        return WrapDirectoryReader(@in.DoOpenIfChanged(writer, applyAllDeletes));
    }

    internal override DirectoryReader DoOpenIfChanged(IndexWriter writer, bool applyAllDeletes, ExecutorService executorService)
    {
        return WrapDirectoryReader(@in.DoOpenIfChanged(writer, applyAllDeletes, executorService));
    }

    public override long GetVersion()
    {
        return @in.GetVersion();
    }

    public override bool IsCurrent()
    {
        return @in.IsCurrent();
    }

    public override IndexCommit GetIndexCommit()
    {
        return @in.GetIndexCommit();
    }

    protected internal override void DoClose()
    {
        @in.Dispose();
    }

    /// <summary>
    /// Returns the wrapped <see cref="Lucene.Index.DirectoryReader"/>.
    /// </summary>
    public virtual DirectoryReader GetDelegate()
    {
        return @in;
    }

    /// <summary>
    /// A DelegatingCacheHelper is a CacheHelper specialization for implementing long-lived caching
    /// behaviour for FilterDirectoryReader subclasses. It uses a unique CacheKey for the purpose of
    /// implementing the onClose listener delegation for the reader.
    /// </summary>
    protected class DelegatingCacheHelper : ICacheHelper
    {
        private readonly ICacheHelper @delegate;
        private readonly IndexReader.CacheKey cacheKey = new IndexReader.CacheKey();
        /// <summary>
        /// Create a new DelegatingCacheHelper that delegates the cache onClose listener to another
        /// CacheHelper, but with its own unique CacheKey.
        /// </summary>
        /// <param name = "delegate">the CacheHelper to delegate the close listener to</param>
        internal DelegatingCacheHelper(ICacheHelper @delegate)
        {
            this.@delegate = @delegate;
        }

        public virtual IndexReader.CacheKey GetKey()
        {
            return cacheKey;
        }

        public virtual void AddClosedListener(IndexReader.ClosedListener listener)
        {
            // here we wrap the listener and call it with our cache key
            // this is important since this key will be used to cache the reader and otherwise we won't
            // free caches etc.
            @delegate.AddClosedListener((_) => listener(cacheKey));
        }
    }
}
