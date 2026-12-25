using Lucene.Index;

namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// A single field's values across multiple documents in a <see cref="ColumnBatch"/>. A Column carries only
/// metadata (name, field type, and density); iteration is performed via cursors obtained from <see cref="LongColumn"/>, <see cref="BinaryColumn"/>, or <c>VectorColumn</c>.
/// </para>
/// <para>
/// Each call that requests a cursor returns a fresh cursor positioned at the first value, so
/// columns can be consumed multiple times (for example, once in the row-oriented pass for stored
/// fields and again in the column-oriented pass for doc values).
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class Column
{
    /// <summary>
    /// Whether a column has a value for every document in the batch. This is a contract the column
    /// asserts up-front so the indexing chain can pick the right code path without probing the data.
    /// </summary>
    public enum DensityEnum
    {
        /// <summary>
        /// The column has a value for every batch-local doc-id in <c>[0, numDocs)</c>, in order.
        /// </summary>
        Dense,
        /// <summary>
        /// The column may be missing values or have multiple values for some doc-ids.
        /// </summary>
        Sparse
    }

    private readonly string name;
    private readonly IIndexableFieldType fieldType;
    private readonly DensityEnum density;
    /// <summary>
    /// Creates a Column with the given field name, type, and density.
    /// </summary>
    /// <param name = "name">the field name</param>
    /// <param name = "fieldType">describes how this field should be indexed</param>
    /// <param name = "density">whether this column has a value for every document in the batch</param>
    protected Column(string name, IIndexableFieldType fieldType, DensityEnum density)
    {
        this.name = Objects.RequireNonNull(name, "field name must not be null");
        this.fieldType = Objects.RequireNonNull(fieldType, "field type must not be null");
        this.density = Objects.RequireNonNull(density, "density must not be null");
    }

    /// <summary>
    /// Returns the field name.
    /// </summary>
    public virtual string Name()
    {
        return name;
    }

    /// <summary>
    /// Returns the field type describing how this field is indexed.
    /// </summary>
    public virtual IIndexableFieldType FieldType()
    {
        return fieldType;
    }

    /// <summary>
    /// Returns the density of this column (whether every doc has a value).
    /// </summary>
    public virtual DensityEnum Density()
    {
        return density;
    }
}
