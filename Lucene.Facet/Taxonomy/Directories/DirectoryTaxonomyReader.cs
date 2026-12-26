using System.Text;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy.Directories;

/// <summary>
/// <para>
/// A <see cref="TaxonomyReader"/> which retrieves stored taxonomy information from a <see cref="Directory"/>.
/// </para>
/// <para>
/// Reading from the on-disk index on every method call is too slow, so this implementation
/// employs caching: Some methods cache recent requests and their results, while other methods
/// prefetch all the data into memory and then provide answers directly from in-memory tables. See
/// the documentation of individual methods for comments on their performance.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DirectoryTaxonomyReader : TaxonomyReader, IAccountable
{
    private static readonly int DefaultCacheValue = 4000;

    // NOTE: very coarse estimate!
    private static readonly long BytesPerCacheEntry = 4L * RamUsageEstimator.NumBytesObjectRef + 4L * RamUsageEstimator.NumBytesObjectHeader + 8L * sizeof(char);

    private readonly DirectoryTaxonomyWriter taxoWriter;
    private readonly long taxoEpoch; // used in doOpenIfChanged
    private readonly DirectoryReader indexReader;

    // We only store the fact that a category exists, not otherwise.
    // This is required because the caches are shared with new DTR instances
    // that are allocated from doOpenIfChanged. Therefore, if we only store
    // information about found categories, we cannot accidentally tell a new
    // generation of DTR that a category does not exist.
    // TODO: test DoubleBarrelLRUCache and consider using it instead
    private LRUHashMap<FacetLabel, int?> ordinalCache;
    private LRUHashMap<int, FacetLabel> categoryCache;

    private volatile TaxonomyIndexArrays taxoArrays;

    /// <summary>
    /// <para>
    /// Expert: Use this method to explicitly force the <see cref="DirectoryTaxonomyReader"/> to use specific
    /// parent/children arrays and caches.
    /// </para>
    /// <para>
    /// Called from <see cref="DoOpenIfChanged()"/>. If the taxonomy has been recreated, you should pass
    /// <c>null</c> as the caches and parent/children arrays.
    /// </para>
    /// </summary>
    /// <param name="indexReader">An indexReader that is opened in the desired Directory</param>
    /// <param name="taxoWriter">The <see cref="DirectoryTaxonomyWriter"/> from which to obtain newly added
    ///     categories, in real-time.</param>
    /// <param name="ordinalCache">a FacetLabel to Integer ordinal mapping if it already exists</param>
    /// <param name="categoryCache">an ordinal to FacetLabel mapping if it already exists</param>
    /// <param name="taxoArrays">taxonomy arrays that store the parent, siblings, children information</param>
    internal DirectoryTaxonomyReader(DirectoryReader indexReader, DirectoryTaxonomyWriter taxoWriter, LRUHashMap<FacetLabel, int?> ordinalCache, LRUHashMap<int, FacetLabel> categoryCache, TaxonomyIndexArrays taxoArrays)
    {
        this.indexReader = indexReader;
        this.taxoWriter = taxoWriter;
        this.taxoEpoch = taxoWriter == null ? -1 : taxoWriter.TaxonomyEpoch;

        // use the same instance of the cache, note the protective code in getOrdinal and getPath
        this.ordinalCache = ordinalCache == null ? new LRUHashMap<FacetLabel, int?>(DefaultCacheValue) : ordinalCache;
        this.categoryCache = categoryCache == null ? new LRUHashMap<int, FacetLabel>(DefaultCacheValue) : categoryCache;

        this.taxoArrays = taxoArrays != null ? new TaxonomyIndexArrays(indexReader, taxoArrays) : null;
    }

    /// <summary>
    /// Open for reading a taxonomy stored in a given <see cref="Directory"/>.
    /// </summary>
    /// <param name="directory">The <see cref="Directory"/> in which the taxonomy resides.</param>
    /// <exception cref="CorruptIndexException">if the Taxonomy is corrupt.</exception>
    /// <exception cref="IOException">if another error occurred.</exception>
    public DirectoryTaxonomyReader(Directory directory)
    {
        indexReader = OpenIndexReader(directory);
        taxoWriter = null;
        taxoEpoch = -1;

        // These are the default cache sizes; they can be configured after
        // construction with the cache's setMaxSize() method
        ordinalCache = new LRUHashMap<FacetLabel, int?>(DefaultCacheValue);
        categoryCache = new LRUHashMap<int, FacetLabel>(DefaultCacheValue);
    }

    /// <summary>
    /// Opens a <see cref="DirectoryTaxonomyReader"/> over the given <see cref="DirectoryTaxonomyWriter"/> (for
    /// NRT).
    /// </summary>
    /// <param name="taxoWriter">The <see cref="DirectoryTaxonomyWriter"/> from which to obtain newly added
    ///     categories, in real-time.</param>
    public DirectoryTaxonomyReader(DirectoryTaxonomyWriter taxoWriter)
    {
        this.taxoWriter = taxoWriter;
        taxoEpoch = taxoWriter.TaxonomyEpoch;
        indexReader = OpenIndexReader(taxoWriter.InternalIndexWriter);

        // These are the default cache sizes; they can be configured after
        // construction with the cache's setMaxSize() method
        ordinalCache = new LRUHashMap<FacetLabel, int?>(DefaultCacheValue);
        categoryCache = new LRUHashMap<int, FacetLabel>(DefaultCacheValue);
    }

    protected override void DoClose()
    {
        indexReader.Dispose();
        taxoArrays = null;
        // do not clear() the caches, as they may be used by other DTR instances.
        ordinalCache = null;
        categoryCache = null;
    }

    /// <summary>
    /// <para>
    /// Implements the opening of a new <see cref="DirectoryTaxonomyReader"/> instance if the taxonomy has
    /// changed.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> the returned <see cref="DirectoryTaxonomyReader"/> shares the ordinal and category
    /// caches with this reader. This is not expected to cause any issues, unless the two instances
    /// continue to live. The reader guarantees that the two instances cannot affect each other in
    /// terms of correctness of the caches, however if the size of the cache is changed through <see cref="SetCacheSize(int)"/>, it will affect both reader instances.
    /// </para>
    /// </summary>
    protected override DirectoryTaxonomyReader DoOpenIfChanged()
    {
        EnsureOpen();

        // This works for both NRT and non-NRT readers (i.e. an NRT reader remains NRT).
        DirectoryReader r2 = DirectoryReader.OpenIfChanged(indexReader);
        if (r2 == null)
        {
            return null; // no changes, nothing to do
        }

        // check if the taxonomy was recreated
        try
        {
            bool recreated = false;
            if (taxoWriter == null)
            {
                // not NRT, check epoch from commit data
                indexReader.IndexCommit.UserData.TryGetValue(DirectoryTaxonomyWriter.IndexEpoch, out string t1);
                r2.IndexCommit.UserData.TryGetValue(DirectoryTaxonomyWriter.IndexEpoch, out string t2);
                if (t1 == null)
                {
                    if (t2 != null)
                    {
                        recreated = true;
                    }
                }
                else if (!t1.Equals(t2))
                {
                    // t1 != null and t2 must not be null b/c DirTaxoWriter always puts the commit data.
                    // it's ok to use String.equals because we require the two epoch values to be the same.
                    recreated = true;
                }
            }
            else
            {
                // NRT, compare current taxoWriter.epoch() vs the one that was given at construction
                if (taxoEpoch != taxoWriter.TaxonomyEpoch)
                {
                    recreated = true;
                }
            }

            DirectoryTaxonomyReader newTaxoReader;
            if (recreated)
            {
                // if recreated, do not reuse anything from this instance. the information
                // will be lazily computed by the new instance when needed.
                newTaxoReader = new DirectoryTaxonomyReader(r2, taxoWriter, null, null, null);
            }
            else
            {
                newTaxoReader = new DirectoryTaxonomyReader(r2, taxoWriter, ordinalCache, categoryCache, taxoArrays);
            }

            return newTaxoReader;
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, r2);
            throw;
        }
    }

    /// <summary>
    /// Open the <see cref="DirectoryReader"/> from this <see cref="Directory"/>.
    /// </summary>
    protected virtual DirectoryReader OpenIndexReader(Directory directory)
    {
        return DirectoryReader.Open(directory);
    }

    /// <summary>
    /// Open the <see cref="DirectoryReader"/> from this <see cref="IndexWriter"/>.
    /// </summary>
    protected virtual DirectoryReader OpenIndexReader(IndexWriter writer)
    {
        return DirectoryReader.Open(writer);
    }

    /// <summary>
    /// Expert: returns the underlying <see cref="DirectoryReader"/> instance that is used by this <see cref="TaxonomyReader"/>.
    /// </summary>
    public virtual DirectoryReader InternalIndexReader
    {
        get
        {
            EnsureOpen();
            return indexReader;
        }
    }

    public override ParallelTaxonomyArrays ParallelTaxonomyArrays
    {
        get
        {
            EnsureOpen(); // By copying to a local variable we only perform a volatile read once (if it's not null)
            TaxonomyIndexArrays arrays = taxoArrays;
            if (arrays == null)
            {
                lock (this)
                {
                    arrays = taxoArrays;
                    if (arrays == null)
                    {
                        arrays = new TaxonomyIndexArrays(indexReader);
                        taxoArrays = arrays;
                    }
                }
            }

            return arrays;
        }
    }

    public override IDictionary<string, string> CommitUserData
    {
        get
        {
            EnsureOpen();
            return indexReader.IndexCommit.UserData;
        }
    }

    public override int GetOrdinal(FacetLabel cp)
    {
        EnsureOpen();
        if (cp.Length == 0)
        {
            return RootOrdinal;
        }

        // First try to find the answer in the LRU cache:
        int? res;
        lock (ordinalCache)
        {
            res = ordinalCache.Get(cp);
        }

        if (res != null)
        {
            if (res < indexReader.MaxDoc)
            {
                // Since the cache is shared with DTR instances allocated from
                // doOpenIfChanged, we need to ensure that the ordinal is one that
                // this DTR instance recognizes.
                return res.Value;
            }
            else
            {
                // if we get here, it means that the category was found in the cache,
                // but is not recognized by this TR instance. Therefore, there's no
                // need to continue search for the path on disk, because we won't find
                // it there too.
                return TaxonomyReader.InvalidOrdinal;
            }
        }

        // If we're still here, we have a cache miss. We need to fetch the
        // value from disk, and then also put it in the cache:
        int ret = TaxonomyReader.InvalidOrdinal;
        PostingsEnum docs = MultiTerms.GetTermPostingsEnum(indexReader, Consts.Full, new BytesRef(FacetsConfig.PathToString(cp.Components, cp.Length)), 0);
        if (docs != null && docs.NextDoc() != DocIdSetIterator.NoMoreDocs)
        {
            ret = docs.DocID;
            lock (ordinalCache)
            {
                ordinalCache.Put(cp, ret);
            }
        }

        return ret;
    }

    public override int[] GetBulkOrdinals(params FacetLabel[] categoryPaths)
    {
        EnsureOpen();
        if (categoryPaths.Length == 0)
        {
            return new int[0];
        }

        if (categoryPaths.Length == 1)
        {
            return new int[] { GetOrdinal(categoryPaths[0]) };
        }
        // First try to find results in the cache:
        int[] result = new int[categoryPaths.Length];
        // Will grow when required, but never beyond categoryPaths.length
        int[] indexesMissingFromCache = new int[Math.Min(10, categoryPaths.Length)];
        int numberOfMissingFromCache = 0;
        FacetLabel cp;
        int? res;
        for (int i = 0; i < categoryPaths.Length; i++)
        {
            cp = categoryPaths[i];
            lock (ordinalCache)
            {
                res = ordinalCache.Get(cp);
            }

            if (res != null)
            {
                if (res < indexReader.MaxDoc)
                {
                    // Since the cache is shared with DTR instances allocated from
                    // doOpenIfChanged, we need to ensure that the ordinal is one that
                    // this DTR instance recognizes.
                    result[i] = res.Value;
                }
                else
                {
                    // if we get here, it means that the category was found in the cache,
                    // but is not recognized by this TR instance. Therefore, there's no
                    // need to continue search for the path on disk, because we won't find
                    // it there too.
                    result[i] = TaxonomyReader.InvalidOrdinal;
                }
            }
            else
            {
                indexesMissingFromCache = ArrayUtil.GrowInRange(indexesMissingFromCache, numberOfMissingFromCache + 1, categoryPaths.Length);
                indexesMissingFromCache[numberOfMissingFromCache++] = i;
            }
        }
        // all ordinals found in cache
        if (numberOfMissingFromCache == 0)
        {
            return result;
        }

        // If we're still here, we have at least one cache miss. We need to fetch the
        // value from disk, and then also put results in the cache

        // Create array of missing terms, and sort them so that later we scan terms dictionary
        // forward-only.
        // Note: similar functionality exists within BytesRefHash and BytesRefArray, but they don't
        // reuse BytesRefs and assign their own ords. It is cheaper to have custom implementation here.
        BytesRef[] termsToGet = new BytesRef[numberOfMissingFromCache];
        for (int i = 0; i < termsToGet.Length; i++)
        {
            cp = categoryPaths[indexesMissingFromCache[i]];
            termsToGet[i] = new BytesRef(FacetsConfig.PathToString(cp.Components, cp.Length));
        }
        // sort both terms and their indexes in the input parameter
        int[] finalMissingFromCache = indexesMissingFromCache;
        new AnonymousStringSorter(finalMissingFromCache, termsToGet).Sort(0, numberOfMissingFromCache);

        TermsEnum te = MultiTerms.GetTerms(indexReader, Consts.Full).GetIterator();
        PostingsEnum postings = null;
        int ord;
        int resIndex;
        for (int i = 0; i < numberOfMissingFromCache; i++)
        {
            resIndex = indexesMissingFromCache[i];
            if (te.SeekExact(termsToGet[i]))
            {
                postings = te.GetPostings(postings, 0);
                if (postings != null && postings.NextDoc() != DocIdSetIterator.NoMoreDocs)
                {
                    ord = postings.DocID;
                    result[resIndex] = ord;
                }
                else
                {
                    result[resIndex] = InvalidOrdinal;
                }
            }
            else
            {
                result[resIndex] = InvalidOrdinal;
            }
        }
        // populate cache
        lock (ordinalCache)
        {
            for (int i = 0; i < numberOfMissingFromCache; i++)
            {
                resIndex = indexesMissingFromCache[i];
                ord = result[resIndex];
                if (ord != InvalidOrdinal)
                {
                    ordinalCache.Put(categoryPaths[resIndex], ord);
                }
            }
        }

        return result;
    }

    private sealed class AnonymousStringSorter(int[] finalMissingFromCache, BytesRef[] termsToGet) : StringSorter(BytesRefComparator.Natural)
    {
        protected override void Swap(int i, int j)
        {
            int tmp = finalMissingFromCache[i];
            finalMissingFromCache[i] = finalMissingFromCache[j];
            finalMissingFromCache[j] = tmp;
            BytesRef tmpBytes = termsToGet[i];
            termsToGet[i] = termsToGet[j];
            termsToGet[j] = tmpBytes;
        }

        protected override void Get(BytesRefBuilder builder, BytesRef result, int i)
        {
            BytesRef @ref = termsToGet[i];
            result.Offset = @ref.Offset;
            result.Length = @ref.Length;
            result.Bytes = @ref.Bytes;
        }
    }

    public override FacetLabel GetPath(int ordinal)
    {
        EnsureOpen();

        // Since the cache is shared with DTR instances allocated from
        // doOpenIfChanged, we need to ensure that the ordinal is one that this DTR
        // instance recognizes. Therefore, we do this check up front, before we hit
        // the cache.
        CheckOrdinalBounds(ordinal);

        FacetLabel[] ordinalPath = GetPathFromCache(ordinal);

        if (ordinalPath[0] != null)
        {
            return ordinalPath[0];
        }

        int readerIndex = ReaderUtil.GetSubIndex(ordinal, indexReader.Leaves);
        LeafReader leafReader = indexReader.Leaves[readerIndex].Reader;
        BinaryDocValues values = leafReader.GetBinaryDocValues(Consts.Full);

        FacetLabel ret;

        if (values == null || values.AdvanceExact(ordinal - indexReader.Leaves[readerIndex].DocBase) == false)
        {
            throw new InvalidOperationException();
        }
        else
        {
            // The index uses the BinaryDocValuesField format to store the mapping
            ret = new FacetLabel(FacetsConfig.StringToPath(values.BinaryValue.Utf8ToString()));
        }

        lock (categoryCache)
        {
            categoryCache.Put(ordinal, ret);
        }

        return ret;
    }

    private FacetLabel[] GetPathFromCache(params int[] ordinals)
    {
        FacetLabel[] facetLabels = new FacetLabel[ordinals.Length];
        // TODO LUCENE-10068: can we use an int-based hash impl, such as IntToObjectMap,
        // wrapped as LRU?
        lock (categoryCache)
        {
            for (int i = 0; i < ordinals.Length; i++)
            {
                facetLabels[i] = categoryCache.Get(ordinals[i]);
            }
        }

        return facetLabels;
    }

    /// <summary>
    /// Checks if the ordinals in the array are &gt;=0 and &lt; <c>DirectoryTaxonomyReader#indexReader.maxDoc()</c>
    /// </summary>
    /// <param name="ordinals">Integer array of ordinals</param>
    /// <exception cref="ArgumentException">Throw an IllegalArgumentException if one of the ordinals is
    ///     out of bounds</exception>
    private void CheckOrdinalBounds(params int[] ordinals)
    {
        foreach (int ordinal in ordinals)
        {
            if (ordinal < 0 || ordinal >= indexReader.MaxDoc)
            {
                throw new ArgumentException("ordinal " + ordinal + " is out of the range of the indexReader " + indexReader.ToString() + ". The maximum possible ordinal number is " + (indexReader.MaxDoc - 1));
            }
        }
    }

    /// <summary>
    /// <para>
    /// Returns an array of FacetLabels for a given array of ordinals.
    /// </para>
    /// <para>
    /// This API is generally faster than iteratively calling <see cref="GetPath(int)"/> over an array of
    /// ordinals. It uses the <see cref="GetPath(int)"/> method iteratively when it detects that the index
    /// was created using StoredFields (with no performance gains) and uses DocValues based iteration
    /// when the index is based on BinaryDocValues. Lucene switched to BinaryDocValues in version 9.0
    /// </para>
    /// </summary>
    /// <param name="ordinals">Array of category ordinals that were added to the taxonomy index</param>
    public override FacetLabel[] GetBulkPath(params int[] ordinals)
    {
        EnsureOpen();
        CheckOrdinalBounds(ordinals);

        int ordinalsLength = ordinals.Length;
        FacetLabel[] bulkPath = GetPathFromCache(ordinals);
        // remember the original positions of ordinals before they are sorted
        int[] originalPosition = new int[ordinalsLength];

        int uncachedLength = 0;
        for (int i = 0; i < ordinalsLength; i++)
        {
            if (bulkPath[i] == null)
            {
                ordinals[uncachedLength] = ordinals[i];
                originalPosition[uncachedLength] = i;
                uncachedLength++;
            }
        }

        if (uncachedLength == 0)
        {
            return bulkPath;
        }

        // sort uncached ordinals and their original indexes together
        new AnonymousInPlaceMergeSorter(ordinals, originalPosition).Sort(0, uncachedLength);

        int readerIndex;
        int leafReaderMaxDoc = 0;
        int leafReaderDocBase = 0;
        LeafReader leafReader;
        LeafReaderContext leafReaderContext;
        BinaryDocValues values = null;

        for (int i = 0; i < uncachedLength; i++)
        {
            int ord = ordinals[i];
            /*
            If ord >= leafReaderDocBase + leafReaderMaxDoc then we find the next leaf that contains our ordinal.
            Remember: ord operates in the global ordinal space and hence we add leafReaderDocBase to the leafReaderMaxDoc
            (which is the maxDoc of the specific leaf)
            */
            if (values == null || ord >= leafReaderDocBase + leafReaderMaxDoc)
            {
                readerIndex = ReaderUtil.GetSubIndex(ord, indexReader.Leaves);
                leafReaderContext = indexReader.Leaves[readerIndex];
                leafReader = leafReaderContext.Reader;
                leafReaderMaxDoc = leafReader.MaxDoc;
                leafReaderDocBase = leafReaderContext.DocBase;
                values = leafReader.GetBinaryDocValues(Consts.Full);
            }
            // values is leaf specific, so you only advance till you reach the target within the leaf
            bool success = values.AdvanceExact(ord - leafReaderDocBase);
            if (Asserts.Enabled && !success)
                throw new InvalidOperationException("success");
            bulkPath[originalPosition[i]] = new FacetLabel(FacetsConfig.StringToPath(values.BinaryValue.Utf8ToString()));
        }

        lock (categoryCache)
        {
            for (int i = 0; i < uncachedLength; i++)
            {
                // add the value to the categoryCache after computation
                categoryCache.Put(ordinals[i], bulkPath[originalPosition[i]]);
            }
        }

        return bulkPath;
    }

    private sealed class AnonymousInPlaceMergeSorter(int[] ordinals, int[] originalPosition) : InPlaceMergeSorter
    {
        protected override void Swap(int i, int j)
        {
            int x = ordinals[i];
            ordinals[i] = ordinals[j];
            ordinals[j] = x;

            x = originalPosition[i];
            originalPosition[i] = originalPosition[j];
            originalPosition[j] = x;
        }

        protected override int Compare(int i, int j)
        {
            return ordinals[i].CompareTo(ordinals[j]);
        }
    }

    public override int Size
    {
        get
        {
            EnsureOpen();
            return indexReader.NumDocs;
        }
    }

    public virtual long RamBytesUsed
    {
        get
        {
            lock (this)
            {
                EnsureOpen();
                long ramBytesUsed = 0;
                if (taxoArrays != null)
                {
                    ramBytesUsed += taxoArrays.RamBytesUsed;
                }

                lock (categoryCache)
                {
                    ramBytesUsed += BytesPerCacheEntry * categoryCache.Size();
                }

                lock (ordinalCache)
                {
                    ramBytesUsed += BytesPerCacheEntry * ordinalCache.Size();
                }

                return ramBytesUsed;
            }
        }
    }

    public virtual ICollection<IAccountable> GetChildResources()
    {
        lock (this)
        {
            IList<IAccountable> resources = new List<IAccountable>();
            if (taxoArrays != null)
            {
                resources.Add(Accountables.NamedAccountable("taxoArrays", taxoArrays));
            }

            lock (categoryCache)
            {
                resources.Add(Accountables.NamedAccountable("categoryCache", BytesPerCacheEntry * categoryCache.Size()));
            }

            lock (ordinalCache)
            {
                resources.Add(Accountables.NamedAccountable("ordinalCache", BytesPerCacheEntry * ordinalCache.Size()));
            }

            return Collections.UnmodifiableList(resources);
        }
    }

    /// <summary>
    /// <para>
    /// setCacheSize controls the maximum allowed size of each of the caches used by <see cref="GetPath(int)"/> and <see cref="GetOrdinal(FacetLabel)"/>.
    /// </para>
    /// <para>
    /// Currently, if the given size is smaller than the current size of a cache, it will not
    /// shrink, and rather we be limited to its current size.
    /// </para>
    /// </summary>
    /// <param name="size">the new maximum cache size, in number of entries.</param>
    public virtual void SetCacheSize(int size)
    {
        EnsureOpen();
        lock (categoryCache)
        {
            categoryCache.MaxSize = size;
        }

        lock (ordinalCache)
        {
            ordinalCache.MaxSize = size;
        }
    }

    /// <summary>
    /// Returns ordinal -&gt; label mapping, up to the provided max ordinal or number of ordinals,
    /// whichever is smaller.
    /// </summary>
    public virtual string ToString(int max)
    {
        EnsureOpen();
        StringBuilder sb = new StringBuilder();
        int limit = Math.Min(max, indexReader.MaxDoc);
        for (int i = 0; i < limit; i++)
        {
            try
            {
                FacetLabel category = this.GetPath(i);
                if (category == null)
                {
                    sb.Append(i).Append(": NULL!! \n");
                    continue;
                }

                if (category.Length == 0)
                {
                    sb.Append(i).Append(": EMPTY STRING!! \n");
                    continue;
                }

                sb.Append(i).Append(": ").Append(category).Append("\n");
            }
            catch (IOException)
            {
                sb.Append(i).Append(": EXCEPTION!! \n");
            }
        }

        return sb.ToString();
    }
}
