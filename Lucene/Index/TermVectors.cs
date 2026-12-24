namespace Lucene.Index;
public abstract class TermVectors
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermVectors()
    {
    }

    /// <summary>
    /// Optional method: Give a hint to this {@link TermVectors} instance that the given document will
    /// be read in the near future. This typically delegates to {@link IndexInput#prefetch} and is
    /// useful to parallelize I/O across multiple documents.
    /// 
    /// <p>NOTE: This API is expected to be called on a small enough set of doc IDs that they could all
    /// fit in the page cache. If you plan on retrieving a very large number of documents, it may be a
    /// good idea to perform calls to {@link #prefetch} and {@link #get} in batches instead of
    /// prefetching all documents up-front.
    /// </summary>
    public virtual void Prefetch(int docID)
    {
    }

    /// <summary>
    /// Returns term vectors for this document, or null if term vectors were not indexed.
    /// 
    /// <p>The returned Fields instance acts like a single-document inverted index (the docID will be
    /// 0). If offsets are available they are in an {@link OffsetAttribute} available from the {@link
    /// PostingsEnum}.
    /// </summary>
    public abstract Fields Get(int doc);
    /// <summary>
    /// Retrieve term vector for this document and field, or null if term vectors were not indexed.
    /// 
    /// <p>The returned Terms instance acts like a single-document inverted index (the docID will be
    /// 0). If offsets are available they are in an {@link OffsetAttribute} available from the {@link
    /// PostingsEnum}.
    /// </summary>
    public Terms Get(int doc, string field)
    {
        Fields vectors = Get(doc);
        if (vectors == null)
        {
            return null;
        }

        return vectors.Terms(field);
    }

    /// <summary>
    /// Instance that never returns term vectors
    /// </summary>
    public static readonly TermVectors EMPTY = new AnonymousTermVectors();
    private sealed class AnonymousTermVectors : TermVectors
    {
        public override Fields Get(int doc)
        {
            return null;
        }
    }

    public Lucene.Index.Fields this[int doc]
    {
        get
        {
            return Get(doc);
        }
    }
}