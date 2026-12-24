using Lucene.Index;
using Lucene.Util;

namespace Lucene.Documents.Columns;

public abstract class BinaryColumn : Column
{
    /// <summary>
    /// Creates a BinaryColumn with the given field name, type, and density.
    /// </summary>
    protected BinaryColumn(string name, IndexableFieldType fieldType, DensityEnum density) : base(name, fieldType, density)
    {
    }

    /// <summary>
    /// The {@link Lucene.document.StoredValue.Type} to emit when this column is written to
    /// stored fields. The default is {@link Lucene.document.StoredValue.Type#BINARY}. Only
    /// {@link Lucene.document.StoredValue.Type#BINARY} and {@link
    /// Lucene.document.StoredValue.Type#STRING} are supported; numeric stored types require
    /// {@link LongColumn}.
    /// </summary>
    public virtual StoredValue.Type StoredType()
    {
        return StoredValue.Type.BINARY;
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch.
    /// </summary>
    public abstract ObjectTupleCursor<BytesRef> Tuples();
    /// <summary>
    /// Returns a fresh values cursor iterating dense binary values for doc-ids {@code [0, numDocs)}.
    /// Must be overridden when {@link Column#density()} is {@link Column.Density#DENSE DENSE}; the
    /// default implementation throws {@link UnsupportedOperationException} and is never called for
    /// {@link Column.Density#SPARSE SPARSE} columns.
    /// </summary>
    public virtual BytesRefValuesCursor Values()
    {
        throw new NotSupportedException("values() requires density() == DENSE for column \"" + Name() + "\"");
    }
}
