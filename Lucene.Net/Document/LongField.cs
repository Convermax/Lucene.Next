using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Search;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Document;
public sealed class LongField : Lucene.Document.Field
{
    private static readonly FieldType FIELD_TYPE = new FieldType();
    private static readonly FieldType FIELD_TYPE_STORED;
    static LongField()
    {
        FIELD_TYPE.SetDimensions(1, sizeof(long) );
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
    /// <param name = "name">field name</param>
    /// <param name = "value">the long value</param>
    /// <param name = "stored">whether to store the field</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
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
        var bytes = new byte[sizeof(long) ];
        NumericUtils.LongToSortableBytes((long)(fieldsData), bytes, 0);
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
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "value">exact value</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, long value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// Create a range query for long values.
    /// 
    /// <p>You can have half-open ranges (which are in fact &lt;/&le; or &gt;/&ge; queries) by setting
    /// {@code lowerValue = long.MinValue} or {@code upperValue = long.MaxValue}.
    /// 
    /// <p>Ranges are inclusive. For exclusive ranges, pass {@code Math.addExact(lowerValue, 1)} or
    /// {@code Math.addExact(upperValue, -1)}.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "lowerValue">lower portion of the range (inclusive).</param>
    /// <param name = "upperValue">upper portion of the range (inclusive).</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null.</exception>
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
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "values">long values</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null.</exception>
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
    /// Create a new {@link SortField} for long values.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "reverse">true if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector)
    {
        return new SortedNumericSortField(field, SortField.Type.LONG, reverse, selector, null);
    }

    /// <summary>
    /// Create a new {@link SortField} for long values.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "reverse">true if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    /// <param name = "missingValue">a sort value to use for documents with no value in the field</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector, long missingValue)
    {
        return new SortedNumericSortField(field, SortField.Type.LONG, reverse, selector, missingValue);
    }

    /// <summary>
    /// Returns a query that scores documents based on their distance to {@code origin}: {@code score =
    /// weight * pivotDistance / (pivotDistance + distance)}, ie. score is in the {@code [0, weight]}
    /// range, is equal to {@code weight} when the document's value is equal to {@code origin} and is
    /// equal to {@code weight/2} when the document's value is distant of {@code pivotDistance} from
    /// {@code origin}. In case of multi-valued fields, only the closest point to {@code origin} will
    /// be considered. This query is typically useful to boost results based on recency by adding this
    /// query to a {@link Occur#SHOULD} clause of a {@link BooleanQuery}.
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