using Lucene.Index;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// A field that is indexed but not tokenized: the entire String value is indexed as a single token.
/// For example this might be used for a 'country' field or an 'id' field. If you also need to sort
/// on this field, separately add a <see cref="SortedDocValuesField"/> to your document.
/// </summary>
public sealed class StringField : Field
{
    /// <summary>
    /// Indexed, not tokenized, omits norms, indexes DOCS_ONLY, not stored.
    /// </summary>
    public static readonly FieldType TypeNotStored = new FieldType();
    /// <summary>
    /// Indexed, not tokenized, omits norms, indexes DOCS_ONLY, stored
    /// </summary>
    public static readonly FieldType TypeStored = new FieldType();
    static StringField()
    {
        TypeNotStored.SetOmitNorms(true);
        TypeNotStored.SetIndexOptions(IndexOptions.Docs);
        TypeNotStored.SetTokenized(false);
        TypeNotStored.Freeze();
        TypeStored.SetOmitNorms(true);
        TypeStored.SetIndexOptions(IndexOptions.Docs);
        TypeStored.SetStored(true);
        TypeStored.SetTokenized(false);
        TypeStored.Freeze();
    }

    private BytesRef binaryValue;
    private readonly StoredValue storedValue;
    /// <summary>
    /// Creates a new textual StringField, indexing the provided String value as a single token.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">String value</param>
    /// <param name="stored">Store.YES if the content should also be stored</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public StringField(string name, string value, Field.Store stored) : base(name, value, stored == Store.Yes ? TypeStored : TypeNotStored)
    {
        binaryValue = new BytesRef(value);
        if (stored == Store.Yes)
        {
            storedValue = new StoredValue(value);
        }
        else
        {
            storedValue = null;
        }
    }

    /// <summary>
    /// Creates a new binary StringField, indexing the provided binary (BytesRef) value as a single
    /// token.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">BytesRef value. The provided value is not cloned so you must not change it until
    ///     the document(s) holding it have been indexed.</param>
    /// <param name="stored">Store.YES if the content should also be stored</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public StringField(string name, BytesRef value, Field.Store stored) : base(name, value, stored == Store.Yes ? TypeStored : TypeNotStored)
    {
        binaryValue = value;
        if (stored == Store.Yes)
        {
            storedValue = new StoredValue(value);
        }
        else
        {
            storedValue = null;
        }
    }

    public override InvertableType? InvertableType()
    {
        return Lucene.Documents.InvertableType.Binary;
    }

    public override BytesRef BinaryValue()
    {
        return binaryValue;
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
}
