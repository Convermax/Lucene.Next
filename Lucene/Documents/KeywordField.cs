using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Field that indexes a per-document String or <see cref="BytesRef"/> into an inverted index for fast
/// filtering, stores values in a columnar fashion using <c>DocValuesType.SORTED_SET</c> doc values
/// for sorting and faceting, and optionally stores values as stored fields for top-hits retrieval.
/// This field does not support scoring: queries produce constant scores. If you need more
/// fine-grained control you can use <see cref="StringField"/>, <see cref="SortedDocValuesField"/> or <see cref="SortedSetDocValuesField"/>, and <see cref="StoredField"/>.
/// </para>
/// <para>
/// This field defines static factory methods for creating common query objects:
/// </para>
/// <list type="bullet">
/// <item><description><c>NewExactQuery</c> for matching a value.</description></item>
/// <item><description><c>NewSetQuery</c> for matching any of the values coming from a set.</description></item>
/// <item><description><c>NewSortField</c> for matching a value.</description></item>
/// </list>
/// </summary>
public class KeywordField : Field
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
    /// <param name="name">field name</param>
    /// <param name="value">the BytesRef value</param>
    /// <param name="stored">whether to store the field</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public KeywordField(string name, BytesRef value, Field.Store stored) : base(name, value, stored == Field.Store.YES ? FIELD_TYPE_STORED : FIELD_TYPE)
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
    /// <param name="name">field name</param>
    /// <param name="value">the BytesRef value</param>
    /// <param name="stored">whether to store the field</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public KeywordField(string name, string value, Field.Store stored) : base(name, value, stored == Field.Store.YES ? FIELD_TYPE_STORED : FIELD_TYPE)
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

    public override InvertableType? InvertableType()
    {
        return Lucene.Documents.InvertableType.BINARY;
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
    /// Create a query for matching an exact <see cref="BytesRef"/> value.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="value">exact value</param>
    /// <exception cref="NullReferenceException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, BytesRef value)
    {
        Objects.RequireNonNull(field, "field must not be null");
        Objects.RequireNonNull(value, "value must not be null");
        return new ConstantScoreQuery(new TermQuery(new Term(field, value)));
    }

    /// <summary>
    /// Create a query for matching an exact <see cref="string"/> value.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="value">exact value</param>
    /// <exception cref="NullReferenceException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, string value)
    {
        Objects.RequireNonNull(value, "value must not be null");
        return NewExactQuery(field, new BytesRef(value));
    }

    /// <summary>
    /// Create a query for matching any of a set of provided <see cref="BytesRef"/> values.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="values">the set of values to match</param>
    /// <exception cref="NullReferenceException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewSetQuery(string field, ICollection<BytesRef> values)
    {
        Objects.RequireNonNull(field, "field must not be null");
        Objects.RequireNonNull(values, "values must not be null");
        return TermInSetQuery.NewIndexOrDocValuesQuery(MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE, field, values);
    }

    /// <summary>
    /// Create a new <see cref="SortField"/> for <see cref="BytesRef"/> values.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="reverse">true if natural order should be reversed.</param>
    /// <param name="selector">custom selector type for choosing the sort value from the set.</param>
    public static SortField NewSortField(string field, bool reverse, SortedSetSelector.Type selector, object missingValue)
    {
        Objects.RequireNonNull(field, "field must not be null");
        Objects.RequireNonNull(selector, "selector must not be null");
        return new SortedSetSortField(field, reverse, selector, missingValue);
    }

    /// <summary>
    /// Create a new <see cref="SortField"/> for <see cref="BytesRef"/> values.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="reverse">true if natural order should be reversed.</param>
    /// <param name="selector">custom selector type for choosing the sort value from the set.</param>
    public static SortField NewSortField(string field, bool reverse, SortedSetSelector.Type selector)
    {
        Objects.RequireNonNull(field, "field must not be null");
        Objects.RequireNonNull(selector, "selector must not be null");
        return new SortedSetSortField(field, reverse, selector, null);
    }
}
