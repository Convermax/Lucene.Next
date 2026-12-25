namespace Lucene.Documents.Columns;

/// <summary>
/// A tuple cursor over a <see cref="Column"/> whose values are objects. Yields <c>(docID, value)</c>
/// pairs. Batch-local doc-ids are returned in non-decreasing order; the same doc-id may repeat for
/// multi-valued fields (e.g. SortedSet).
/// Single-valued columns (e.g. <c>VectorColumn</c>) emit each doc-id at most once.
/// </summary>
/// <typeparam name="T">the value type</typeparam>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class ObjectTupleCursor<T>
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
    /// Returns the value at the current cursor position. Only valid until the next call to <see cref="NextDoc()"/>, and only after a <c>nextDoc()</c> that returned a value other than <see cref="Lucene.Search.DocIdSetIterator.NoMoreDocs"/>.
    /// </summary>
    public abstract T Value { get; }
}
