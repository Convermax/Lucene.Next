using Lucene.Documents;

namespace Lucene.Index;

public abstract class StoredFields
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected StoredFields()
    {
    }

    /// <summary>
    /// Optional method: Give a hint to this {@link StoredFields} instance that the given document will
    /// be read in the near future. This typically delegates to {@link IndexInput#prefetch} and is
    /// useful to parallelize I/O across multiple documents.
    ///
    /// <p>NOTE: This API is expected to be called on a small enough set of doc IDs that they could all
    /// fit in the page cache. If you plan on retrieving a very large number of documents, it may be a
    /// good idea to perform calls to {@link #prefetch} and {@link #document} in batches instead of
    /// prefetching all documents up-front.
    /// </summary>
    public virtual void Prefetch(int docID)
    {
    }

    /// <summary>
    /// Returns the stored fields of the <code>n</code><sup>th</sup> <code>Document</code> in this
    /// index. This is just sugar for using {@link DocumentStoredFieldVisitor}.
    ///
    /// <p><b>NOTE:</b> for performance reasons, this method does not check if the requested document
    /// is deleted, and therefore asking for a deleted document may yield unspecified results. Usually
    /// this is not required, however you can test if the doc is deleted by checking the {@link Bits}
    /// returned from {@link MultiBits#getLiveDocs}.
    ///
    /// <p><b>NOTE:</b> only the content of a field is returned, if that field was stored during
    /// indexing. Metadata like boost, omitNorm, IndexOptions, tokenized, etc., are not preserved.
    /// </summary>
    /// <exception cref = "CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
     // TODO: we need a separate StoredField, so that the
    // Document returned here contains that class not
    // IndexableField
    public Lucene.Documents.Document Document(int docID)
    {
        DocumentStoredFieldVisitor visitor = new DocumentStoredFieldVisitor();
        Document(docID, visitor);
        return visitor.GetDocument();
    }

    /// <summary>
    /// Expert: visits the fields of a stored document, for custom processing/loading of each field. If
    /// you simply want to load all fields, use {@link #document(int)}. If you want to load a subset,
    /// use {@link DocumentStoredFieldVisitor}.
    /// </summary>
    public abstract void Document(int docID, StoredFieldVisitor visitor);
    /// <summary>
    /// Like {@link #document(int)} but only loads the specified fields. Note that this is simply sugar
    /// for {@link DocumentStoredFieldVisitor#DocumentStoredFieldVisitor(Set)}.
    /// </summary>
    public Lucene.Documents.Document Document(int docID, ISet<string> fieldsToLoad)
    {
        DocumentStoredFieldVisitor visitor = new DocumentStoredFieldVisitor(fieldsToLoad);
        Document(docID, visitor);
        return visitor.GetDocument();
    }
}
