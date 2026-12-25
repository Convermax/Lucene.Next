using Lucene.Index;
using Lucene.Util;

namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// A <see cref="Column"/> that provides variable-size binary values via a tuple cursor. Used for BINARY, SORTED, and SortedSet doc values, and for stored/indexed
/// binary or text fields. Values fed to points are passed through unchanged, so callers are
/// responsible for producing sort-encoded bytes of the correct total length.
/// </para>
/// <para>
/// Numeric doc values (NUMERIC / SortedNumeric) and 1-D numeric points (int
/// / long / float / double) are fed by <see cref="LongColumn"/> instead.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class BinaryColumn : Column
{
    /// <summary>
    /// Creates a BinaryColumn with the given field name, type, and density.
    /// </summary>
    protected BinaryColumn(string name, IIndexableFieldType fieldType, Density density) : base(name, fieldType, density)
    {
    }

    /// <summary>
    /// The <c>Lucene.document.StoredValue.Type</c> to emit when this column is written to
    /// stored fields. The default is <c>Lucene.document.StoredValue.Type.BINARY</c>. Only
    /// <c>Lucene.document.StoredValue.Type.BINARY</c> and <c>Lucene.document.StoredValue.Type.STRING</c> are supported; numeric stored types require
    /// <see cref="LongColumn"/>.
    /// </summary>
    public virtual StoredValueType StoredType => StoredValueType.Binary;

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch.
    /// </summary>
    public abstract ObjectTupleCursor<BytesRef> GetTuples();
    /// <summary>
    /// Returns a fresh values cursor iterating dense binary values for doc-ids <c>[0, numDocs)</c>.
    /// Must be overridden when <see cref="Column.Density"/> is DENSE; the
    /// default implementation throws <see cref="NotSupportedException"/> and is never called for
    /// SPARSE columns.
    /// </summary>
    public virtual BytesRefValuesCursor Values
    {
        get
        {
            throw new NotSupportedException("values() requires density() == DENSE for column \"" + Name + "\"");
        }
    }
}
