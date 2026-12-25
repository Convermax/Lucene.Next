namespace Lucene.Index;

/// <summary>
/// <para>
/// An <see cref="CompositeReader"/> which reads multiple, parallel indexes. Each index added must have the
/// same number of documents, and exactly the same number of leaves (with equal <c>maxDoc</c>), but
/// typically each contains different fields. Deletions are taken from the first reader. Each
/// document contains the union of the fields of all documents with the same document number. When
/// searching, matches for a query term are from the first index added that has the field.
/// </para>
/// <para>
/// This is useful, e.g., with collections that have large fields which change rarely and small
/// fields that change more frequently. The smaller fields may be re-indexed in a new index and both
/// indexes may be searched together.
/// </para>
/// <para>
/// <b>Warning:</b> It is up to you to make sure all indexes are created and modified
/// the same way. For example, if you add documents to one index, you need to add the same documents
/// in the same order to the other indexes. <i>Failure to do so will result in undefined
/// behavior</i>. A good strategy to create suitable indexes with <see cref="IndexWriter"/> is to use
/// <see cref="LogDocMergePolicy"/>, as this one does not reorder documents during merging (like <c>TieredMergePolicy</c>) and triggers merges by number of documents per segment. If you use different
/// <see cref="MergePolicy"/>s it might happen that the segment structure of your index is no longer
/// predictable.
/// </para>
/// </summary>
public class ParallelCompositeReader : BaseCompositeReader<LeafReader>
{
    private readonly bool closeSubReaders;
    private readonly HashSet<IndexReader> completeReaderSet = Collections.NewSetFromMap<IndexReader, bool>(new IdentityHashMap<IndexReader, bool>());
    private readonly ICacheHelper cacheHelper;
    /// <summary>
    /// Create a ParallelCompositeReader based on the provided readers; auto-closes the given readers
    /// on <c>Dispose()</c>.
    /// </summary>
    public ParallelCompositeReader(params CompositeReader[] readers) : this(true, readers)
    {
    }

    /// <summary>
    /// Create a ParallelCompositeReader based on the provided readers.
    /// </summary>
    public ParallelCompositeReader(bool closeSubReaders, params CompositeReader[] readers) : this(closeSubReaders, readers, readers)
    {
    }

    /// <summary>
    /// Expert: create a ParallelCompositeReader based on the provided readers and storedFieldReaders;
    /// when a document is loaded, only storedFieldsReaders will be used.
    /// </summary>
    public ParallelCompositeReader(bool closeSubReaders, CompositeReader[] readers, CompositeReader[] storedFieldReaders) : base(PrepareLeafReaders(readers, storedFieldReaders), null)
    {
        this.closeSubReaders = closeSubReaders;
        Collections.AddAll(completeReaderSet, readers);
        Collections.AddAll(completeReaderSet, storedFieldReaders);
        // update ref-counts (like MultiReader):
        if (!closeSubReaders)
        {
            foreach (IndexReader reader in completeReaderSet)
            {
                reader.IncRef();
            }
        }

        // finally add our own synthetic readers, so we close or decRef them, too (it does not matter
        // what we do)
        completeReaderSet.AddAll(GetSequentialSubReaders());
        // ParallelReader instances can be short-lived, which would make caching trappy
        // so we do not cache on them, unless they wrap a single reader in which
        // case we delegate
        if (readers.Length == 1 && storedFieldReaders.Length == 1 && readers[0] == storedFieldReaders[0])
        {
            cacheHelper = readers[0].GetReaderCacheHelper();
        }
        else
        {
            cacheHelper = null;
        }
    }

    private static LeafReader[] PrepareLeafReaders(CompositeReader[] readers, CompositeReader[] storedFieldsReaders)
    {
        if (readers.Length == 0)
        {
            if (storedFieldsReaders.Length > 0)
                throw new ArgumentException("There must be at least one main reader if storedFieldsReaders are used.");
            return new LeafReader[0];
        }
        else
        {
            IList<LeafReaderContext> firstLeaves = readers[0].Leaves();
            // check compatibility:
            int maxDoc = readers[0].MaxDoc(), noLeaves = firstLeaves.Count;
            int[] leafMaxDoc = new int[noLeaves];
            for (int i = 0; i < noLeaves; i++)
            {
                LeafReader r = firstLeaves[i].Reader();
                leafMaxDoc[i] = r.MaxDoc();
            }

            Validate(readers, maxDoc, leafMaxDoc);
            Validate(storedFieldsReaders, maxDoc, leafMaxDoc);
            // flatten structure of each Composite to just LeafReader[]
            // and combine parallel structure with ParallelLeafReaders:
            LeafReader[] wrappedLeaves = new LeafReader[noLeaves];
            for (int i = 0; i < wrappedLeaves.Length; i++)
            {
                LeafReader[] subs = new LeafReader[readers.Length];
                for (int j = 0; j < readers.Length; j++)
                {
                    subs[j] = readers[j].Leaves()[i].Reader();
                }

                LeafReader[] storedSubs = new LeafReader[storedFieldsReaders.Length];
                for (int j = 0; j < storedFieldsReaders.Length; j++)
                {
                    storedSubs[j] = storedFieldsReaders[j].Leaves()[i].Reader();
                }

                // We pass true for closeSubs and we prevent touching of subreaders in doClose():
                // By this the synthetic throw-away readers used here are completely invisible to
                // ref-counting
                wrappedLeaves[i] = new AnonymousParallelLeafReader(true, subs, storedSubs);
            }

            return wrappedLeaves;
        }
    }

    private sealed class AnonymousParallelLeafReader : ParallelLeafReader
    {
        public AnonymousParallelLeafReader(bool closeSubReaders, LeafReader[] readers, LeafReader[] storedFieldsReaders) : base(closeSubReaders, readers, storedFieldsReaders)
        {
        }

        protected internal override void DoClose()
        {
        }
    }

    private static void Validate(CompositeReader[] readers, int maxDoc, int[] leafMaxDoc)
    {
        for (int i = 0; i < readers.Length; i++)
        {
            CompositeReader reader = readers[i];
            IList<LeafReaderContext> subs = reader.Leaves();
            if (reader.MaxDoc() != maxDoc)
            {
                throw new ArgumentException("All readers must have same maxDoc: " + maxDoc + "!=" + reader.MaxDoc());
            }

            int noSubs = subs.Count;
            if (noSubs != leafMaxDoc.Length)
            {
                throw new ArgumentException("All readers must have same number of leaf readers");
            }

            for (int subIDX = 0; subIDX < noSubs; subIDX++)
            {
                LeafReader r = subs[subIDX].Reader();
                if (r.MaxDoc() != leafMaxDoc[subIDX])
                {
                    throw new ArgumentException("All leaf readers must have same corresponding subReader maxDoc");
                }
            }
        }
    }

    public override ICacheHelper GetReaderCacheHelper()
    {
        return cacheHelper;
    }

    protected internal override void DoClose()
    {
        lock (this)
        {
            IOException ioe = null;
            foreach (IndexReader reader in completeReaderSet)
            {
                try
                {
                    if (closeSubReaders)
                    {
                        reader.Dispose();
                    }
                    else
                    {
                        reader.DecRef();
                    }
                }
                catch (IOException e)
                {
                    if (ioe == null)
                        ioe = e;
                }
            }

            // throw the first exception
            if (ioe != null)
                throw ioe;
        }
    }
}
