using Lucene.Documents;

namespace Lucene.Index;

/// <summary>
/// <para>
/// API for reading stored fields.
/// </para>
/// <para>
/// <b>NOTE</b>: This class is not thread-safe and should only be consumed in the thread where it
/// was acquired.
/// </para>
/// </summary>
public abstract class StoredFields
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected StoredFields()
    {
    }

    /// <summary>
    /// <para>
    /// Optional method: Give a hint to this <see cref="StoredFields"/> instance that the given document will
    /// be read in the near future. This typically delegates to <see cref="Lucene.Store.IndexInput.Prefetch"/> and is
    /// useful to parallelize I/O across multiple documents.
    /// </para>
    /// <para>
    /// NOTE: This API is expected to be called on a small enough set of doc IDs that they could all
    /// fit in the page cache. If you plan on retrieving a very large number of documents, it may be a
    /// good idea to perform calls to <see cref="Prefetch"/> and <see cref="GetDocument(int)"/> in batches instead of
    /// prefetching all documents up-front.
    /// </para>
    /// </summary>
    public virtual void Prefetch(int docID)
    {
    }

    // TODO: we need a separate StoredField, so that the
    // Document returned here contains that class not
    // IndexableField
    /// <summary>
    /// <para>
    /// Returns the stored fields of the <c>n</c>th <c>Document</c> in this
    /// index. This is just sugar for using <see cref="DocumentStoredFieldVisitor"/>.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> for performance reasons, this method does not check if the requested document
    /// is deleted, and therefore asking for a deleted document may yield unspecified results. Usually
    /// this is not required, however you can test if the doc is deleted by checking the <see cref="Lucene.Util.IBits"/>
    /// returned from <see cref="MultiBits.GetLiveDocs"/>.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> only the content of a field is returned, if that field was stored during
    /// indexing. Metadata like boost, omitNorm, IndexOptions, tokenized, etc., are not preserved.
    /// </para>
    /// </summary>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public Document GetDocument(int docID)
    {
        DocumentStoredFieldVisitor visitor = new DocumentStoredFieldVisitor();
        VisitDocument(docID, visitor);
        return visitor.Document;
    }

    /// <summary>
    /// Expert: visits the fields of a stored document, for custom processing/loading of each field. If
    /// you simply want to load all fields, use <see cref="GetDocument(int)"/>. If you want to load a subset,
    /// use <see cref="DocumentStoredFieldVisitor"/>.
    /// </summary>
    public abstract void VisitDocument(int docID, StoredFieldVisitor visitor);
    /// <summary>
    /// Like <see cref="GetDocument(int)"/> but only loads the specified fields. Note that this is simply sugar
    /// for <c>DocumentStoredFieldVisitor.DocumentStoredFieldVisitor(ISet)</c>.
    /// </summary>
    public Document GetDocument(int docID, ISet<string> fieldsToLoad)
    {
        DocumentStoredFieldVisitor visitor = new DocumentStoredFieldVisitor(fieldsToLoad);
        VisitDocument(docID, visitor);
        return visitor.Document;
    }
}
