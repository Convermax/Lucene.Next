using Lucene.Index;
using Lucene.Util;
using static Lucene.Util.ByteBlockPool;

namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// A <see cref="Column"/> that provides string or binary values via a pre-defined term dictionary plus
/// per-doc ordinals into that dictionary. Used for SORTED and SORTED_SET doc values, for stored binary or
/// string fields, and for term inversion (tokenized or untokenized).
/// </para>
/// <para>
/// Iteration is performed via cursors. <c>Tuples()</c> is always available and yields <c>(docID, ordinal)</c> pairs. <c>Values()</c> is a bulk cursor over consecutive doc-ids; it must be
/// overridden when <c>Density()</c> is DENSE and is only consulted in
/// that case.
/// </para>
/// <para>
/// The caller supplies a fixed <c>List&lt;BytesRef&gt; dictionary</c> at construction. Per-doc
/// ordinals returned by cursors index into this dictionary.
/// </para>
/// <para>
/// Duplicate dictionary entries are permitted; two slots with the same bytes will both resolve to
/// the same Lucene-level ordinal. The dictionary may be in any order.
/// </para>
/// <para>
/// The dictionary list and the backing byte arrays of its entries must not be mutated after the
/// column is constructed.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class DictionaryColumn : Column
{
    private readonly IList<BytesRef> dictionary;
    /// <summary>
    /// Creates a DictionaryColumn.
    /// </summary>
    /// <param name="name">the field name</param>
    /// <param name="fieldType">describes how this field should be indexed</param>
    /// <param name="density">whether every batch-local doc-id has a value</param>
    /// <param name="dictionary">the term universe; entries must be non-null and no longer than <c>ByteBlockPool.BYTE_BLOCK_SIZE - 2</c>. Must contain at least one entry. Duplicate entries are
    ///     allowed but incur a minor per-batch cost.</param>
    protected DictionaryColumn(string name, IndexableFieldType fieldType, DensityEnum density, IList<BytesRef> dictionary) : base(name, fieldType, density)
    {
        Objects.RequireNonNull(dictionary, "dictionary must not be null");
        if (dictionary.IsEmpty())
        {
            throw new ArgumentException("DictionaryColumn \"" + name + "\": dictionary must not be empty");
        }

        for (int i = 0; i < dictionary.Count; i++)
        {
            BytesRef entry = dictionary[i];
            if (entry == null)
            {
                throw new ArgumentException("DictionaryColumn \"" + name + "\": dictionary entry at index " + i + " is null");
            }

            if (entry.length > (BYTE_BLOCK_SIZE - 2))
            {
                throw new ArgumentException("DictionaryColumn \"" + name + "\": dictionary entry at index " + i + " is too large, must be <= " + (BYTE_BLOCK_SIZE - 2));
            }
        }

        this.dictionary = dictionary;
    }

    /// <summary>
    /// Returns the term dictionary. The list is indexed by ordinal; cursors must produce values in
    /// <c>[0, dictionary().size())</c>.
    /// </summary>
    public IList<BytesRef> Dictionary()
    {
        return dictionary;
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch. Always available,
    /// regardless of <c>Density()</c>.
    /// </summary>
    public abstract OrdinalsTupleCursor Tuples();
    /// <summary>
    /// Returns a fresh dense cursor for doc-ids <c>[0, numDocs)</c>, producing exactly one ordinal
    /// per doc. Must be overridden when <c>Density()</c> is DENSE; the
    /// default implementation throws <see cref="NotSupportedException"/> and is never called for
    /// SPARSE columns.
    /// </summary>
    public virtual OrdinalsCursor Values()
    {
        throw new NotSupportedException("values() requires density() == DENSE for column \"" + Name() + "\"");
    }

    /// <summary>
    /// The stored-field type emitted for this column. The default is <c>Lucene.document.StoredValue.Type.BINARY</c>. Only <c>Lucene.document.StoredValue.Type.BINARY</c> and <c>Lucene.document.StoredValue.Type.STRING</c> are supported; subclasses may override to
    /// emit string stored values.
    /// </summary>
    public virtual StoredValue.Type StoredType()
    {
        return StoredValue.Type.BINARY;
    }
}
