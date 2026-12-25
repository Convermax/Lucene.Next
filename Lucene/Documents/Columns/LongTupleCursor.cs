namespace Lucene.Documents.Columns;

/// <summary>
/// A tuple cursor over a <see cref="LongColumn"/>. Yields <c>(docID, longValue)</c> pairs. Batch-local
/// doc-ids are returned in non-decreasing order; the same doc-id may repeat for multi-valued fields
/// (e.g. SortedNumeric).
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class LongTupleCursor
{
    /// <summary>
    /// <para>
    /// Advances to the next tuple and returns its doc-id, or <see cref="Lucene.Search.DocIdSetIterator.NoMoreDocs"/> if
    /// exhausted.
    /// </para>
    /// <para>
    /// Returned doc-ids are batch-local (0 to <c>numDocs - 1</c>) and are emitted in
    /// non-decreasing order. The same doc-id may be returned multiple times when a document has
    /// multiple values.
    /// </para>
    /// </summary>
    public abstract int NextDoc();
    /// <summary>
    /// Returns the value at the current cursor position. Only valid after a successful <see cref="NextDoc()"/> call that returned a value other than <see cref="Lucene.Search.DocIdSetIterator.NoMoreDocs"/>.
    /// </summary>
    public abstract long LongValue { get; }
}
