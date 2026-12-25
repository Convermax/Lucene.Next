using Lucene.Index;

namespace Lucene.Documents.Columns;

/// <summary>
/// Java's <c>VectorColumn&lt;?&gt;</c>: a column of vectors of any type.
/// </summary>
public abstract class VectorColumn : Column
{
    /// <summary>
    /// Creates a VectorColumn with the given field name, type, and density.
    /// </summary>
    /// <exception cref="ArgumentException">if <c>fieldType.VectorDimension &lt;= 0</c></exception>
    private protected VectorColumn(string name, IIndexableFieldType fieldType, Density density) : base(name, fieldType, density)
    {
    }
}

/// <summary>
/// <para>
/// A <see cref="Column"/> that provides KNN vector values. Vector columns are vector-only: the field type
/// must declare <c>VectorDimension &gt; 0</c>, and must not also set doc values, points, stored, or
/// <c>indexOptions</c>. Vectors are single-valued, so the tuple cursor yields strictly increasing
/// batch-local doc-ids.
/// </para>
/// <para>
/// The type parameter <c>T</c> must match <c>IndexableFieldType.VectorEncoding</c>: <c>float[]</c> for FLOAT32, <c>short[]</c> (float16 bits) for FLOAT16, and <c>byte[]</c> for BYTE. A
/// mismatch is reported when values are consumed during indexing, as a <see cref="InvalidCastException"/>
/// or, when a dense cursor bulk-fills a writer-owned buffer, an <see cref="ArrayTypeMismatchException"/>.
/// </para>
/// <para>
/// DENSE indicates that every batch-local doc has a vector; SPARSE allows gaps. <see cref="GetTuples()"/> is always available and is used for
/// sparse columns. <see cref="Values"/> is a bulk cursor over consecutive doc-ids; it must be
/// overridden when <c>Density</c> is DENSE and is only consulted in
/// that case.
/// </para>
/// </summary>
/// <typeparam name="T">the vector array type: <c>float[]</c>, <c>short[]</c> or <c>byte[]</c></typeparam>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class VectorColumn<T> : VectorColumn
{
    /// <summary>
    /// Creates a VectorColumn with the given field name, type, and density.
    /// </summary>
    /// <exception cref="ArgumentException">if <c>fieldType.VectorDimension &lt;= 0</c></exception>
    protected VectorColumn(string name, IIndexableFieldType fieldType, Density density) : base(name, fieldType, density)
    {
        if (fieldType.VectorDimension <= 0)
        {
            throw new ArgumentException("VectorColumn \"" + name + "\" requires fieldType.vectorDimension() > 0; got " + fieldType.VectorDimension);
        }
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch.
    /// </summary>
    public abstract ObjectTupleCursor<T> GetTuples();

    /// <summary>
    /// Returns a fresh values cursor iterating dense vectors for doc-ids <c>[0, numDocs)</c>. Must be
    /// overridden when <see cref="Column.Density"/> is DENSE; the default
    /// implementation throws <see cref="NotSupportedException"/> and is never called for SPARSE columns.
    /// </summary>
    public virtual VectorValuesCursor<T> Values
    {
        get
        {
            throw new NotSupportedException("values() requires density() == DENSE for column \"" + Name + "\"");
        }
    }
}
