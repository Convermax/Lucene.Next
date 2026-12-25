using Lucene.Index;

namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// A <see cref="Column"/> that provides long values. Used for NUMERIC and SortedNumeric doc values and for stored
/// numeric fields.
/// </para>
/// <para>
/// Iteration is performed via cursors. <c>GetTuples()</c> is always available and yields <c>(docID, longValue)</c> pairs. <c>Values</c> is a bulk cursor over consecutive doc-ids; it must
/// be overridden when <c>Density</c> is DENSE and is only consulted
/// in that case.
/// </para>
/// <para>
/// <c>NumericKind</c> marks how the long bits should be interpreted. Defaults to LONG; pass INT (low 32 bits, sign-extended), FLOAT (low 32 bits encoded via <c>Lucene.Util.NumericUtils.FloatToSortableInt</c>), or DOUBLE
/// (full 64 bits encoded via <c>Lucene.Util.NumericUtils.DoubleToSortableLong</c>) to
/// the constructor to select another interpretation. Callers are responsible for producing the
/// sortable encoding; doc values writes the long unchanged, points consumes it as sortable bytes,
/// and stored fields round-trips it back to <c>float</c>/<c>double</c> via <c>Lucene.Util.NumericUtils.SortableIntToFloat</c> / <c>Lucene.Util.NumericUtils.SortableLongToDouble</c>. The numeric kind drives the default
/// <c>StoredType</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class LongColumn : Column
{
    private readonly NumericKind numericKind;
    /// <summary>
    /// Creates a LongColumn with <c>NumericKind.LONG</c>.
    /// </summary>
    protected LongColumn(string name, IIndexableFieldType fieldType, Density density) : this(name, fieldType, density, NumericKind.Long)
    {
    }

    /// <summary>
    /// Creates a LongColumn with the given numeric interpretation.
    /// </summary>
    protected LongColumn(string name, IIndexableFieldType fieldType, Density density, NumericKind numericKind) : base(name, fieldType, density)
    {
        this.numericKind = Objects.RequireNonNull(numericKind, "numericKind must not be null");
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch.
    /// </summary>
    public abstract LongTupleCursor GetTuples();
    /// <summary>
    /// Returns a fresh values cursor iterating dense long values for doc-ids <c>[0, numDocs)</c>.
    /// Must be overridden when <see cref="Column.Density"/> is DENSE; the
    /// default implementation throws <see cref="NotSupportedException"/> and is never called for
    /// SPARSE columns.
    /// </summary>
    public virtual LongValuesCursor Values
    {
        get
        {
            throw new NotSupportedException("values() requires density() == DENSE for column \"" + Name + "\"");
        }
    }

    /// <summary>
    /// The numeric interpretation of the column's long values.
    /// </summary>
    public NumericKind NumericKind => numericKind;

    /// <summary>
    /// The stored-field variant emitted for this column. The default derives from <see cref="NumericKind"/> — <c>INT→INTEGER</c>, <c>LONG→LONG</c>, <c>FLOAT→FLOAT</c>, <c>DOUBLE→DOUBLE</c> — so a caller that wants the natural numeric variant does not need to override
    /// this method. Only numeric <c>Lucene.document.StoredValue.Type</c> values are
    /// permitted; non-numeric stored data should use a <see cref="BinaryColumn"/>.
    /// </summary>
    public StoredValueType StoredType => numericKind switch
    {
        NumericKind.Int => StoredValueType.Integer,
        NumericKind.Long => StoredValueType.Long,
        NumericKind.Float => StoredValueType.Float,
        NumericKind.Double => StoredValueType.Double
    };
}

/// <summary>
/// The numeric interpretation of the column's long values.
/// </summary>
public enum NumericKind
{
    /// <summary>
    /// Type of integer values.
    /// </summary>
    Int,
    /// <summary>
    /// Type of long values.
    /// </summary>
    Long,
    /// <summary>
    /// Type of float values.
    /// </summary>
    Float,
    /// <summary>
    /// Type of double values.
    /// </summary>
    Double
}
