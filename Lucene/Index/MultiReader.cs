namespace Lucene.Index;

/// <summary>
/// <para>
/// A <see cref="CompositeReader"/> which reads multiple indexes, appending their content. It can be used
/// to create a view on several sub-readers (like <see cref="DirectoryReader"/>) and execute searches on
/// it.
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
public class MultiReader : BaseCompositeReader<IndexReader>
{
    private readonly bool closeSubReaders;
    /// <summary>
    /// <para>
    /// Construct a MultiReader aggregating the named set of (sub)readers.
    /// </para>
    /// <para>
    /// Note that all subreaders are closed if this Multireader is closed.
    /// </para>
    /// </summary>
    /// <param name="subReaders">set of (sub)readers</param>
    public MultiReader(params IndexReader[] subReaders) : this(subReaders, null, true)
    {
    }

    /// <summary>
    /// Construct a MultiReader aggregating the named set of (sub)readers.
    /// </summary>
    /// <param name = "subReaders">set of (sub)readers; this array will be cloned.</param>
    /// <param name = "closeSubReaders">indicates whether the subreaders should be closed when this MultiReader
    ///     is closed</param>
    public MultiReader(IndexReader[] subReaders, bool closeSubReaders) : this(subReaders, null, closeSubReaders)
    {
    }

    /// <summary>
    /// Construct a MultiReader aggregating the named set of (sub)readers.
    /// </summary>
    /// <param name="subReaders">set of (sub)readers; this array will be cloned.</param>
    /// <param name="subReadersSorter">– a comparator, that if not <c>null</c> is used for sorting sub
    ///     readers.</param>
    /// <param name="closeSubReaders">indicates whether the subreaders should be closed when this MultiReader
    ///     is closed</param>
    public MultiReader(IndexReader[] subReaders, IComparer<IndexReader> subReadersSorter, bool closeSubReaders) : base((IndexReader[])subReaders.Clone(), subReadersSorter)
    {
        this.closeSubReaders = closeSubReaders;
        if (!closeSubReaders)
        {
            for (int i = 0; i < subReaders.Length; i++)
            {
                subReaders[i].IncRef();
            }
        }
    }

    public override ICacheHelper ReaderCacheHelper
    {
        get
        {
            // MultiReader instances can be short-lived, which would make caching trappy
            // so we do not cache on them, unless they wrap a single reader in which
            // case we delegate
            if (SequentialSubReaders.Count == 1)
            {
                return SequentialSubReaders[0].ReaderCacheHelper;
            }

            return null;
        }
    }

    protected internal override void DoClose()
    {
        lock (this)
        {
            IOException ioe = null;
            foreach (IndexReader r in SequentialSubReaders)
            {
                try
                {
                    if (closeSubReaders)
                    {
                        r.Dispose();
                    }
                    else
                    {
                        r.DecRef();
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
