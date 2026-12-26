using Lucene.Documents;
using Lucene.Facet.Taxonomy.WriterCache;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy.Directories;

/// <summary>
/// <para>
/// <see cref="ITaxonomyWriter"/> which uses a <see cref="Directory"/> to store the taxonomy information on disk,
/// and keeps an additional in-memory cache of some or all categories.
/// </para>
/// <para>
/// In addition to the permanently-stored information in the <see cref="Directory"/>, efficiency
/// dictates that we also keep an in-memory cache of <b>recently seen</b> or <b>all</b> categories,
/// so that we do not need to go back to disk for every category addition to see which ordinal this
/// category already has, if any. A <see cref="ITaxonomyWriterCache"/> object determines the specific
/// caching algorithm used.
/// </para>
/// <para>
/// This class offers some hooks for extending classes to control the <see cref="IndexWriter"/> instance
/// that is used. See <see cref="OpenIndexWriter"/>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DirectoryTaxonomyWriter : ITaxonomyWriter
{
    /// <summary>
    /// <para>
    /// Property name of user commit data that contains the index epoch. The epoch changes whenever the
    /// taxonomy is recreated (i.e. opened with <see cref="OpenMode.Create"/>.
    /// </para>
    /// <para>
    /// Applications should not use this property in their commit data because it will be overridden
    /// by this taxonomy writer.
    /// </para>
    /// </summary>
    public static readonly string IndexEpoch = "index.epoch";

    private static readonly int DefaultCacheSize = 4000;

    private readonly Directory dir;
    private readonly IndexWriter indexWriter;
    private readonly ITaxonomyWriterCache cache;
    private readonly AtomicInt32 cacheMisses = new AtomicInt32(0);
    private readonly AtomicInt32 nextID = new AtomicInt32(0);
    private readonly Field fullPathField;

    // Records the taxonomy index epoch, updated on replaceTaxonomy as well.
    private long indexEpoch;

    private int cacheMissesUntilFill = 11;
    private bool shouldFillCache = true;

    // even though lazily initialized, not volatile so that access to it is
    // faster. we keep a volatile boolean init instead.
    private ReaderManager readerManager;
    private volatile bool initializedReaderManager = false;
    private volatile bool shouldRefreshReaderManager;

    /// <summary>
    /// We call the cache "complete" if we know that every category in our taxonomy is in the cache.
    /// When the cache is <b>not</b> complete, and we can't find a category in the cache, we still need
    /// to look for it in the on-disk index; Therefore when the cache is not complete, we need to open
    /// a "reader" to the taxonomy index. The cache becomes incomplete if it was never filled with the
    /// existing categories, or if a put() to the cache ever returned true (meaning that some cached
    /// data was cleared).
    /// </summary>
    private volatile bool cacheIsComplete;

    private volatile bool isClosed = false;
    private volatile TaxonomyIndexArrays taxoArrays;

    /// <summary>
    /// Construct a Taxonomy writer.
    /// </summary>
    /// <param name="directory">The <see cref="Directory"/> in which to store the taxonomy. Note that the taxonomy
    ///     is written directly to that directory (not to a subdirectory of it).</param>
    /// <param name="openMode">Specifies how to open a taxonomy for writing: <c>APPEND</c> means open an
    ///     existing index for append (failing if the index does not yet exist). <c>CREATE</c>
    ///     means create a new index (first deleting the old one if it already existed). <c>APPEND_OR_CREATE</c> appends to an existing index if there is one, otherwise it creates
    ///     a new index.</param>
    /// <param name="cache">A <see cref="ITaxonomyWriterCache"/> implementation which determines the in-memory
    ///     caching policy. See for example <see cref="LruTaxonomyWriterCache"/>. If null or missing, <see cref="DefaultTaxonomyWriterCache()"/> is used.</param>
    /// <exception cref="CorruptIndexException">if the taxonomy is corrupted.</exception>
    /// <exception cref="LockObtainFailedException">if the taxonomy is locked by another writer.</exception>
    /// <exception cref="IOException">if another error occurred.</exception>
    public DirectoryTaxonomyWriter(Directory directory, OpenMode openMode, ITaxonomyWriterCache cache)
    {
        dir = directory;
        IndexWriterConfig config = CreateIndexWriterConfig(openMode);
        indexWriter = OpenIndexWriter(dir, config);

        // verify (to some extent) that merge policy in effect would preserve category docids
        if (Asserts.Enabled && !(!(indexWriter.Config.MergePolicy is TieredMergePolicy)))
            throw new InvalidOperationException("for preserving category docids, merging none-adjacent segments is not allowed");

        // after we opened the writer, and the index is locked, it's safe to check
        // the commit data and read the index epoch
        openMode = config.OpenMode;
        if (DirectoryReader.IndexExists(directory) == false)
        {
            indexEpoch = 1;
        }
        else
        {
            string epochStr = null;
            SegmentInfos infos = SegmentInfos.ReadLatestCommit(dir);
            IDictionary<string, string> commitData = infos.UserData;
            if (commitData != null)
            {
                commitData.TryGetValue(IndexEpoch, out epochStr);
            }
            // no commit data, or no epoch in it means an old taxonomy, so set its epoch to 1, for lack
            // of a better value.
            indexEpoch = epochStr == null ? 1 : Convert.ToInt64(epochStr, 16);
        }

        if (openMode == OpenMode.Create)
        {
            ++indexEpoch;
        }

        fullPathField = new StringField(Consts.Full, "", Field.Store.No);

        nextID.Set(indexWriter.GetDocStats().MaxDoc);

        if (cache == null)
        {
            cache = DefaultTaxonomyWriterCache();
        }

        this.cache = cache;

        if (nextID.Get() == 0)
        {
            cacheIsComplete = true;
            // Make sure that the taxonomy always contain the root category
            // with category id 0.
            AddCategory(new FacetLabel());
        }
        else
        {
            // There are some categories on the disk, which we have not yet
            // read into the cache, and therefore the cache is incomplete.
            // We choose not to read all the categories into the cache now,
            // to avoid terrible performance when a taxonomy index is opened
            // to add just a single category. We will do it later, after we
            // notice a few cache misses.
            cacheIsComplete = false;
        }
    }

    /// <summary>
    /// Returns the <see cref="ITaxonomyWriterCache"/> in use by this writer.
    /// </summary>
    public virtual ITaxonomyWriterCache Cache => cache;

    /// <summary>
    /// <para>
    /// Open internal index writer, which contains the taxonomy data.
    /// </para>
    /// <para>
    /// Extensions may provide their own <see cref="IndexWriter"/> implementation or instance. <br/>
    /// <b>NOTE:</b> the instance this method returns will be closed upon calling to <see cref="Dispose()"/>.
    /// <br/>
    /// <b>NOTE:</b> the merge policy in effect must not merge none adjacent segments. See comment in
    /// <see cref="CreateIndexWriterConfig(OpenMode)"/> for the logic behind this.
    /// </para>
    /// </summary>
    /// <param name="directory">the <see cref="Directory"/> on top of which an <see cref="IndexWriter"/> should be opened.</param>
    /// <param name="config">configuration for the internal index writer.</param>
    /// <seealso cref="CreateIndexWriterConfig(OpenMode)"/>
    protected virtual IndexWriter OpenIndexWriter(Directory directory, IndexWriterConfig config)
    {
        return new IndexWriter(directory, config);
    }

    /// <summary>
    /// Create the <see cref="IndexWriterConfig"/> that would be used for opening the internal index writer.
    /// <br/>
    /// Extensions can configure the <see cref="IndexWriter"/> as they see fit, including setting a <see cref="Lucene.Index.MergeScheduler">merge-scheduler</see>, or <see cref="Lucene.Index.IndexDeletionPolicy">deletion-policy</see>, different RAM size etc.<br/>
    /// <br/>
    /// <b>NOTE:</b> internal docids of the configured index must not be altered. For that, categories
    /// are never deleted from the taxonomy index. In addition, merge policy in effect must not merge
    /// none adjacent segments.
    /// </summary>
    /// <param name="openMode">see <see cref="OpenMode"/></param>
    /// <seealso cref="OpenIndexWriter(Directory, IndexWriterConfig)"/>
    protected virtual IndexWriterConfig CreateIndexWriterConfig(OpenMode openMode)
    {
        // TODO: should we use a more optimized Codec?
        // The taxonomy has a unique structure, where each term is associated with one document

        // Make sure we use a MergePolicy which always merges adjacent segments and thus
        // keeps the doc IDs ordered as well (this is crucial for the taxonomy index).
        return new IndexWriterConfig(null) { OpenMode = openMode, MergePolicy = new LogByteSizeMergePolicy() };
    }

    /// <summary>
    /// Opens a <see cref="ReaderManager"/> from the internal <see cref="IndexWriter"/>.
    /// </summary>
    private void InitReaderManager()
    {
        if (!initializedReaderManager)
        {
            lock (this)
            {
                // verify that the taxo-writer hasn't been closed on us.
                EnsureOpen();
                if (!initializedReaderManager)
                {
                    readerManager = new ReaderManager(indexWriter, false, false);
                    shouldRefreshReaderManager = false;
                    initializedReaderManager = true;
                }
            }
        }
    }

    /// <summary>
    /// Creates a new instance with a default cache as defined by <see cref="DefaultTaxonomyWriterCache()"/>.
    /// </summary>
    public DirectoryTaxonomyWriter(Directory directory, OpenMode openMode) : this(directory, openMode, DefaultTaxonomyWriterCache())
    {
    }

    /// <summary>
    /// <para>
    /// Defines the default <see cref="ITaxonomyWriterCache"/> to use in constructors which do not specify
    /// one.
    /// </para>
    /// <para>
    /// The current default is <see cref="LruTaxonomyWriterCache"/>
    /// </para>
    /// </summary>
    public static ITaxonomyWriterCache DefaultTaxonomyWriterCache()
    {
        return new LruTaxonomyWriterCache(DefaultCacheSize);
    }

    /// <summary>
    /// Create this with <c>OpenMode.CREATE_OR_APPEND</c>.
    /// </summary>
    public DirectoryTaxonomyWriter(Directory d) : this(d, OpenMode.CreateOrAppend)
    {
    }

    /// <summary>
    /// Frees used resources as well as closes the underlying <see cref="IndexWriter"/>, which commits
    /// whatever changes made to it to the underlying <see cref="Directory"/>.
    /// </summary>
    public virtual void Dispose()
    {
        lock (this)
        {
            if (!isClosed)
            {
                Commit();
                indexWriter.Dispose();
                DoClose();
            }
        }
    }

    private void DoClose()
    {
        isClosed = true;
        CloseResources();
    }

    /// <summary>
    /// A hook for extending classes to close additional resources that were used. The default
    /// implementation closes the <see cref="IndexReader"/> as well as the <see cref="ITaxonomyWriterCache"/>
    /// instances that were used. <br/>
    /// <b>NOTE:</b> if you override this method, you should include a <c>super.closeResources()</c> call in your implementation.
    /// </summary>
    protected virtual void CloseResources()
    {
        lock (this)
        {
            if (initializedReaderManager)
            {
                readerManager.Dispose();
                readerManager = null;
                initializedReaderManager = false;
            }

            if (cache != null)
            {
                cache.Dispose();
            }
        }
    }

    /// <summary>
    /// Look up the given category in the cache and/or the on-disk storage, returning the category's
    /// ordinal, or a negative number in case the category does not yet exist in the taxonomy.
    /// </summary>
    protected virtual int FindCategory(FacetLabel categoryPath)
    {
        lock (this)
        {
            // If we can find the category in the cache, or we know the cache is
            // complete, we can return the response directly from it
            int res = cache.Get(categoryPath);
            if (res >= 0 || cacheIsComplete)
            {
                return res;
            }

            cacheMisses.IncrementAndGet();
            // After a few cache misses, it makes sense to read all the categories
            // from disk and into the cache. The reason not to do this on the first
            // cache miss (or even when opening the writer) is that it will
            // significantly slow down the case when a taxonomy is opened just to
            // add one category. The idea only spending a long time on reading
            // after enough time was spent on cache misses is known as an "online
            // algorithm".
            PerhapsFillCache();
            res = cache.Get(categoryPath);
            if (res >= 0 || cacheIsComplete)
            {
                // if after filling the cache from the info on disk, the category is in it
                // or the cache is complete, return whatever cache.get returned.
                return res;
            }

            // if we get here, it means the category is not in the cache, and it is not
            // complete, and therefore we must look for the category on disk.

            // We need to get an answer from the on-disk index.
            InitReaderManager();

            int doc = -1;
            DirectoryReader reader = readerManager.Acquire();
            try
            {
                BytesRef catTerm = new BytesRef(FacetsConfig.PathToString(categoryPath.Components, categoryPath.Length));
                PostingsEnum docs = null; // reuse
                foreach (LeafReaderContext ctx in reader.Leaves)
                {
                    Terms terms = Terms.GetTerms(ctx.Reader, Consts.Full);
                    // TODO: share per-segment TermsEnum here!
                    TermsEnum termsEnum = terms.GetIterator();
                    if (termsEnum.SeekExact(catTerm))
                    {
                        // liveDocs=null because the taxonomy has no deletes
                        docs = termsEnum.GetPostings(docs, 0 /* freqs not required */ );
                        // if the term was found, we know it has exactly one document.
                        doc = docs.NextDoc() + ctx.DocBase;
                        break;
                    }
                }
            }
            finally
            {
                readerManager.Release(reader);
            }

            if (doc > 0)
            {
                AddToCache(categoryPath, doc);
            }

            return doc;
        }
    }

    public virtual int AddCategory(FacetLabel categoryPath)
    {
        EnsureOpen();
        // check the cache outside the synchronized block. this results in better
        // concurrency when categories are there.
        int res = cache.Get(categoryPath);
        if (res < 0)
        {
            // the category is not in the cache - following code cannot be executed in parallel.
            lock (this)
            {
                res = FindCategory(categoryPath);
                if (res < 0)
                {
                    // This is a new category, and we need to insert it into the index
                    // (and the cache). Actually, we might also need to add some of
                    // the category's ancestors before we can add the category itself
                    // (while keeping the invariant that a parent is always added to
                    // the taxonomy before its child). internalAddCategory() does all
                    // this recursively
                    res = InternalAddCategory(categoryPath);
                }
            }
        }

        return res;
    }

    /// <summary>
    /// <para>
    /// Add a new category into the index (and the cache), and return its new ordinal.
    /// </para>
    /// <para>
    /// Actually, we might also need to add some of the category's ancestors before we can add the
    /// category itself (while keeping the invariant that a parent is always added to the taxonomy
    /// before its child). We do this by recursion.
    /// </para>
    /// </summary>
    private int InternalAddCategory(FacetLabel cp)
    {
        // Find our parent's ordinal (recursively adding the parent category
        // to the taxonomy if it's not already there). Then add the parent
        // ordinal as payloads (rather than a stored field; payloads can be
        // more efficiently read into memory in bulk by LuceneTaxonomyReader)
        int parent;
        if (cp.Length > 1)
        {
            FacetLabel parentPath = cp.Subpath(cp.Length - 1);
            parent = FindCategory(parentPath);
            if (parent < 0)
            {
                parent = InternalAddCategory(parentPath);
            }
        }
        else if (cp.Length == 1)
        {
            parent = TaxonomyReader.RootOrdinal;
        }
        else
        {
            parent = TaxonomyReader.InvalidOrdinal;
        }

        return AddCategoryDocument(cp, parent);
    }

    /// <summary>
    /// Verifies that this instance wasn't closed, or throws <see cref="ObjectDisposedException"/> if it is.
    /// </summary>
    protected void EnsureOpen()
    {
        if (isClosed)
        {
            throw new ObjectDisposedException("The taxonomy writer has already been closed");
        }
    }

    /// <summary>
    /// Child classes can implement this method to modify the document corresponding to a category path
    /// before indexing it.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected virtual void EnrichOrdinalDocument(Document d, FacetLabel categoryPath)
    {
    }

    /// <summary>
    /// Note that the methods calling addCategoryDocument() are synchronized, so this method is
    /// effectively synchronized as well.
    /// </summary>
    private int AddCategoryDocument(FacetLabel categoryPath, int parent)
    {
        Document d = new Document();
        /* Lucene 9 switches to NumericDocValuesField for storing parent ordinals */
        d.Add(new NumericDocValuesField(Consts.FieldParentOrdinalNdv, parent));

        string fieldPath = FacetsConfig.PathToString(categoryPath.Components, categoryPath.Length);
        fullPathField.SetStringValue(fieldPath);

        /* Lucene 9 switches to BinaryDocValuesField for storing taxonomy categories */
        d.Add(new BinaryDocValuesField(Consts.Full, new BytesRef(fieldPath)));

        d.Add(fullPathField);

        // add arbitrary ordinal data to the doc
        EnrichOrdinalDocument(d, categoryPath);

        indexWriter.AddDocument(d);
        int id = nextID.GetAndIncrement();

        // added a category document, mark that ReaderManager is not up-to-date
        shouldRefreshReaderManager = true;

        // also add to the parent array
        taxoArrays = TaxoArrays.Add(id, parent);

        // NOTE: this line must be executed last, or else the cache gets updated
        // before the parents array (LUCENE-4596)
        AddToCache(categoryPath, id);

        return id;
    }

    private void AddToCache(FacetLabel categoryPath, int id)
    {
        if (cache.Put(categoryPath, id))
        {
            // If cache.put() returned true, it means the cache was limited in
            // size, became full, and parts of it had to be evicted. It is
            // possible that a relatively-new category that isn't yet visible
            // to our 'reader' was evicted, and therefore we must now refresh
            // the reader.
            RefreshReaderManager();
            cacheIsComplete = false;
        }
    }

    private void RefreshReaderManager()
    {
        lock (this)
        {
            // this method is synchronized since it cannot happen concurrently with
            // addCategoryDocument -- when this method returns, we must know that the
            // reader manager's state is current. also, it sets shouldRefresh to false,
            // and this cannot overlap with addCatDoc too.
            // NOTE: since this method is synced, it can call maybeRefresh, instead of
            // maybeRefreshBlocking. If ever this is changed, make sure to change the
            // call too.
            if (shouldRefreshReaderManager && initializedReaderManager)
            {
                readerManager.MaybeRefresh();
                shouldRefreshReaderManager = false;
            }
        }
    }

    public virtual long Commit()
    {
        lock (this)
        {
            EnsureOpen();
            // LUCENE-4972: if we always call setCommitData, we create empty commits
            Dictionary<string, string> data = new Dictionary<string, string>();
            IEnumerable<KeyValuePair<string, string>> iter = indexWriter.LiveCommitData;
            if (iter != null)
            {
                foreach (KeyValuePair<string, string> ent in iter)
                {
                    data.Put(ent.Key, ent.Value);
                }
            }

            string epochStr = data.GetValueOrDefault(IndexEpoch);
            if (epochStr == null || Convert.ToInt64(epochStr, 16) != indexEpoch)
            {
                indexWriter.SetLiveCommitData(CombinedCommitData(indexWriter.LiveCommitData));
            }

            return indexWriter.Commit();
        }
    }

    /// <summary>
    /// Combine original user data with the taxonomy epoch.
    /// </summary>
    private IEnumerable<KeyValuePair<string, string>> CombinedCommitData(IEnumerable<KeyValuePair<string, string>> commitData)
    {
        Dictionary<string, string> m = new Dictionary<string, string>();
        if (commitData != null)
        {
            foreach (KeyValuePair<string, string> ent in commitData)
            {
                m.Put(ent.Key, ent.Value);
            }
        }

        m.Put(IndexEpoch, LongUtils.ToString(indexEpoch, 16));
        return m.GetEntrySet();
    }

    public virtual void SetLiveCommitData(IEnumerable<KeyValuePair<string, string>> commitUserData)
    {
        indexWriter.SetLiveCommitData(CombinedCommitData(commitUserData));
    }

    public virtual IEnumerable<KeyValuePair<string, string>> LiveCommitData => CombinedCommitData(indexWriter.LiveCommitData);

    /// <summary>
    /// prepare most of the work needed for a two-phase commit. See <see cref="IndexWriter.PrepareCommit"/>.
    /// </summary>
    public virtual long PrepareCommit()
    {
        lock (this)
        {
            EnsureOpen();
            // LUCENE-4972: if we always call setCommitData, we create empty commits
            Dictionary<string, string> data = new Dictionary<string, string>();
            IEnumerable<KeyValuePair<string, string>> iter = indexWriter.LiveCommitData;
            if (iter != null)
            {
                foreach (KeyValuePair<string, string> ent in iter)
                {
                    data.Put(ent.Key, ent.Value);
                }
            }

            string epochStr = data.GetValueOrDefault(IndexEpoch);
            if (epochStr == null || Convert.ToInt64(epochStr, 16) != indexEpoch)
            {
                indexWriter.SetLiveCommitData(CombinedCommitData(indexWriter.LiveCommitData));
            }

            return indexWriter.PrepareCommit();
        }
    }

    public virtual int Size
    {
        get
        {
            EnsureOpen();
            return nextID.Get();
        }
    }

    /// <summary>
    /// <para>
    /// Set the number of cache misses before an attempt is made to read the entire taxonomy into the
    /// in-memory cache.
    /// </para>
    /// <para>
    /// This taxonomy writer holds an in-memory cache of recently seen categories to speed up
    /// operation. On each cache-miss, the on-disk index needs to be consulted. When an existing
    /// taxonomy is opened, a lot of slow disk reads like that are needed until the cache is filled, so
    /// it is more efficient to read the entire taxonomy into memory at once. We do this complete read
    /// after a certain number (defined by this method) of cache misses.
    /// </para>
    /// <para>
    /// If the number is set to <c>0</c>, the entire taxonomy is read into the cache on first use,
    /// without fetching individual categories first.
    /// </para>
    /// <para>
    /// NOTE: it is assumed that this method is called immediately after the taxonomy writer has
    /// been created.
    /// </para>
    /// </summary>
    public virtual void SetCacheMissesUntilFill(int i)
    {
        EnsureOpen();
        cacheMissesUntilFill = i;
    }

    // we need to guarantee that if several threads call this concurrently, only
    // one executes it, and after it returns, the cache is updated and is either
    // complete or not.
    private void PerhapsFillCache()
    {
        lock (this)
        {
            if (cacheMisses.Get() < cacheMissesUntilFill)
            {
                return;
            }

            if (!shouldFillCache)
            {
                // we already filled the cache once, there's no need to re-fill it
                return;
            }

            shouldFillCache = false;

            InitReaderManager();

            bool aborted = false;
            DirectoryReader reader = readerManager.Acquire();
            try
            {
                PostingsEnum postingsEnum = null;
                foreach (LeafReaderContext ctx in reader.Leaves)
                {
                    Terms terms = Terms.GetTerms(ctx.Reader, Consts.Full);
                    // TODO: share per-segment TermsEnum here!
                    TermsEnum termsEnum = terms.GetIterator();
                    while (termsEnum.Next() != null)
                    {
                        if (!cache.IsFull)
                        {
                            BytesRef t = termsEnum.Term;
                            // Since we guarantee uniqueness of categories, each term has exactly
                            // one document. Also, since we do not allow removing categories (and
                            // hence documents), there are no deletions in the index. Therefore, it
                            // is sufficient to call next(), and then doc(), exactly once with no
                            // 'validation' checks.
                            FacetLabel cp = new FacetLabel(FacetsConfig.StringToPath(t.Utf8ToString()));
                            postingsEnum = termsEnum.GetPostings(postingsEnum, PostingsEnum.None);
                            bool res = cache.Put(cp, postingsEnum.NextDoc() + ctx.DocBase);
                            if (Asserts.Enabled && !(!res))
                                throw new InvalidOperationException("entries should not have been evicted from the cache");
                        }
                        else
                        {
                            // the cache is full and the next put() will evict entries from it, therefore abort
                            // the iteration.
                            aborted = true;
                            break;
                        }
                    }

                    if (aborted)
                    {
                        break;
                    }
                }
            }
            finally
            {
                readerManager.Release(reader);
            }

            cacheIsComplete = !aborted;
            if (cacheIsComplete)
            {
                lock (this)
                {
                    // everything is in the cache, so no need to keep readerManager open.
                    // this block is executed in a sync block so that it works well with
                    // initReaderManager called in parallel.
                    readerManager.Dispose();
                    readerManager = null;
                    initializedReaderManager = false;
                }
            }
        }
    }

    private TaxonomyIndexArrays TaxoArrays
    {
        get
        { // By copying to a local variable we only perform a volatile read once (if it's not null)
            TaxonomyIndexArrays arrays = taxoArrays;
            if (arrays == null)
            {
                lock (this)
                {
                    arrays = taxoArrays;
                    if (arrays == null)
                    {
                        InitReaderManager();
                        DirectoryReader reader = readerManager.Acquire();
                        try
                        {
                            arrays = new TaxonomyIndexArrays(reader);
                        }
                        finally
                        {
                            readerManager.Release(reader);
                        }

                        taxoArrays = arrays;
                    }
                }
            }

            return arrays;
        }
    }

    public virtual int GetParent(int ordinal)
    {
        EnsureOpen();
        // Note: the following if() just enforces that a user can never ask
        // for the parent of a nonexistent category - even if the parent array
        // was allocated bigger than it really needs to be.
        Objects.CheckIndex(ordinal, nextID.Get());

        ParallelTaxonomyArrays.IntArray parents = TaxoArrays.Parents();
        if (Asserts.Enabled && !(ordinal < parents.Length()))
            throw new InvalidOperationException("requested ordinal (" + ordinal + "); parents.length (" + parents.Length() + ") !");
        return parents.Get(ordinal);
    }

    /// <summary>
    /// Takes the categories from the given taxonomy directory, and adds the missing ones to this
    /// taxonomy. Additionally, it fills the given <see cref="OrdinalMap"/> with a mapping from the original
    /// ordinal to the new ordinal.
    /// </summary>
    public virtual void AddTaxonomy(Directory taxoDir, IOrdinalMap map)
    {
        EnsureOpen();
        using (DirectoryReader r = DirectoryReader.Open(taxoDir))
        {
            int size = r.NumDocs;
            map.SetSize(size);
            int @base = 0;
            PostingsEnum docs = null;
            foreach (LeafReaderContext ctx in r.Leaves)
            {
                LeafReader ar = ctx.Reader;
                Terms terms = ar.GetTerms(Consts.Full);
                // TODO: share per-segment TermsEnum here!
                TermsEnum te = terms.GetIterator();
                while (te.Next() != null)
                {
                    FacetLabel cp = new FacetLabel(FacetsConfig.StringToPath(te.Term.Utf8ToString()));
                    int ordinal = AddCategory(cp);
                    docs = te.GetPostings(docs, PostingsEnum.None);
                    map.AddMapping(docs.NextDoc() + @base, ordinal);
                }

                @base += ar.MaxDoc; // no deletions, so we're ok
            }

            map.AddDone();
        }
    }

    /// <summary>
    /// <para>
    /// Mapping from old ordinal to new ordinals, used when merging indexes with separate taxonomies.
    /// </para>
    /// <para>
    /// addToTaxonomies() merges one or more taxonomies into the given taxonomy (this). An
    /// OrdinalMap is filled for each of the added taxonomies, containing the new ordinal (in the
    /// merged taxonomy) of each of the categories in the old taxonomy.
    /// </para>
    /// <para>
    /// There exist two implementations of OrdinalMap: MemoryOrdinalMap and DiskOrdinalMap. As their
    /// names suggest, the former keeps the map in memory and the latter in a temporary disk file.
    /// Because these maps will later be needed one by one (to remap the counting lists), not all at
    /// the same time, it is recommended to put the first taxonomy's map in memory, and all the rest on
    /// disk (later to be automatically read into memory one by one, when needed).
    /// </para>
    /// </summary>
    public interface IOrdinalMap
    {
        /// <summary>
        /// Set the size of the map. This MUST be called before addMapping(). It is assumed (but not
        /// verified) that addMapping() will then be called exactly 'size' times, with different
        /// origOrdinals between 0 and size-1.
        /// </summary>
        void SetSize(int size);

        /// <summary>
        /// Record a mapping.
        /// </summary>
        void AddMapping(int origOrdinal, int newOrdinal);

        /// <summary>
        /// Call addDone() to say that all addMapping() have been done. In some implementations this
        /// might free some resources.
        /// </summary>
        void AddDone();

        /// <summary>
        /// Return the map from the taxonomy's original (consecutive) ordinals to the new taxonomy's
        /// ordinals. If the map has to be read from disk and ordered appropriately, it is done when
        /// getMap() is called. getMap() should only be called once, and only when the map is actually
        /// needed. Calling it will also free all resources that the map might be holding (such as
        /// temporary disk space), other than the returned int[].
        /// </summary>
        int[] Map { get; }
    }

    /// <summary>
    /// <see cref="OrdinalMap"/> maintained in memory
    /// </summary>
    public sealed class MemoryOrdinalMap : IOrdinalMap
    {
        internal int[] map;

        /// <summary>
        /// Sole constructor.
        /// </summary>
        public MemoryOrdinalMap()
        {
        }

        public void SetSize(int taxonomySize)
        {
            map = new int[taxonomySize];
        }

        public void AddMapping(int origOrdinal, int newOrdinal)
        {
            map[origOrdinal] = newOrdinal;
        }

        public void AddDone()
        {
            /* nothing to do */
        }

        public int[] Map => map;
    }

    /// <summary>
    /// <see cref="OrdinalMap"/> maintained on file system
    /// </summary>
    public sealed class DiskOrdinalMap : IOrdinalMap
    {
        private readonly FileSystemInfo mapFile;

        private int[] map = null;
        private BinaryWriter @out;

        /// <summary>
        /// Sole constructor.
        /// </summary>
        public DiskOrdinalMap(FileSystemInfo mapFile)
        {
            this.mapFile = mapFile;
            @out = new BinaryWriter(new BufferedStream(Files.NewOutputStream(mapFile)));
        }

        public void AddMapping(int origOrdinal, int newOrdinal)
        {
            @out.Write(origOrdinal);
            @out.Write(newOrdinal);
        }

        public void SetSize(int taxonomySize)
        {
            @out.Write(taxonomySize);
        }

        public void AddDone()
        {
            if (@out != null)
            {
                @out.Dispose();
                @out = null;
            }
        }

        public int[] Map
        {
            get
            {
                if (map != null)
                {
                    return map;
                }

                AddDone(); // in case this wasn't previously called
                using (BinaryReader @in = new BinaryReader(new BufferedStream(Files.NewInputStream(mapFile))))
                {
                    map = new int[@in.ReadInt32()]; // NOTE: The current code assumes that the map is complete, // i.e. that every ordinal gets exactly one value. Otherwise, // we may run into an EOF here, or not read everything.
                    for (int i = 0; i < map.Length; i++)
                    {
                        int origOrdinal = @in.ReadInt32();
                        int newOrdinal = @in.ReadInt32();
                        map[origOrdinal] = newOrdinal;
                    }
                } // Delete the temporary file, which is no longer needed.

                Files.Delete(mapFile);
                return map;
            }
        }
    }

    /// <summary>
    /// Rollback changes to the taxonomy writer and closes the instance. Following this method the
    /// instance becomes unusable (calling any of its API methods will yield an <see cref="ObjectDisposedException"/>).
    /// </summary>
    public virtual void Rollback()
    {
        lock (this)
        {
            EnsureOpen();
            indexWriter.Rollback();
            DoClose();
        }
    }

    /// <summary>
    /// Replaces the current taxonomy with the given one. This method should generally be called in
    /// conjunction with <see cref="IndexWriter.AddIndexes(Directory[])"/> to replace both the taxonomy and
    /// the search index content.
    /// </summary>
    public virtual void ReplaceTaxonomy(Directory taxoDir)
    {
        lock (this)
        {
            // replace the taxonomy by doing IW optimized operations
            indexWriter.DeleteAll();
            indexWriter.AddIndexes(taxoDir);
            shouldRefreshReaderManager = true;
            InitReaderManager(); // ensure that it's initialized
            RefreshReaderManager();
            nextID.Set(indexWriter.GetDocStats().MaxDoc);
            taxoArrays = null; // must nullify so that it's re-computed next time it's needed

            // need to clear the cache, so that addCategory won't accidentally return
            // old categories that are in the cache.
            cache.Clear();
            cacheIsComplete = false;
            shouldFillCache = true;
            cacheMisses.Set(0);

            // update indexEpoch as a taxonomy replace is just like it has be recreated
            ++indexEpoch;
        }
    }

    /// <summary>
    /// <para>
    /// Delete the taxonomy and reset all state for this writer.
    /// </para>
    /// <para>
    /// To keep using the same main index, you would have to regenerate the taxonomy, taking care
    /// that ordinals are indexed in the same order as before. An example of this can be found in
    /// <see cref="ReindexingEnrichedDirectoryTaxonomyWriter.ReindexWithNewOrdinalData(Action{FacetLabel, Document})"/>.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    internal virtual void DeleteAll()
    {
        lock (this)
        {
            indexWriter.DeleteAll();
            shouldRefreshReaderManager = true;
            InitReaderManager(); // ensure that it's initialized
            RefreshReaderManager();
            nextID.Set(0);
            taxoArrays = null; // must nullify so that it's re-computed next time it's needed

            // need to clear the cache, so that addCategory won't accidentally return
            // old categories that are in the cache.
            cache.Clear();
            cacheIsComplete = false;
            shouldFillCache = true;
            cacheMisses.Set(0);

            // update indexEpoch as a taxonomy replace is just like it has be recreated
            ++indexEpoch;
        }
    }

    /// <summary>
    /// Returns the <see cref="Directory"/> of this taxonomy writer.
    /// </summary>
    public virtual Directory Directory => dir;

    /// <summary>
    /// <para>
    /// Used by <see cref="DirectoryTaxonomyReader"/> to support NRT.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> you should not use the obtained <see cref="IndexWriter"/> in any way, other than
    /// opening an IndexReader on it, or otherwise, the taxonomy index may become corrupt!
    /// </para>
    /// </summary>
    internal IndexWriter InternalIndexWriter => indexWriter;

    /// <summary>
    /// Expert: returns current index epoch, if this is a near-real-time reader. Used by <see cref="DirectoryTaxonomyReader"/> to support NRT.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public long TaxonomyEpoch => indexEpoch;
}
