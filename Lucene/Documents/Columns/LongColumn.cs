using Lucene.Index;
using static Lucene.Documents.Columns.LongColumn.NumericKindEnum;

namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// A <see cref="Column"/> that provides long values. Used for NUMERIC and SORTED_NUMERIC doc values and for stored
/// numeric fields.
/// </para>
/// <para>
/// Iteration is performed via cursors. <c>Tuples()</c> is always available and yields <c>(docID, longValue)</c> pairs. <c>Values()</c> is a bulk cursor over consecutive doc-ids; it must
/// be overridden when <c>Density()</c> is DENSE and is only consulted
/// in that case.
/// </para>
/// <para>
/// <c>NumericKind()</c> marks how the long bits should be interpreted. Defaults to LONG; pass INT (low 32 bits, sign-extended), FLOAT (low 32 bits encoded via <c>Lucene.Util.NumericUtils.FloatToSortableInt</c>), or DOUBLE
/// (full 64 bits encoded via <c>Lucene.Util.NumericUtils.DoubleToSortableLong</c>) to
/// the constructor to select another interpretation. Callers are responsible for producing the
/// sortable encoding; doc values writes the long unchanged, points consumes it as sortable bytes,
/// and stored fields round-trips it back to <c>float</c>/<c>double</c> via <c>Lucene.Util.NumericUtils.SortableIntToFloat</c> / <c>Lucene.Util.NumericUtils.SortableLongToDouble</c>. The numeric kind drives the default
/// <c>StoredType()</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class LongColumn : Column
{
    /// <summary>
    /// The numeric interpretation of the column's long values.
    /// </summary>
    public enum NumericKindEnum
    {
        /// <summary>
        /// Type of integer values.
        /// </summary>
        INT,
        /// <summary>
        /// Type of long values.
        /// </summary>
        LONG,
        /// <summary>
        /// Type of float values.
        /// </summary>
        FLOAT,
        /// <summary>
        /// Type of double values.
        /// </summary>
        DOUBLE
    }

    private readonly NumericKindEnum numericKind;
    /// <summary>
    /// Creates a LongColumn with <c>NumericKind.LONG</c>.
    /// </summary>
    protected LongColumn(string name, IndexableFieldType fieldType, DensityEnum density) : this(name, fieldType, density, NumericKindEnum.LONG)
    {
    }

    /// <summary>
    /// Creates a LongColumn with the given numeric interpretation.
    /// </summary>
    protected LongColumn(string name, IndexableFieldType fieldType, DensityEnum density, NumericKindEnum numericKind) : base(name, fieldType, density)
    {
        this.numericKind = Objects.RequireNonNull(numericKind, "numericKind must not be null");
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch.
    /// </summary>
    public abstract LongTupleCursor Tuples();
    /// <summary>
    /// Returns a fresh values cursor iterating dense long values for doc-ids <c>[0, numDocs)</c>.
    /// Must be overridden when <see cref="Column.Density()"/> is DENSE; the
    /// default implementation throws <see cref="NotSupportedException"/> and is never called for
    /// SPARSE columns.
    /// </summary>
    public virtual LongValuesCursor Values()
    {
        throw new NotSupportedException("values() requires density() == DENSE for column \"" + Name() + "\"");
    }

    /// <summary>
    /// The numeric interpretation of the column's long values.
    /// </summary>
    public NumericKindEnum NumericKind()
    {
        return numericKind;
    }

    /// <summary>
    /// The stored-field variant emitted for this column. The default derives from <see cref="NumericKind()"/> — <c>INT→INTEGER</c>, <c>LONG→LONG</c>, <c>FLOAT→FLOAT</c>, <c>DOUBLE→DOUBLE</c> — so a caller that wants the natural numeric variant does not need to override
    /// this method. Only numeric <c>Lucene.document.StoredValue.Type</c> values are
    /// permitted; non-numeric stored data should use a <see cref="BinaryColumn"/>.
    /// </summary>
    public StoredValue.Type StoredType()
    {
        return numericKind switch
        {
            INT => StoredValue.Type.INTEGER,
            LONG => StoredValue.Type.LONG,
            FLOAT => StoredValue.Type.FLOAT,
            DOUBLE => StoredValue.Type.DOUBLE
        };
    }
}
