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
    public static readonly FieldType TYPE_NOT_STORED = new FieldType();
    /// <summary>
    /// Indexed, not tokenized, omits norms, indexes DOCS_ONLY, stored
    /// </summary>
    public static readonly FieldType TYPE_STORED = new FieldType();
    static StringField()
    {
        TYPE_NOT_STORED.SetOmitNorms(true);
        TYPE_NOT_STORED.SetIndexOptions(IndexOptions.DOCS);
        TYPE_NOT_STORED.SetTokenized(false);
        TYPE_NOT_STORED.Freeze();
        TYPE_STORED.SetOmitNorms(true);
        TYPE_STORED.SetIndexOptions(IndexOptions.DOCS);
        TYPE_STORED.SetStored(true);
        TYPE_STORED.SetTokenized(false);
        TYPE_STORED.Freeze();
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
    public StringField(string name, string value, Field.Store stored) : base(name, value, stored == Store.YES ? TYPE_STORED : TYPE_NOT_STORED)
    {
        binaryValue = new BytesRef(value);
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
    /// Creates a new binary StringField, indexing the provided binary (BytesRef) value as a single
    /// token.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">BytesRef value. The provided value is not cloned so you must not change it until
    ///     the document(s) holding it have been indexed.</param>
    /// <param name="stored">Store.YES if the content should also be stored</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public StringField(string name, BytesRef value, Field.Store stored) : base(name, value, stored == Store.YES ? TYPE_STORED : TYPE_NOT_STORED)
    {
        binaryValue = value;
        if (stored == Store.YES)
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
        return Lucene.Documents.InvertableType.BINARY;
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
