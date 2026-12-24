using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Field that stores a per-document <c>double</c> value for scoring, sorting or value
/// retrieval and index the field for fast range filters. If you need more fine-grained control you
/// can use <see cref="DoublePoint"/>, <see cref="DoubleDocValuesField"/> and <see cref="StoredField"/>.
/// </para>
/// <para>
/// This field defines static factory methods for creating common queries:
/// </para>
/// <list type="bullet">
/// <item><description><c>NewExactQuery(string, double)</c> for matching an exact 1D point.</description></item>
/// <item><description><c>NewRangeQuery(string, double, double)</c> for matching a 1D range.</description></item>
/// <item><description><c>NewSetQuery(string, double[])</c> for matching a 1D set.</description></item>
/// </list>
/// </summary>
/// <seealso cref="PointValues"/>
public sealed class DoubleField : Field
{
    private static readonly FieldType FIELD_TYPE = new FieldType();
    private static readonly FieldType FIELD_TYPE_STORED;
    static DoubleField()
    {
        FIELD_TYPE.SetDimensions(1, sizeof(double));
        FIELD_TYPE.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        FIELD_TYPE.Freeze();
        FIELD_TYPE_STORED = new FieldType(FIELD_TYPE);
        FIELD_TYPE_STORED.SetStored(true);
        FIELD_TYPE_STORED.Freeze();
    }

    private readonly StoredValue storedValue;
    /// <summary>
    /// Creates a new DoubleField, indexing the provided point, storing it as a DocValue, and
    /// optionally storing it as a stored field.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">the double value</param>
    /// <param name="stored">whether to store the field</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public DoubleField(string name, double value, Field.Store stored) : base(name, stored == Field.Store.YES ? FIELD_TYPE_STORED : FIELD_TYPE)
    {
        fieldsData = NumericUtils.DoubleToSortableLong(value);
        if (stored == Field.Store.YES)
        {
            storedValue = new StoredValue(value);
        }
        else
        {
            storedValue = null;
        }
    }

    public override BytesRef BinaryValue()
    {
        byte[] encodedPoint = new byte[sizeof(double)];
        double value = GetValueAsDouble();
        DoublePoint.EncodeDimension(value, encodedPoint, 0);
        return new BytesRef(encodedPoint);
    }

    private double GetValueAsDouble()
    {
        return NumericUtils.SortableLongToDouble(NumericValue().LongValue());
    }

    public override StoredValue StoredValue()
    {
        return storedValue;
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + " <" + name + ':' + JavaText.Format(GetValueAsDouble()) + '>';
    }

    public override void SetDoubleValue(double value)
    {
        base.SetLongValue(NumericUtils.DoubleToSortableLong(value));
        if (storedValue != null)
        {
            storedValue.SetDoubleValue(value);
        }
    }

    public override void SetLongValue(long value)
    {
        throw new ArgumentException("cannot change value type from Double to Long");
    }

    /// <summary>
    /// Create a query for matching an exact double value.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="value">exact value</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, double value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// <para>
    /// Create a range query for double values.
    /// </para>
    /// <para>
    /// You can have half-open ranges (which are in fact &lt;/≤ or &gt;/≥ queries) by setting
    /// <c>lowerValue = double.NegativeInfinity</c> or <c>upperValue = double.PositiveInfinity</c>.
    /// </para>
    /// <para>
    /// Range comparisons are consistent with <c>double.CompareTo(double)</c>.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="lowerValue">lower portion of the range (inclusive).</param>
    /// <param name="upperValue">upper portion of the range (inclusive).</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, double lowerValue, double upperValue)
    {
        PointRangeQuery.CheckArgs(field, lowerValue, upperValue);
        return new IndexOrDocValuesQuery(DoublePoint.NewRangeQuery(field, lowerValue, upperValue), SortedNumericDocValuesField.NewSlowRangeQuery(field, NumericUtils.DoubleToSortableLong(lowerValue), NumericUtils.DoubleToSortableLong(upperValue)));
    }

    /// <summary>
    /// Create a query matching values in a supplied set
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="values">double values</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents within this set.</returns>
    public static Query NewSetQuery(string field, params double[] values)
    {
        if (field == null)
        {
            throw new ArgumentException("field cannot be null");
        }

        long[] points = new long[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            points[i] = NumericUtils.DoubleToSortableLong(values[i]);
        }

        return new IndexOrDocValuesQuery(DoublePoint.NewSetQuery(field, (double[])values.Clone()), SortedNumericDocValuesField.NewSlowSetQuery(field, points));
    }

    /// <summary>
    /// Create a new <see cref="SortField"/> for double values.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="reverse">true if natural order should be reversed.</param>
    /// <param name="selector">custom selector type for choosing the sort value from the set.</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector)
    {
        return new SortedNumericSortField(field, SortField.Type.DOUBLE, reverse, selector, null);
    }

    /// <summary>
    /// Create a new <see cref="SortField"/> for double values.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="reverse">true if natural order should be reversed.</param>
    /// <param name="selector">custom selector type for choosing the sort value from the set.</param>
    /// <param name="missingValue">a sort value to use for documents with no value in the field</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector, double missingValue)
    {
        return new SortedNumericSortField(field, SortField.Type.DOUBLE, reverse, selector, missingValue);
    }
}
