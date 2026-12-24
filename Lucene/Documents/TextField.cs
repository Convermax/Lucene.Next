using Lucene.Analysis;
using Lucene.Index;

namespace Lucene.Documents;

/// <summary>
/// A field that is indexed and tokenized, without term vectors. For example this would be used on a
/// 'body' field, that contains the bulk of a document's text.
/// </summary>
public sealed class TextField : Field
{
    /// <summary>
    /// Indexed, tokenized, not stored.
    /// </summary>
    public static readonly FieldType TYPE_NOT_STORED = new FieldType();
    /// <summary>
    /// Indexed, tokenized, stored.
    /// </summary>
    public static readonly FieldType TYPE_STORED = new FieldType();
    static TextField()
    {
        TYPE_NOT_STORED.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        TYPE_NOT_STORED.SetTokenized(true);
        TYPE_NOT_STORED.Freeze();
        TYPE_STORED.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        TYPE_STORED.SetTokenized(true);
        TYPE_STORED.SetStored(true);
        TYPE_STORED.Freeze();
    }

    private readonly StoredValue storedValue;
    /// <summary>
    /// Creates a new un-stored TextField with Reader value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="reader">reader value</param>
    /// <exception cref="ArgumentException">if the field name is null</exception>
    /// <exception cref="NullReferenceException">if the reader is null</exception>
    public TextField(string name, TextReader reader) : base(name, reader, TYPE_NOT_STORED)
    {
        storedValue = null;
    }

    /// <summary>
    /// Creates a new TextField with String value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">string value</param>
    /// <param name="store">Store.YES if the content should also be stored</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public TextField(string name, string value, Field.Store store) : base(name, value, store == Store.YES ? TYPE_STORED : TYPE_NOT_STORED)
    {
        if (store == Store.YES)
        {
            storedValue = new StoredValue(value);
        }
        else
        {
            storedValue = null;
        }
    }

    /// <summary>
    /// Creates a new un-stored TextField with TokenStream value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="stream">TokenStream value</param>
    /// <exception cref="ArgumentException">if the field name is null.</exception>
    /// <exception cref="NullReferenceException">if the tokenStream is null</exception>
    public TextField(string name, TokenStream stream) : base(name, stream, TYPE_NOT_STORED)
    {
        storedValue = null;
    }

    public override void SetStringValue(string value)
    {
        base.SetStringValue(value);
        if (storedValue != null)
        {
            storedValue.SetStringValue(value);
        }
    }

    public override StoredValue StoredValue()
    {
        return storedValue;
    }
}
