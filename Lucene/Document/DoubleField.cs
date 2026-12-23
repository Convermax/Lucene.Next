using Lucene.Index;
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
public sealed class DoubleField : Lucene.Document.Field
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
    /// <param name = "name">field name</param>
    /// <param name = "value">the double value</param>
    /// <param name = "stored">whether to store the field</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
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
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "value">exact value</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, double value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// Create a range query for double values.
    /// 
    /// <p>You can have half-open ranges (which are in fact &lt;/&le; or &gt;/&ge; queries) by setting
    /// {@code lowerValue = double.NegativeInfinity} or {@code upperValue = double.PositiveInfinity}.
    /// 
    /// <p>Range comparisons are consistent with {@link Double#compareTo(Double)}.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "lowerValue">lower portion of the range (inclusive).</param>
    /// <param name = "upperValue">upper portion of the range (inclusive).</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null.</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, double lowerValue, double upperValue)
    {
        PointRangeQuery.CheckArgs(field, lowerValue, upperValue);
        return new IndexOrDocValuesQuery(DoublePoint.NewRangeQuery(field, lowerValue, upperValue), SortedNumericDocValuesField.NewSlowRangeQuery(field, NumericUtils.DoubleToSortableLong(lowerValue), NumericUtils.DoubleToSortableLong(upperValue)));
    }

    /// <summary>
    /// Create a query matching values in a supplied set
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "values">double values</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null.</exception>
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

        return new IndexOrDocValuesQuery(DoublePoint.NewSetQuery(field,(double[]) values.Clone()), SortedNumericDocValuesField.NewSlowSetQuery(field, points));
    }

    /// <summary>
    /// Create a new {@link SortField} for double values.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "reverse">true if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector)
    {
        return new SortedNumericSortField(field, SortField.Type.DOUBLE, reverse, selector, null);
    }

    /// <summary>
    /// Create a new {@link SortField} for double values.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "reverse">true if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    /// <param name = "missingValue">a sort value to use for documents with no value in the field</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector, double missingValue)
    {
        return new SortedNumericSortField(field, SortField.Type.DOUBLE, reverse, selector, missingValue);
    }
}