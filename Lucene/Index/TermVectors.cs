namespace Lucene.Index;

/// <summary>
/// <para>
/// API for reading term vectors.
/// </para>
/// <para>
/// <b>NOTE</b>: This class is not thread-safe and should only be consumed in the thread where it
/// was acquired.
/// </para>
/// </summary>
public abstract class TermVectors
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermVectors()
    {
    }

    /// <summary>
    /// <para>
    /// Optional method: Give a hint to this <see cref="TermVectors"/> instance that the given document will
    /// be read in the near future. This typically delegates to <see cref="Lucene.Store.IndexInput.Prefetch"/> and is
    /// useful to parallelize I/O across multiple documents.
    /// </para>
    /// <para>
    /// NOTE: This API is expected to be called on a small enough set of doc IDs that they could all
    /// fit in the page cache. If you plan on retrieving a very large number of documents, it may be a
    /// good idea to perform calls to <see cref="Prefetch"/> and <see cref="Get(int)"/> in batches instead of
    /// prefetching all documents up-front.
    /// </para>
    /// </summary>
    public virtual void Prefetch(int docID)
    {
    }

    /// <summary>
    /// <para>
    /// Returns term vectors for this document, or null if term vectors were not indexed.
    /// </para>
    /// <para>
    /// The returned Fields instance acts like a single-document inverted index (the docID will be
    /// 0). If offsets are available they are in an <see cref="Lucene.Analysis.TokenAttributes.IOffsetAttribute"/> available from the <see cref="PostingsEnum"/>.
    /// </para>
    /// </summary>
    public abstract Fields Get(int doc);
    /// <summary>
    /// <para>
    /// Retrieve term vector for this document and field, or null if term vectors were not indexed.
    /// </para>
    /// <para>
    /// The returned Terms instance acts like a single-document inverted index (the docID will be
    /// 0). If offsets are available they are in an <see cref="Lucene.Analysis.TokenAttributes.IOffsetAttribute"/> available from the <see cref="PostingsEnum"/>.
    /// </para>
    /// </summary>
    public Terms Get(int doc, string field)
    {
        Fields vectors = Get(doc);
        if (vectors == null)
        {
            return null;
        }

        return vectors.GetTerms(field);
    }

    /// <summary>
    /// Instance that never returns term vectors
    /// </summary>
    public static readonly TermVectors Empty = new AnonymousTermVectors();
    private sealed class AnonymousTermVectors : TermVectors
    {
        public override Fields Get(int doc)
        {
            return null;
        }
    }

    public Fields this[int doc]
    {
        get
        {
            return Get(doc);
        }
    }
}
