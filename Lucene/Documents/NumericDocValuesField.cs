using Lucene.Index;
using Lucene.Search;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Field that stores a per-document <c>long</c> value for scoring, sorting or value retrieval.
/// Here's an example usage:
/// </para>
/// <code>
///   document.add(new NumericDocValuesField(name, 22L));
/// </code>
/// <para>
/// If you also need to store the value, you should add a separate <see cref="StoredField"/> instance.
/// </para>
/// </summary>
public class NumericDocValuesField : Field
{
    /// <summary>
    /// Type for numeric DocValues.
    /// </summary>
    public static readonly FieldType TYPE = new FieldType();
    private static readonly FieldType INDEXED_TYPE;
    static NumericDocValuesField()
    {
        TYPE.SetDocValuesType(DocValuesType.NUMERIC);
        TYPE.Freeze();
        INDEXED_TYPE = new FieldType(TYPE);
        INDEXED_TYPE.SetDocValuesSkipIndexType(DocValuesSkipIndexType.RANGE);
        INDEXED_TYPE.Freeze();
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Documents.NumericDocValuesField"/> with the specified 64-bit long value that also
    /// creates a <see cref="Lucene.Documents.FieldType.DocValuesSkipIndexType()">skip index</see>.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">64-bit long value</param>
    /// <exception cref="ArgumentException">if the field name is null</exception>
    public static NumericDocValuesField IndexedField(string name, long value)
    {
        return new NumericDocValuesField(name, value, INDEXED_TYPE);
    }

    /// <summary>
    /// Creates a new DocValues field with the specified 64-bit long value
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">64-bit long value</param>
    /// <exception cref="ArgumentException">if the field name is null</exception>
    public NumericDocValuesField(string name, long value) : this(name, (long?)value)
    {
    }

    /// <summary>
    /// Creates a new DocValues field with the specified 64-bit long value
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">64-bit long value or <c>null</c> if the existing fields value should be
    ///     removed on update</param>
    /// <exception cref="ArgumentException">if the field name is null</exception>
    public NumericDocValuesField(string name, long? value) : this(name, value, TYPE)
    {
    }

    public NumericDocValuesField(string name, long? value, FieldType fieldType) : base(name, fieldType)
    {
        fieldsData = value;
    }

    /// <summary>
    /// <para>
    /// Create a range query that matches all documents whose value is between <c>lowerValue</c> and
    /// <c>upperValue</c> included.
    /// </para>
    /// <para>
    /// You can have half-open ranges (which are in fact &lt;/≤ or &gt;/≥ queries) by setting
    /// <c>lowerValue = long.MinValue</c> or <c>upperValue = long.MaxValue</c>.
    /// </para>
    /// <para>
    /// Ranges are inclusive. For exclusive ranges, pass <c>Math.addExact(lowerValue, 1)</c> or
    /// <c>Math.addExact(upperValue, -1)</c>.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an <see cref="IndexOrDocValuesQuery"/>, alongside a range query that executes on points, such as
    /// <see cref="LongPoint.NewRangeQuery(string, long, long)"/>.
    /// </para>
    /// </summary>
    /// <seealso cref="IntField.NewRangeQuery"/>
    /// <seealso cref="LongField.NewRangeQuery"/>
    /// <seealso cref="FloatField.NewRangeQuery"/>
    /// <seealso cref="DoubleField.NewRangeQuery"/>
    public static Query NewSlowRangeQuery(string field, long lowerValue, long upperValue)
    {
        return new SortedNumericDocValuesRangeQuery(field, lowerValue, upperValue);
    }

    /// <summary>
    /// <para>
    /// Create a query matching any of the specified values.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an <see cref="IndexOrDocValuesQuery"/>, alongside a set query that executes on points, such as
    /// <see cref="LongPoint.NewSetQuery(string, long[])"/>.
    /// </para>
    /// </summary>
    /// <seealso cref="IntField.NewSetQuery"/>
    /// <seealso cref="LongField.NewSetQuery"/>
    /// <seealso cref="FloatField.NewSetQuery"/>
    /// <seealso cref="DoubleField.NewSetQuery"/>
    public static Query NewSlowSetQuery(string field, params long[] values)
    {
        return new SortedNumericDocValuesSetQuery(field, (long[])values.Clone());
    }

    /// <summary>
    /// <para>
    /// Create a query for matching an exact long value.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an <see cref="IndexOrDocValuesQuery"/>, alongside a range query that executes on points, such as
    /// <see cref="LongPoint.NewExactQuery"/>.
    /// </para>
    /// </summary>
    /// <seealso cref="IntField.NewExactQuery"/>
    /// <seealso cref="LongField.NewExactQuery"/>
    /// <seealso cref="FloatField.NewExactQuery"/>
    /// <seealso cref="DoubleField.NewExactQuery"/>
    public static Query NewSlowExactQuery(string field, long value)
    {
        return NewSlowRangeQuery(field, value, value);
    }
}
