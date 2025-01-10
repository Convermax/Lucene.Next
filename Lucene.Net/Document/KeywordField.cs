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
public class KeywordField : Lucene.Document.Field
{
    private static readonly FieldType FIELD_TYPE = new FieldType();
    private static readonly FieldType FIELD_TYPE_STORED;
    static KeywordField()
    {
        FIELD_TYPE.SetIndexOptions(IndexOptions.DOCS);
        FIELD_TYPE.SetOmitNorms(true);
        FIELD_TYPE.SetTokenized(false);
        FIELD_TYPE.SetDocValuesType(DocValuesType.SORTED_SET);
        FIELD_TYPE.Freeze();
        FIELD_TYPE_STORED = new FieldType(FIELD_TYPE);
        FIELD_TYPE_STORED.SetStored(true);
        FIELD_TYPE_STORED.Freeze();
    }

    private BytesRef binaryValue;
    private readonly StoredValue storedValue;
    /// <summary>
    /// Creates a new KeywordField.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">the BytesRef value</param>
    /// <param name = "stored">whether to store the field</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public KeywordField(string name, BytesRef value, Lucene.Document.Field.Store stored) : base(name, value, stored == Field.Store.YES ? FIELD_TYPE_STORED : FIELD_TYPE)
    {
        this.binaryValue = value;
        if (stored == Store.YES)
        {
            storedValue = new StoredValue(value);
        }
        else
        {
            storedValue = null;
        }
    }

    /// <summary>
    /// Creates a new KeywordField from a String value, by indexing its UTF-8 representation.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">the BytesRef value</param>
    /// <param name = "stored">whether to store the field</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public KeywordField(string name, string value, Lucene.Document.Field.Store stored) : base(name,CharBuffer.Wrap(value), stored == Field.Store.YES ? FIELD_TYPE_STORED : FIELD_TYPE)
    {
        this.binaryValue = new BytesRef(value);
        if (stored == Store.YES)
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
        return binaryValue;
    }

    public override InvertableType InvertableType()
    {
        return Lucene.Document.InvertableType.BINARY;
    }

    public override void SetStringValue(string value)
    {
        base.SetStringValue(value);
        binaryValue = new BytesRef(value);
        if (storedValue != null)
        {
            storedValue.SetStringValue(value);
        }
    }

    public override void SetBytesValue(BytesRef value)
    {
        base.SetBytesValue(value);
        binaryValue = value;
        if (storedValue != null)
        {
            storedValue.SetBinaryValue(value);
        }
    }

    public override StoredValue StoredValue()
    {
        return storedValue;
    }

    /// <summary>
    /// Create a query for matching an exact {@link BytesRef} value.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "value">exact value</param>
    /// <exception cref = "NullPointerException">if {@code field} is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, BytesRef value)
    {
        Objects.RequireNonNull(field, "field must not be null");
        Objects.RequireNonNull(value, "value must not be null");
        return new ConstantScoreQuery(new TermQuery(new Term(field, value)));
    }

    /// <summary>
    /// Create a query for matching an exact {@link String} value.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "value">exact value</param>
    /// <exception cref = "NullPointerException">if {@code field} is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, string value)
    {
        Objects.RequireNonNull(value, "value must not be null");
        return NewExactQuery(field, new BytesRef(value));
    }

    /// <summary>
    /// Create a query for matching any of a set of provided {@link BytesRef} values.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "values">the set of values to match</param>
    /// <exception cref = "NullPointerException">if {@code field} is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewSetQuery(string field, ICollection<BytesRef> values)
    {
        Objects.RequireNonNull(field, "field must not be null");
        Objects.RequireNonNull(values, "values must not be null");
        return TermInSetQuery.NewIndexOrDocValuesQuery(MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE, field, values);
    }

    /// <summary>
    /// Create a new {@link SortField} for {@link BytesRef} values.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "reverse">true if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    public static SortField NewSortField(string field, bool reverse, SortedSetSelector.Type selector, object missingValue)
    {
        Objects.RequireNonNull(field, "field must not be null");
        Objects.RequireNonNull(selector, "selector must not be null");
        return new SortedSetSortField(field, reverse, selector, missingValue);
    }

    /// <summary>
    /// Create a new {@link SortField} for {@link BytesRef} values.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "reverse">true if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    public static SortField NewSortField(string field, bool reverse, SortedSetSelector.Type selector)
    {
        Objects.RequireNonNull(field, "field must not be null");
        Objects.RequireNonNull(selector, "selector must not be null");
        return new SortedSetSortField(field, reverse, selector, null);
    }
}