namespace Lucene.Facet.Taxonomy;

/// <summary>
/// <para>
/// TaxonomyReader is the read-only interface with which the faceted-search library uses the taxonomy
/// during search time.
/// </para>
/// <para>
/// A TaxonomyReader holds a list of categories. Each category has a serial number which we call
/// an "ordinal", and a hierarchical "path" name:
/// </para>
/// <list type="bullet">
/// <item><description>The ordinal is an integer that starts at 0 for the first category (which is always the root
///       category), and grows contiguously as more categories are added; Note that once a category
///       is added, it can never be deleted.</description></item>
/// <item><description>The path is a CategoryPath object specifying the category's position in the hierarchy.</description></item>
/// </list>
/// <para>
/// <b>Notes about concurrent access to the taxonomy:</b>
/// </para>
/// <para>
/// An implementation must allow multiple readers to be active concurrently with a single writer.
/// Readers follow so-called "point in time" semantics, i.e., a TaxonomyReader object will only see
/// taxonomy entries which were available at the time it was created. What the writer writes is only
/// available to (new) readers after the writer's commit() is called.
/// </para>
/// <para>
/// In faceted search, two separate indices are used: the main Lucene index, and the taxonomy.
/// Because the main index refers to the categories listed in the taxonomy, it is important to open
/// the taxonomy *after* opening the main index, and it is also necessary to reopen() the taxonomy
/// after reopen()ing the main index.
/// </para>
/// <para>
/// This order is important, otherwise it would be possible for the main index to refer to a
/// category which is not yet visible in the old snapshot of the taxonomy. Note that it is indeed
/// fine for the taxonomy to be opened after the main index - even a long time after. The reason is
/// that once a category is added to the taxonomy, it can never be changed or deleted, so there is no
/// danger that a "too new" taxonomy not being consistent with an older index.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class TaxonomyReader : IDisposable
{
    /// <summary>
    /// An iterator over a category's children.
    /// </summary>
    public class ChildrenIterator
    {
        private readonly ParallelTaxonomyArrays.IntArray siblings;
        private int child;

        internal ChildrenIterator(int child, ParallelTaxonomyArrays.IntArray siblings)
        {
            this.siblings = siblings;
            this.child = child;
        }

        /// <summary>
        /// Return the next child ordinal, or <see cref="TaxonomyReader.InvalidOrdinal"/> if no more children.
        /// </summary>
        public virtual int Next()
        {
            int res = child;
            if (child != TaxonomyReader.InvalidOrdinal)
            {
                child = siblings.Get(child);
            }

            return res;
        }
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public TaxonomyReader()
    {
    }

    /// <summary>
    /// The root category (the category with the empty path) always has the ordinal 0, to which we give
    /// a name ROOT_ORDINAL. <see cref="GetOrdinal(FacetLabel)"/> of an empty path will always return <c>ROOT_ORDINAL</c>, and <see cref="GetPath(int)"/> with <c>ROOT_ORDINAL</c> will return the empty path.
    /// </summary>
    public static readonly int RootOrdinal = 0;

    /// <summary>
    /// Ordinals are always non-negative, so a negative ordinal can be used to signify an error.
    /// Methods here return INVALID_ORDINAL (-1) in this case.
    /// </summary>
    public static readonly int InvalidOrdinal = -1;

    /// <summary>
    /// <para>
    /// If the taxonomy has changed since the provided reader was opened, open and return a new <see cref="TaxonomyReader"/>; else, return <c>null</c>. The new reader, if not <c>null</c>, will be the
    /// same type of reader as the one given to this method.
    /// </para>
    /// <para>
    /// This method is typically far less costly than opening a fully new <see cref="TaxonomyReader"/> as
    /// it shares resources with the provided <see cref="TaxonomyReader"/>, when possible.
    /// </para>
    /// </summary>
    public static T OpenIfChanged<T>(T oldTaxoReader) where T : TaxonomyReader
    {
        T newTaxoReader = (T)oldTaxoReader.DoOpenIfChanged();
        if (Asserts.Enabled && !(newTaxoReader != oldTaxoReader))
            throw new InvalidOperationException("newTaxoReader!=oldTaxoReader");
        return newTaxoReader;
    }

    private volatile bool closed = false;

    // set refCount to 1 at start
    private readonly AtomicInt32 refCount = new AtomicInt32(1);

    /// <summary>
    /// performs the actual task of closing the resources that are used by the taxonomy reader.
    /// </summary>
    protected abstract void DoClose();

    /// <summary>
    /// Implements the actual opening of a new <see cref="TaxonomyReader"/> instance if the taxonomy has
    /// changed.
    /// </summary>
    /// <seealso cref="OpenIfChanged{T}(T)"/>
    protected abstract TaxonomyReader DoOpenIfChanged();

    /// <summary>
    /// Throws <see cref="ObjectDisposedException"/> if this IndexReader is closed
    /// </summary>
    protected void EnsureOpen()
    {
        if (RefCount <= 0)
        {
            throw new ObjectDisposedException("this TaxonomyReader is closed");
        }
    }

    public void Dispose()
    {
        if (!closed)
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
    }

    /// <summary>
    /// Expert: decreases the refCount of this TaxonomyReader instance. If the refCount drops to 0 this
    /// taxonomy reader is closed.
    /// </summary>
    public void DecRef()
    {
        EnsureOpen();
        int rc = refCount.DecrementAndGet();
        if (rc == 0)
        {
            try
            {
                DoClose();
                closed = true;
            }
            catch (Exception)
            {
                // Put reference back on failure
                refCount.IncrementAndGet();
                throw;
            }
        }
        else if (rc < 0)
        {
            throw new InvalidOperationException("too many decRef calls: refCount is " + rc + " after decrement");
        }
    }

    /// <summary>
    /// Returns a <see cref="ParallelTaxonomyArrays"/> object which can be used to efficiently traverse the
    /// taxonomy tree.
    /// </summary>
    public abstract ParallelTaxonomyArrays ParallelTaxonomyArrays { get; }

    /// <summary>
    /// Returns an iterator over the children of the given ordinal.
    /// </summary>
    public virtual ChildrenIterator GetChildren(int ordinal)
    {
        ParallelTaxonomyArrays arrays = ParallelTaxonomyArrays;
        int child = ordinal >= 0 ? arrays.Children().Get(ordinal) : InvalidOrdinal;
        return new ChildrenIterator(child, arrays.Siblings());
    }

    /// <summary>
    /// Retrieve user committed data.
    /// </summary>
    /// <seealso cref="ITaxonomyWriter.SetLiveCommitData(IEnumerable{KeyValuePair{string, string}})"/>
    public abstract IDictionary<string, string> CommitUserData { get; }

    /// <summary>
    /// Returns the ordinal of the category given as a path. The ordinal is the category's serial
    /// number, an integer which starts with 0 and grows as more categories are added (note that once a
    /// category is added, it can never be deleted).
    /// </summary>
    /// <returns>the category's ordinal or <see cref="InvalidOrdinal"/> if the category wasn't found.</returns>
    public abstract int GetOrdinal(FacetLabel categoryPath);

    /// <summary>
    /// <para>
    /// Returns the ordinals of the categories given as a path. The ordinal is the category's serial
    /// number, an integer which starts with 0 and grows as more categories are added (note that once a
    /// category is added, it can never be deleted).
    /// </para>
    /// <para>
    /// The implementation in <see cref="Lucene.Facet.Taxonomy.Directories.DirectoryTaxonomyReader"/> is generally faster than
    /// iteratively calling <see cref="GetOrdinal(FacetLabel)"/>
    /// </para>
    /// </summary>
    /// <returns>array of the category's' ordinals or <see cref="InvalidOrdinal"/> if the category wasn't
    ///     found.</returns>
    public virtual int[] GetBulkOrdinals(params FacetLabel[] categoryPath)
    {
        // This is a slow default implementation. DirectoryTaxonomyReader overrides this method to make
        // it faster.
        int[] ords = new int[categoryPath.Length];
        for (int i = 0; i < categoryPath.Length; i++)
        {
            ords[i] = GetOrdinal(categoryPath[i]);
        }

        return ords;
    }

    /// <summary>
    /// Returns ordinal for the dim + path.
    /// </summary>
    public virtual int GetOrdinal(string dim, params string[] path)
    {
        string[] fullPath = new string[path.Length + 1];
        fullPath[0] = dim;
        Array.Copy(path, 0, fullPath, 1, path.Length);
        return GetOrdinal(new FacetLabel(fullPath));
    }

    /// <summary>
    /// Returns the path name of the category with the given ordinal.
    /// </summary>
    public abstract FacetLabel GetPath(int ordinal);

    /// <summary>
    /// <para>
    /// Returns the path names of the list of ordinals associated with different categories.
    /// </para>
    /// <para>
    /// The implementation in <see cref="Lucene.Facet.Taxonomy.Directories.DirectoryTaxonomyReader"/> is generally faster than
    /// the default implementation which iteratively calls <see cref="GetPath(int)"/>
    /// </para>
    /// <para>
    /// Note: this method may change (reorder elements) its parameter, you should avoid reusing the
    /// parameter after the method is called.
    /// </para>
    /// </summary>
    public virtual FacetLabel[] GetBulkPath(params int[] ordinals)
    {
        FacetLabel[] facetLabels = new FacetLabel[ordinals.Length];
        for (int i = 0; i < ordinals.Length; i++)
        {
            facetLabels[i] = GetPath(ordinals[i]);
        }

        return facetLabels;
    }

    /// <summary>
    /// Returns the current refCount for this taxonomy reader.
    /// </summary>
    public int RefCount => refCount.Get();

    /// <summary>
    /// Returns the number of categories in the taxonomy. Note that the number of categories returned
    /// is often slightly higher than the number of categories inserted into the taxonomy; This is
    /// because when a category is added to the taxonomy, its ancestors are also added automatically
    /// (including the root, which always get ordinal 0).
    /// </summary>
    public abstract int Size { get; }

    /// <summary>
    /// Expert: increments the refCount of this TaxonomyReader instance. RefCounts can be used to
    /// determine when a taxonomy reader can be closed safely, i.e. as soon as there are no more
    /// references. Be sure to always call a corresponding decRef(), in a finally clause; otherwise the
    /// reader may never be closed.
    /// </summary>
    public void IncRef()
    {
        EnsureOpen();
        refCount.IncrementAndGet();
    }

    /// <summary>
    /// Expert: increments the refCount of this TaxonomyReader instance only if it has not been closed
    /// yet. Returns true on success.
    /// </summary>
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
}
