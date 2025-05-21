using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Document;
public class NumericDocValuesField : Org.Apache.Lucene.Document.Field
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
    /// Creates a new {@link NumericDocValuesField} with the specified 64-bit long value that also
    /// creates a {@link FieldType#docValuesSkipIndexType() skip index}.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">64-bit long value</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null</exception>
    public static NumericDocValuesField IndexedField(string name, long value)
    {
        return new NumericDocValuesField(name, value, INDEXED_TYPE);
    }

    /// <summary>
    /// Creates a new DocValues field with the specified 64-bit long value
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">64-bit long value</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null</exception>
    public NumericDocValuesField(string name, long value) : this(name, Long.ValueOf(value))
    {
    }

    /// <summary>
    /// Creates a new DocValues field with the specified 64-bit long value
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">64-bit long value or <code>null</code> if the existing fields value should be
    ///     removed on update</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null</exception>
    public NumericDocValuesField(string name, long value) : this(name, value, TYPE)
    {
    }

    private NumericDocValuesField(string name, long value, FieldType fieldType) : base(name, fieldType)
    {
        fieldsData = value;
    }

    /// <summary>
    /// Create a range query that matches all documents whose value is between {@code lowerValue} and
    /// {@code upperValue} included.
    /// 
    /// <p>You can have half-open ranges (which are in fact &lt;/&le; or &gt;/&ge; queries) by setting
    /// {@code lowerValue = long.MinValue} or {@code upperValue = long.MaxValue}.
    /// 
    /// <p>Ranges are inclusive. For exclusive ranges, pass {@code Math.addExact(lowerValue, 1)} or
    /// {@code Math.addExact(upperValue, -1)}.
    /// 
    /// <p><b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an {@link IndexOrDocValuesQuery}, alongside a range query that executes on points, such as
    /// {@link LongPoint#newRangeQuery}.
    /// </summary>
    /// <remarks>
    /// @seeIntField#newRangeQuery
    /// @seeLongField#newRangeQuery
    /// @seeFloatField#newRangeQuery
    /// @seeDoubleField#newRangeQuery
    /// </remarks>
    public static Query NewSlowRangeQuery(string field, long lowerValue, long upperValue)
    {
        return new SortedNumericDocValuesRangeQuery(field, lowerValue, upperValue);
    }

    /// <summary>
    /// Create a query matching any of the specified values.
    /// 
    /// <p><b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an {@link IndexOrDocValuesQuery}, alongside a set query that executes on points, such as
    /// {@link LongPoint#newSetQuery}.
    /// </summary>
    /// <remarks>
    /// @seeIntField#newSetQuery
    /// @seeLongField#newSetQuery
    /// @seeFloatField#newSetQuery
    /// @seeDoubleField#newSetQuery
    /// </remarks>
    public static Query NewSlowSetQuery(string field, params long[] values)
    {
        return new SortedNumericDocValuesSetQuery(field, values.Clone());
    }

    /// <summary>
    /// Create a query for matching an exact long value.
    /// 
    /// <p><b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an {@link IndexOrDocValuesQuery}, alongside a range query that executes on points, such as
    /// {@link LongPoint#newExactQuery}.
    /// </summary>
    /// <remarks>
    /// @seeIntField#newExactQuery
    /// @seeLongField#newExactQuery
    /// @seeFloatField#newExactQuery
    /// @seeDoubleField#newExactQuery
    /// </remarks>
    public static Query NewSlowExactQuery(string field, long value)
    {
        return NewSlowRangeQuery(field, value, value);
    }
}