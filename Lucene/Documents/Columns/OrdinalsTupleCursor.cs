namespace Lucene.Documents.Columns;

public abstract class OrdinalsTupleCursor
{
    /// <summary>
    /// Advances to the next tuple and returns its batch-local doc-id, or {@link
    /// DocIdSetIterator#NO_MORE_DOCS} if exhausted.
    ///
    /// <p>Returned doc-ids are batch-local ({@code 0} to {@code numDocs - 1}) and are emitted in
    /// non-decreasing order. The same doc-id may be returned multiple times when a document has
    /// multiple values.
    /// </summary>
    public abstract int NextDoc();
    /// <summary>
    /// Returns the ordinal at the current cursor position. Only valid after a successful {@link
    /// #nextDoc()} call that returned a value other than {@link DocIdSetIterator#NO_MORE_DOCS}.
    ///
    /// <p>The returned value must be in {@code [0, dictionary.length)} where {@code dictionary} is the
    /// enclosing column's dictionary.
    /// </summary>
    public abstract int OrdValue();
}
