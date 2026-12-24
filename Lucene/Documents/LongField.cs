using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Field that stores a per-document <c>long</c> value for scoring, sorting or value retrieval
/// and index the field for fast range filters. If you need more fine-grained control you can use
/// <see cref="LongPoint"/>, <see cref="NumericDocValuesField"/> or <see cref="SortedNumericDocValuesField"/>, and
/// <see cref="StoredField"/>.
/// </para>
/// <para>
/// This field defines static factory methods for creating common queries:
/// </para>
/// <list type="bullet">
/// <item><description><c>NewExactQuery(string, long)</c> for matching an exact 1D point.</description></item>
/// <item><description><c>NewRangeQuery(string, long, long)</c> for matching a 1D range.</description></item>
/// <item><description><c>NewSetQuery(string, long[])</c> for matching a 1D set.</description></item>
/// </list>
/// </summary>
/// <seealso cref="PointValues"/>
public sealed class LongField : Field
{
    private static readonly FieldType FIELD_TYPE = new FieldType();
    private static readonly FieldType FIELD_TYPE_STORED;
    static LongField()
    {
        FIELD_TYPE.SetDimensions(1, sizeof(long));
        FIELD_TYPE.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        FIELD_TYPE.Freeze();
        FIELD_TYPE_STORED = new FieldType(FIELD_TYPE);
        FIELD_TYPE_STORED.SetStored(true);
        FIELD_TYPE_STORED.Freeze();
    }

    private readonly StoredValue storedValue;
    /// <summary>
    /// Creates a new LongField, indexing the provided point, storing it as a DocValue, and optionally
    /// storing it as a stored field.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">the long value</param>
    /// <param name="stored">whether to store the field</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public LongField(string name, long value, Field.Store stored) : base(name, stored == Field.Store.YES ? FIELD_TYPE_STORED : FIELD_TYPE)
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
        var bytes = new byte[sizeof(long)];
        NumericUtils.LongToSortableBytes((long)fieldsData, bytes, 0);
        return new BytesRef(bytes);
    }

    public override StoredValue StoredValue()
    {
        return storedValue;
    }

    public override void SetLongValue(long value)
    {
        base.SetLongValue(value);
        if (storedValue != null)
        {
            storedValue.SetLongValue(value);
        }
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + " <" + name + ':' + fieldsData + '>';
    }

    /// <summary>
    /// Create a query for matching an exact long value.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="value">exact value</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, long value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// <para>
    /// Create a range query for long values.
    /// </para>
    /// <para>
    /// You can have half-open ranges (which are in fact &lt;/≤ or &gt;/≥ queries) by setting
    /// <c>lowerValue = long.MinValue</c> or <c>upperValue = long.MaxValue</c>.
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
    public static Query NewRangeQuery(string field, long lowerValue, long upperValue)
    {
        PointRangeQuery.CheckArgs(field, lowerValue, upperValue);
        Query fallbackQuery = new IndexOrDocValuesQuery(LongPoint.NewRangeQuery(field, lowerValue, upperValue), SortedNumericDocValuesField.NewSlowRangeQuery(field, lowerValue, upperValue));
        return new IndexSortSortedNumericDocValuesRangeQuery(field, lowerValue, upperValue, fallbackQuery);
    }

    /// <summary>
    /// Create a query matching values in a supplied set
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="values">long values</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents within this set.</returns>
    public static Query NewSetQuery(string field, params long[] values)
    {
        if (field == null)
        {
            throw new ArgumentException("field cannot be null");
        }

        long[] points = (long[])values.Clone();
        return new IndexOrDocValuesQuery(LongPoint.NewSetQuery(field, points), SortedNumericDocValuesField.NewSlowSetQuery(field, points));
    }

    /// <summary>
    /// Create a new <see cref="SortField"/> for long values.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="reverse">true if natural order should be reversed.</param>
    /// <param name="selector">custom selector type for choosing the sort value from the set.</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector)
    {
        return new SortedNumericSortField(field, SortField.Type.LONG, reverse, selector, null);
    }

    /// <summary>
    /// Create a new <see cref="SortField"/> for long values.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="reverse">true if natural order should be reversed.</param>
    /// <param name="selector">custom selector type for choosing the sort value from the set.</param>
    /// <param name="missingValue">a sort value to use for documents with no value in the field</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector, long missingValue)
    {
        return new SortedNumericSortField(field, SortField.Type.LONG, reverse, selector, missingValue);
    }

    /// <summary>
    /// Returns a query that scores documents based on their distance to <c>origin</c>: <c>score = weight * pivotDistance / (pivotDistance + distance)</c>, ie. score is in the <c>[0, weight]</c>
    /// range, is equal to <c>weight</c> when the document's value is equal to <c>origin</c> and is
    /// equal to <c>weight/2</c> when the document's value is distant of <c>pivotDistance</c> from
    /// <c>origin</c>. In case of multi-valued fields, only the closest point to <c>origin</c> will
    /// be considered. This query is typically useful to boost results based on recency by adding this
    /// query to a <see cref="Lucene.Search.BooleanClause.Occur.SHOULD"/> clause of a <see cref="BooleanQuery"/>.
    /// </summary>
    public static Query NewDistanceFeatureQuery(string field, float weight, long origin, long pivotDistance)
    {
        Query query = new LongDistanceFeatureQuery(field, origin, pivotDistance);
        if (weight != 1F)
        {
            query = new BoostQuery(query, weight);
        }

        return query;
    }
}
