using System.Text;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Instances of this reader type can only be used to get stored fields from the underlying
/// LeafReaders, but it is not possible to directly retrieve postings. To do that, get the <see cref="LeafReaderContext"/> for all sub-readers via <c>Leaves</c>.
/// </para>
/// <para>
/// IndexReader instances for indexes on disk are usually constructed with a call to one of the
/// static <c>DirectoryReader.open()</c> methods, e.g. <see cref="DirectoryReader.Open(Directory)"/>.
/// <see cref="DirectoryReader"/> implements the <c>CompositeReader</c> interface, it is not possible to
/// directly get postings.
/// </para>
/// <para>
/// Concrete subclasses of IndexReader are usually constructed with a call to one of the static
/// <c>open()</c> methods, e.g. <see cref="DirectoryReader.Open(Directory)"/>.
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
public abstract class CompositeReader : IndexReader
{
    // lazy init
    private volatile CompositeReaderContext readerContext = null;
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected CompositeReader() : base()
    {
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        // walk up through class hierarchy to get a non-empty simple name (anonymous classes have no
        // name):
        for (Type clazz = GetType(); clazz != null; clazz = clazz.GetSuperclass())
        {
            if (!clazz.IsAnonymousClass())
            {
                buffer.Append(clazz.GetSimpleName());
                break;
            }
        }

        buffer.Append('(');
        IReadOnlyList<IndexReader> subReaders = SequentialSubReaders;
        if (Asserts.Enabled && !(subReaders != null))
            throw new InvalidOperationException("subReaders!=null");
        if (!subReaders.IsEmpty())
        {
            buffer.Append(subReaders[0]);
            for (int i = 1, c = subReaders.Count; i < c; ++i)
            {
                buffer.Append(" ").Append(subReaders[i]);
            }
        }

        buffer.Append(')');
        return buffer.ToString();
    }

    /// <summary>
    /// <para>
    /// Expert: returns the sequential sub readers that this reader is logically composed of. This
    /// method may not return <c>null</c>.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> In contrast to previous Lucene versions this method is no longer public, code
    /// that wants to get all <see cref="LeafReader"/>s this composite is composed of should use <see cref="IndexReader.Leaves"/>.
    /// </para>
    /// </summary>
    /// <seealso cref="IndexReader.Leaves"/>
    protected internal abstract IReadOnlyList<IndexReader> SequentialSubReaders { get; }
    public override CompositeReaderContext Context
    {
        get
        {
            EnsureOpen();
            // lazy init without thread safety for perf reasons: Building the readerContext twice does not
            // hurt!
            if (readerContext == null)
            {
                if (Asserts.Enabled && !(SequentialSubReaders != null))
                    throw new InvalidOperationException("GetSequentialSubReaders()!=null");
                readerContext = CompositeReaderContext.Create(this);
            }

            return readerContext;
        }
    }
}
