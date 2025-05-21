using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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
public class SortedSetDocValuesField : Org.Apache.Lucene.Document.Field
{
    /// <summary>
    /// Type for sorted bytes DocValues
    /// </summary>
    public static readonly FieldType TYPE = new FieldType();
    private static readonly FieldType INDEXED_TYPE;
    static SortedSetDocValuesField()
    {
        TYPE.SetDocValuesType(DocValuesType.SORTED_SET);
        TYPE.Freeze();
        INDEXED_TYPE = new FieldType(TYPE);
        INDEXED_TYPE.SetDocValuesSkipIndexType(DocValuesSkipIndexType.RANGE);
        INDEXED_TYPE.Freeze();
    }

    /// <summary>
    /// Creates a new {@link SortedSetDocValuesField} with the specified 64-bit long value that also
    /// creates a {@link FieldType#docValuesSkipIndexType() skip index}.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "bytes">binary content</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null</exception>
    public static SortedSetDocValuesField IndexedField(string name, BytesRef bytes)
    {
        return new SortedSetDocValuesField(name, bytes, INDEXED_TYPE);
    }

    /// <summary>
    /// Create a new sorted DocValues field.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "bytes">binary content</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null</exception>
    public SortedSetDocValuesField(string name, BytesRef bytes) : this(name, bytes, TYPE)
    {
    }

    private SortedSetDocValuesField(string name, BytesRef bytes, FieldType fieldType) : base(name, fieldType)
    {
        fieldsData = bytes;
    }

    /// <summary>
    /// Create a range query that matches all documents whose value is between {@code lowerValue} and
    /// {@code upperValue}.
    /// 
    /// <p>This query also works with fields that have indexed {@link SortedDocValuesField}s.
    /// 
    /// <p><b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an {@link IndexOrDocValuesQuery}, alongside a range query that executes on points, such as
    /// {@link BinaryPoint#newRangeQuery}.
    /// </summary>
    public static Query NewSlowRangeQuery(string field, BytesRef lowerValue, BytesRef upperValue, bool lowerInclusive, bool upperInclusive)
    {
        return new SortedSetDocValuesRangeQuery(field, lowerValue, upperValue, lowerInclusive, upperInclusive);
    }

    /// <summary>
    /// Create a query for matching an exact {@link BytesRef} value.
    /// 
    /// <p>This query also works with fields that have indexed {@link SortedDocValuesField}s.
    /// 
    /// <p><b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an {@link IndexOrDocValuesQuery}, alongside a range query that executes on points, such as
    /// {@link BinaryPoint#newExactQuery}.
    /// </summary>
    public static Query NewSlowExactQuery(string field, BytesRef value)
    {
        return NewSlowRangeQuery(field, value, value, true, true);
    }

    /// <summary>
    /// Create a query matching any of the specified values.
    /// 
    /// <p>This query also works with fields that have indexed {@link SortedDocValuesField}s.
    /// 
    /// <p><b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an {@link IndexOrDocValuesQuery}, alongside a set query that executes on postings, such as
    /// {@link TermInSetQuery}.
    /// </summary>
    public static Query NewSlowSetQuery(string field, Collection<BytesRef> values)
    {
        return new TermInSetQuery(MultiTermQuery.DOC_VALUES_REWRITE, field, values);
    }
}