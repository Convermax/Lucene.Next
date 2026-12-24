namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// A tuple cursor over a <see cref="DictionaryColumn"/>. Yields <c>(docID, ordinal)</c> pairs.
/// Batch-local doc-ids are returned in non-decreasing order; the same doc-id may repeat for
/// multi-valued fields (e.g. SORTED_SET).
/// </para>
/// <para>
/// Each ordinal must be in <c>[0, column.dictionary().length)</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class OrdinalsTupleCursor
{
    /// <summary>
    /// <para>
    /// Advances to the next tuple and returns its batch-local doc-id, or <see cref="Lucene.Search.DocIdSetIterator.NO_MORE_DOCS"/> if exhausted.
    /// </para>
    /// <para>
    /// Returned doc-ids are batch-local (<c>0</c> to <c>numDocs - 1</c>) and are emitted in
    /// non-decreasing order. The same doc-id may be returned multiple times when a document has
    /// multiple values.
    /// </para>
    /// </summary>
    public abstract int NextDoc();
    /// <summary>
    /// <para>
    /// Returns the ordinal at the current cursor position. Only valid after a successful <see cref="NextDoc()"/> call that returned a value other than <see cref="Lucene.Search.DocIdSetIterator.NO_MORE_DOCS"/>.
    /// </para>
    /// <para>
    /// The returned value must be in <c>[0, dictionary.length)</c> where <c>dictionary</c> is the
    /// enclosing column's dictionary.
    /// </para>
    /// </summary>
    public abstract int OrdValue();
}
