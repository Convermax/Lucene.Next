using Lucene.Index;

namespace Lucene.Documents.Columns;

/// <summary>
/// Java's {@code VectorColumn<?>}: a column of vectors of any type.
/// </summary>
public abstract class VectorColumn : Column
{
    private protected VectorColumn(string name, IndexableFieldType fieldType, DensityEnum density) : base(name, fieldType, density)
    {
    }
}

public abstract class VectorColumn<T> : VectorColumn
{
    /// <summary>
    /// Creates a VectorColumn with the given field name, type, and density.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if {@code fieldType.vectorDimension() <  =  0 } </exception>
    protected VectorColumn(string name, IndexableFieldType fieldType, DensityEnum density) : base(name, fieldType, density)
    {
        if (fieldType.VectorDimension() <= 0)
        {
            throw new ArgumentException("VectorColumn \"" + name + "\" requires fieldType.vectorDimension() > 0; got " + fieldType.VectorDimension());
        }
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch.
    /// </summary>
    public abstract ObjectTupleCursor<T> Tuples();

    /// <summary>
    /// Returns a fresh values cursor iterating dense vectors for doc-ids {@code [0, numDocs)}. Must be
    /// overridden when {@link Column#density()} is {@link Column.Density#DENSE DENSE}; the default
    /// implementation throws {@link UnsupportedOperationException} and is never called for {@link
    /// Column.Density#SPARSE SPARSE} columns.
    /// </summary>
    public virtual VectorValuesCursor<T> Values()
    {
        throw new NotSupportedException("values() requires density() == DENSE for column \"" + Name() + "\"");
    }
}
