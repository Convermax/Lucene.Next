namespace Lucene.Documents.Columns;

public abstract class ObjectTupleCursor<T>
{
    /// <summary>
    /// Advances to the next tuple and returns its doc-id, or {@link DocIdSetIterator#NO_MORE_DOCS} if
    /// exhausted.
    ///
    /// <p>Returned doc-ids are batch-local (0 to {@code numDocs - 1}) and are emitted in
    /// non-decreasing order. The same doc-id may be returned multiple times when a document has
    /// multiple values.
    /// </summary>
    public abstract int NextDoc();
    /// <summary>
    /// Returns the value at the current cursor position. Only valid until the next call to {@link
    /// #nextDoc()}, and only after a {@code nextDoc()} that returned a value other than {@link
    /// DocIdSetIterator#NO_MORE_DOCS}.
    /// </summary>
    public abstract T Value();
}
