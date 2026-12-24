using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Field that stores a per-document <c>int</c> value for scoring, sorting or value retrieval
/// and index the field for fast range filters. If you need more fine-grained control you can use
/// <see cref="IntPoint"/>, <see cref="NumericDocValuesField"/> or <see cref="SortedNumericDocValuesField"/>, and
/// <see cref="StoredField"/>.
/// </para>
/// <para>
/// This field defines static factory methods for creating common queries:
/// </para>
/// <list type="bullet">
/// <item><description><c>NewExactQuery(string, int)</c> for matching an exact 1D point.</description></item>
/// <item><description><c>NewRangeQuery(string, int, int)</c> for matching a 1D range.</description></item>
/// <item><description><c>NewSetQuery(string, int[])</c> for matching a 1D set.</description></item>
/// </list>
/// </summary>
/// <seealso cref="PointValues"/>
public sealed class IntField : Field
{
    private static readonly FieldType FIELD_TYPE = new FieldType();
    private static readonly FieldType FIELD_TYPE_STORED;
    static IntField()
    {
        FIELD_TYPE.SetDimensions(1, sizeof(int));
        FIELD_TYPE.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        FIELD_TYPE.Freeze();
        FIELD_TYPE_STORED = new FieldType(FIELD_TYPE);
        FIELD_TYPE_STORED.SetStored(true);
        FIELD_TYPE_STORED.Freeze();
    }

    private readonly StoredValue storedValue;
    /// <summary>
    /// Creates a new IntField, indexing the provided point, storing it as a DocValue, and optionally
    /// storing it as a stored field.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">the int value</param>
    /// <param name="stored">whether to store the field</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public IntField(string name, int value, Field.Store stored) : base(name, stored == Field.Store.YES ? FIELD_TYPE_STORED : FIELD_TYPE)
    {
        fieldsData = value;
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
        var bytes = new byte[sizeof(int)];
        NumericUtils.IntToSortableBytes((int)fieldsData, bytes, 0);
        return new BytesRef(bytes);
    }

    public override StoredValue StoredValue()
    {
        return storedValue;
    }

    public override void SetIntValue(int value)
    {
        base.SetIntValue(value);
        if (storedValue != null)
        {
            storedValue.SetIntValue(value);
        }
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + " <" + name + ':' + fieldsData + '>';
    }

    /// <summary>
    /// Create a query for matching an exact integer value.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="value">exact value</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, int value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// <para>
    /// Create a range query for integer values.
    /// </para>
    /// <para>
    /// You can have half-open ranges (which are in fact &lt;/≤ or &gt;/≥ queries) by setting
    /// <c>lowerValue = int.MinValue</c> or <c>upperValue = int.MaxValue</c>.
    /// </para>
    /// <para>
    /// Ranges are inclusive. For exclusive ranges, pass <c>Math.addExact(lowerValue, 1)</c> or
    /// <c>Math.addExact(upperValue, -1)</c>.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="lowerValue">lower portion of the range (inclusive).</param>
    /// <param name="upperValue">upper portion of the range (inclusive).</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, int lowerValue, int upperValue)
    {
        PointRangeQuery.CheckArgs(field, lowerValue, upperValue);
        Query fallbackQuery = new IndexOrDocValuesQuery(IntPoint.NewRangeQuery(field, lowerValue, upperValue), SortedNumericDocValuesField.NewSlowRangeQuery(field, lowerValue, upperValue));
        return new IndexSortSortedNumericDocValuesRangeQuery(field, lowerValue, upperValue, fallbackQuery);
    }

    /// <summary>
    /// Create a query matching values in a supplied set
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="values">integer values</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents within this set.</returns>
    public static Query NewSetQuery(string field, params int[] values)
    {
        if (field == null)
        {
            throw new ArgumentException("field cannot be null");
        }

        long[] points = new long[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            points[i] = values[i];
        }

        return new IndexOrDocValuesQuery(IntPoint.NewSetQuery(field, (int[])values.Clone()), SortedNumericDocValuesField.NewSlowSetQuery(field, points));
    }

    /// <summary>
    /// Create a new <see cref="SortField"/> for int values.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="reverse">true if natural order should be reversed.</param>
    /// <param name="selector">custom selector type for choosing the sort value from the set.</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector)
    {
        return new SortedNumericSortField(field, SortField.Type.INT, reverse, selector, null);
    }

    /// <summary>
    /// Create a new <see cref="SortField"/> for int values.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="reverse">true if natural order should be reversed.</param>
    /// <param name="selector">custom selector type for choosing the sort value from the set.</param>
    /// <param name="missingValue">a sort value to use for documents with no value in the field</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector, int missingValue)
    {
        return new SortedNumericSortField(field, SortField.Type.INT, reverse, selector, missingValue);
    }
}
