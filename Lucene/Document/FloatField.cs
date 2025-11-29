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
using System.Globalization;

namespace Lucene.Document;
public sealed class FloatField : Lucene.Document.Field
{
    private static readonly FieldType FIELD_TYPE = new FieldType();
    private static readonly FieldType FIELD_TYPE_STORED;
    static FloatField()
    {
        FIELD_TYPE.SetDimensions(1, sizeof(float));
        FIELD_TYPE.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        FIELD_TYPE.Freeze();
        FIELD_TYPE_STORED = new FieldType(FIELD_TYPE);
        FIELD_TYPE_STORED.SetStored(true);
        FIELD_TYPE_STORED.Freeze();
    }

    private readonly StoredValue storedValue;
    /// <summary>
    /// Creates a new FloatField, indexing the provided point, storing it as a DocValue, and optionally
    /// storing it as a stored field.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">the float value</param>
    /// <param name = "stored">whether to store the field</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public FloatField(string name, float value, Field.Store stored) : this(name, value, stored == Field.Store.YES ? FIELD_TYPE_STORED : FIELD_TYPE)
    {
        
    }
    public FloatField(string name, float value, FieldType type) : base(name, type)
    {
        fieldsData = (long)(NumericUtils.FloatToSortableInt(value));
        if (type.IsStored)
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
        byte[] encodedPoint = new byte[sizeof(float)];
        float value = GetValueAsFloat();
        FloatPoint.EncodeDimension(value, encodedPoint, 0);
        return new BytesRef(encodedPoint);
    }

    private float GetValueAsFloat()
    {
        return NumericUtils.SortableIntToFloat(NumericValue().IntValue());
    }

    public override StoredValue StoredValue()
    {
        return storedValue;
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + " <" + name + ':' + GetValueAsFloat().ToString("F1", CultureInfo.InvariantCulture) + '>';
    }

    public override void SetFloatValue(float value)
    {
        base.SetLongValue(NumericUtils.FloatToSortableInt(value));
        if (storedValue != null)
        {
            storedValue.SetFloatValue(value);
        }
    }

    public override void SetLongValue(long value)
    {
        throw new ArgumentException("cannot change value type from Float to Long");
    }

    /// <summary>
    /// Create a query for matching an exact float value.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "value">exact value</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, float value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// Create a range query for float values.
    /// 
    /// <p>You can have half-open ranges (which are in fact &lt;/&le; or &gt;/&ge; queries) by setting
    /// {@code lowerValue = float.NegativeInfinity} or {@code upperValue = float.PositiveInfinity}.
    /// 
    /// <p>Range comparisons are consistent with {@link Float#compareTo(Float)}.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "lowerValue">lower portion of the range (inclusive).</param>
    /// <param name = "upperValue">upper portion of the range (inclusive).</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null.</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, float lowerValue, float upperValue)
    {
        PointRangeQuery.CheckArgs(field, lowerValue, upperValue);
        return new IndexOrDocValuesQuery(FloatPoint.NewRangeQuery(field, lowerValue, upperValue), SortedNumericDocValuesField.NewSlowRangeQuery(field, NumericUtils.FloatToSortableInt(lowerValue), NumericUtils.FloatToSortableInt(upperValue)));
    }

    /// <summary>
    /// Create a query matching values in a supplied set
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "values">float values</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null.</exception>
    /// <returns>a query matching documents within this set.</returns>
    public static Query NewSetQuery(string field, params float[] values)
    {
        if (field == null)
        {
            throw new ArgumentException("field cannot be null");
        }

        long[] points = new long[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            points[i] = NumericUtils.FloatToSortableInt(values[i]);
        }

        return new IndexOrDocValuesQuery(FloatPoint.NewSetQuery(field, (float[])values.Clone()), SortedNumericDocValuesField.NewSlowSetQuery(field, points));
    }

    /// <summary>
    /// Create a new {@link SortField} for float values.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "reverse">true if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector)
    {
        return new SortedNumericSortField(field, SortField.Type.FLOAT, reverse, selector, null);
    }

    /// <summary>
    /// Create a new {@link SortField} for float values.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "reverse">true if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    /// <param name = "missingValue">a sort value to use for documents with no value in the field</param>
    public static SortField NewSortField(string field, bool reverse, SortedNumericSelector.Type selector, float missingValue)
    {
        return new SortedNumericSortField(field, SortField.Type.FLOAT, reverse, selector, missingValue);
    }
}