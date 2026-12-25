namespace Lucene.Documents.Columns;

/// <summary>
/// A column-oriented batch of documents for indexing. A Batch contains a collection of <see cref="Column"/>s, where each Column represents a single field across all documents in the batch.
/// Documents are identified by batch-local IDs from 0 (inclusive) to <c>NumDocs()</c> (exclusive).
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class ColumnBatch
{
    /// <summary>
    /// Returns the number of documents in this batch. All column doc-ids must be in the range [0,
    /// numDocs()).
    /// </summary>
    public abstract int NumDocs { get; }
    /// <summary>
    /// <para>
    /// Returns the columns in this batch. Each column covers one indexing feature (inversion, stored,
    /// doc values, points, or vectors) of a field across all documents in the batch.
    /// </para>
    /// <para>
    /// Multiple columns may share a field name to combine distinct features — for example, a stored
    /// <see cref="BinaryColumn"/> alongside a separate inverted column for the same field — but each feature
    /// must be carried by exactly one column. Multi-valued fields must use a single column whose tuple
    /// cursor emits multiple values per doc-id; a feature must not be split across columns.
    /// </para>
    /// </summary>
    public abstract IEnumerable<Column> Columns { get; }
}
