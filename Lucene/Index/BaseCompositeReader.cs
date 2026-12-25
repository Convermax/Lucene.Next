namespace Lucene.Index;

/// <summary>
/// <para>
/// Base class for implementing <see cref="CompositeReader"/>s based on an array of sub-readers. The
/// implementing class has to add code for correctly refcounting and closing the sub-readers.
/// </para>
/// <para>
/// User code will most likely use <see cref="MultiReader"/> to build a composite reader on a set of
/// sub-readers (like several <see cref="DirectoryReader"/>s).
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
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="MultiReader"/>
public abstract class BaseCompositeReader<R> : CompositeReader
    where R : IndexReader
{
    private readonly R[] subReaders;
    /// <summary>
    /// A comparator for sorting sub-readers
    /// </summary>
    protected readonly IComparer<R> subReadersSorter;
    // 1st docno for each reader
    private readonly int[] starts;
    private readonly int maxDoc;
    // computed lazily
    private AtomicInt32 numDocs = new AtomicInt32(-1);
    /// <summary>
    /// List view solely for <see cref="SequentialSubReaders"/>, for effectiveness the array is used
    /// internally.
    /// </summary>
    private readonly IReadOnlyList<R> subReadersList;
    /// <summary>
    /// Constructs a <c>BaseCompositeReader</c> on the given subReaders.
    /// </summary>
    /// <param name="subReaders">the wrapped sub-readers. This array is returned by <see cref="SequentialSubReaders"/> and used to resolve the correct subreader for docID-based
    ///     methods. <b>Please note:</b> This array is <b>not</b> cloned and not protected for
    ///     modification, the subclass is responsible to do this.</param>
    /// <param name="subReadersSorter">– a comparator for sorting sub readers. If not <c>null</c>, this
    ///     comparator is used to sort sub readers, before using the for resolving doc IDs.</param>
    protected BaseCompositeReader(R[] subReaders, IComparer<R> subReadersSorter)
    {
        if (subReadersSorter != null)
        {
            Arrays.Sort(subReaders, subReadersSorter);
        }

        this.subReaders = subReaders;
        this.subReadersSorter = subReadersSorter;
        this.subReadersList = Collections.UnmodifiableList(Arrays.AsList<R>(subReaders));
        // build starts array
        starts = new int[subReaders.Length + 1];
        long maxDoc = 0;
        for (int i = 0; i < subReaders.Length; i++)
        {
            starts[i] = (int)maxDoc;
            IndexReader r = subReaders[i];
            // compute maxDocs
            maxDoc += r.MaxDoc;
        }

        if (maxDoc > IndexWriter.ActualMaxDocs)
        {
            if (this is DirectoryReader)
            {
                // A single index has too many documents and it is corrupt (IndexWriter prevents this as of
                // LUCENE-6299)
                throw new CorruptIndexException("Too many documents: an index cannot exceed " + IndexWriter.ActualMaxDocs + " but readers have total maxDoc=" + maxDoc, Arrays.ToString(subReaders));
            }
            else
            {
                // Caller is building a MultiReader and it has too many documents; this case is just illegal
                // arguments:
                throw new ArgumentException("Too many documents: composite IndexReaders cannot exceed " + IndexWriter.ActualMaxDocs + " but readers have total maxDoc=" + maxDoc);
            }
        }

        this.maxDoc = checked((int)maxDoc);
        starts[subReaders.Length] = this.maxDoc;
    }

    public override TermVectors GetTermVectors()
    {
        EnsureOpen();
        TermVectors[] subVectors = new TermVectors[subReaders.Length];
        return new AnonymousTermVectors(this, subVectors);
    }

    private sealed class AnonymousTermVectors : TermVectors
    {
        public override void Prefetch(int docID)
        {
            // find subreader num
            int i = this.pclass.GetReaderIndex(docID);
            if (subVectors[i] == null)
            {
                subVectors[i] = this.pclass.subReaders[i].GetTermVectors();
            }

            subVectors[i].Prefetch(docID - this.pclass.starts[i]);
        }

        public override Fields Get(int docID)
        {
            // find subreader num
            int i = this.pclass.GetReaderIndex(docID);
            // dispatch to subreader, reusing if possible
            if (subVectors[i] == null)
            {
                subVectors[i] = this.pclass.subReaders[i].GetTermVectors();
            }

            return subVectors[i][docID - this.pclass.starts[i]];
        }

        private readonly BaseCompositeReader<R> pclass;
        private readonly TermVectors[] subVectors;
        public AnonymousTermVectors(BaseCompositeReader<R> pclass, TermVectors[] subVectors)
        {
            this.pclass = pclass;
            this.subVectors = subVectors;
        }
    }

    public override int NumDocs
    {
        get
        {
            // Don't call ensureOpen() here (it could affect performance)
            // We want to compute numDocs() lazily so that creating a wrapper that hides
            // some documents isn't slow at wrapping time, but on the first time that
            // numDocs() is called. This can help as there are lots of use-cases of a
            // reader that don't involve calling numDocs().
            // However it's not crucial to make sure that we don't call numDocs() more
            // than once on the sub readers, since they likely cache numDocs() anyway,
            // hence the opaque read.
            // http://gee.cs.oswego.edu/dl/html/j9mm.html#opaquesec.
            int numDocs = this.numDocs.Opaque;
            if (numDocs == -1)
            {
                numDocs = 0;
                foreach (IndexReader r in subReaders)
                {
                    numDocs += r.NumDocs;
                }

                if (Asserts.Enabled && !(numDocs >= 0))
                    throw new InvalidOperationException("numDocs>=0");
                this.numDocs.Set(numDocs);
            }

            return numDocs;
        }
    }

    public override int MaxDoc
    {
        get
        {
            // Don't call ensureOpen() here (it could affect performance)
            return maxDoc;
        }
    }

    public override StoredFields GetStoredFields()
    {
        EnsureOpen();
        StoredFields[] subFields = new StoredFields[subReaders.Length];
        return new AnonymousStoredFields(this, subFields);
    }

    private sealed class AnonymousStoredFields : StoredFields
    {
        public override void Prefetch(int docID)
        {
            // find subreader num
            int i = this.pclass.GetReaderIndex(docID);
            if (subFields[i] == null)
            {
                subFields[i] = this.pclass.subReaders[i].GetStoredFields();
            }

            subFields[i].Prefetch(docID - this.pclass.starts[i]);
        }

        public override void VisitDocument(int docID, StoredFieldVisitor visitor)
        {
            // find subreader num
            int i = this.pclass.GetReaderIndex(docID);
            // dispatch to subreader, reusing if possible
            if (subFields[i] == null)
            {
                subFields[i] = this.pclass.subReaders[i].GetStoredFields();
            }

            subFields[i].VisitDocument(docID - this.pclass.starts[i], visitor);
        }

        private readonly BaseCompositeReader<R> pclass;
        private readonly StoredFields[] subFields;
        public AnonymousStoredFields(BaseCompositeReader<R> pclass, StoredFields[] subFields)
        {
            this.pclass = pclass;
            this.subFields = subFields;
        }
    }

    public override int GetDocFreq(Term term)
    {
        EnsureOpen();
        // sum freqs in subreaders
        int total = 0;
        for (int i = 0; i < subReaders.Length; i++)
        {
            int sub = subReaders[i].GetDocFreq(term);
            if (Asserts.Enabled && !(sub >= 0))
                throw new InvalidOperationException("sub>=0");
            if (Asserts.Enabled && !(sub <= subReaders[i].GetDocCount(term.Field)))
                throw new InvalidOperationException("sub<=subReaders[i].GetDocCount(term.Field())");
            total += sub;
        }

        return total;
    }

    public override long GetTotalTermFreq(Term term)
    {
        EnsureOpen();
        // sum freqs in subreaders
        long total = 0;
        for (int i = 0; i < subReaders.Length; i++)
        {
            long sub = subReaders[i].GetTotalTermFreq(term);
            if (Asserts.Enabled && !(sub >= 0))
                throw new InvalidOperationException("sub>=0");
            if (Asserts.Enabled && !(sub <= subReaders[i].GetSumTotalTermFreq(term.Field)))
                throw new InvalidOperationException("sub<=subReaders[i].GetSumTotalTermFreq(term.Field())");
            total += sub;
        }

        return total;
    }

    public override long GetSumDocFreq(string field)
    {
        EnsureOpen();
        // sum doc freqs in subreaders
        long total = 0;
        foreach (R reader in subReaders)
        {
            long sub = reader.GetSumDocFreq(field);
            if (Asserts.Enabled && !(sub >= 0))
                throw new InvalidOperationException("sub>=0");
            if (Asserts.Enabled && !(sub <= reader.GetSumTotalTermFreq(field)))
                throw new InvalidOperationException("sub<=reader.GetSumTotalTermFreq(field)");
            total += sub;
        }

        return total;
    }

    public override int GetDocCount(string field)
    {
        EnsureOpen();
        // sum doc counts in subreaders
        int total = 0;
        foreach (R reader in subReaders)
        {
            int sub = reader.GetDocCount(field);
            if (Asserts.Enabled && !(sub >= 0))
                throw new InvalidOperationException("sub>=0");
            if (Asserts.Enabled && !(sub <= reader.MaxDoc))
                throw new InvalidOperationException("sub<=reader.MaxDoc()");
            total += sub;
        }

        return total;
    }

    public override long GetSumTotalTermFreq(string field)
    {
        EnsureOpen();
        // sum doc total term freqs in subreaders
        long total = 0;
        foreach (R reader in subReaders)
        {
            long sub = reader.GetSumTotalTermFreq(field);
            if (Asserts.Enabled && !(sub >= 0))
                throw new InvalidOperationException("sub>=0");
            if (Asserts.Enabled && !(sub >= reader.GetSumDocFreq(field)))
                throw new InvalidOperationException("sub>=reader.GetSumDocFreq(field)");
            total += sub;
        }

        return total;
    }

    /// <summary>
    /// Helper method for subclasses to get the corresponding reader for a doc ID
    /// </summary>
    protected int GetReaderIndex(int docID)
    {
        if (docID < 0 || docID >= maxDoc)
        {
            throw new ArgumentException("docID must be >= 0 and < maxDoc=" + maxDoc + " (got docID=" + docID + ")");
        }

        return ReaderUtil.GetSubIndex(docID, this.starts);
    }

    /// <summary>
    /// Helper method for subclasses to get the docBase of the given sub-reader index.
    /// </summary>
    protected int GetReaderBase(int readerIndex)
    {
        if (readerIndex < 0 || readerIndex >= subReaders.Length)
        {
            throw new ArgumentException("readerIndex must be >= 0 and < getSequentialSubReaders().size()");
        }

        return this.starts[readerIndex];
    }

    protected internal override IReadOnlyList<R> SequentialSubReaders => subReadersList;
}
