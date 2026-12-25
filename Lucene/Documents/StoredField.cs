using Lucene.Index;
// javadocs
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// A field whose value is stored so that <see cref="Lucene.Search.IndexSearcher.GetStoredFields"/> and <c>IndexReader.StoredFields</c> will return the field and its value.
/// </summary>
public class StoredField : Field
{
    /// <summary>
    /// Type for a stored-only field.
    /// </summary>
    public static readonly FieldType Type;
    static StoredField()
    {
        Type = new FieldType();
        Type.SetStored(true);
        Type.Freeze();
    }

    /// <summary>
    /// Expert: allows you to customize the <see cref="Lucene.Documents.FieldType"/>.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="type">custom <see cref="Lucene.Documents.FieldType"/> for this field</param>
    /// <exception cref="ArgumentException">if the field name or type is null.</exception>
    protected StoredField(string name, FieldType type) : base(name, type)
    {
    }

    /// <summary>
    /// <para>
    /// Expert: allows you to customize the <see cref="Lucene.Documents.FieldType"/>.
    /// </para>
    /// <para>
    /// NOTE: the provided byte[] is not copied so be sure not to change it until you're done with
    /// this field.
    /// </para>
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="bytes">byte array pointing to binary content (not copied)</param>
    /// <param name="type">custom <see cref="Lucene.Documents.FieldType"/> for this field</param>
    /// <exception cref="ArgumentException">if the field name, value or type is null.</exception>
    public StoredField(string name, BytesRef bytes, FieldType type) : base(name, bytes, type)
    {
    }

    /// <summary>
    /// <para>
    /// Create a stored-only field with the given binary value.
    /// </para>
    /// <para>
    /// NOTE: the provided byte[] is not copied so be sure not to change it until you're done with
    /// this field.
    /// </para>
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">byte array pointing to binary content (not copied)</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public StoredField(string name, byte[] value) : base(name, value, Type)
    {
    }

    /// <summary>
    /// <para>
    /// Create a stored-only field with the given binary value.
    /// </para>
    /// <para>
    /// NOTE: the provided byte[] is not copied so be sure not to change it until you're done with
    /// this field.
    /// </para>
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">byte array pointing to binary content (not copied)</param>
    /// <param name="offset">starting position of the byte array</param>
    /// <param name="length">valid length of the byte array</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public StoredField(string name, byte[] value, int offset, int length) : base(name, value, offset, length, Type)
    {
    }

    /// <summary>
    /// <para>
    /// Create a stored-only field with the given binary value.
    /// </para>
    /// <para>
    /// NOTE: the provided BytesRef is not copied so be sure not to change it until you're done with
    /// this field.
    /// </para>
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">BytesRef pointing to binary content (not copied)</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public StoredField(string name, BytesRef value) : base(name, value, Type)
    {
    }

    /// <summary>
    /// Create a stored-only field with the given data input value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">BytesRef pointing to binary content (not copied)</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public StoredField(string name, StoredFieldDataInput value) : base(name, Type)
    {
        if (value == null)
        {
            throw new ArgumentException("store field data input must not be null");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Create a stored-only field with the given string value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">string value</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public StoredField(string name, string value) : base(name, value, Type)
    {
    }

    /// <summary>
    /// Expert: allows you to customize the <see cref="Lucene.Documents.FieldType"/>.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">string value</param>
    /// <param name="type">custom <see cref="Lucene.Documents.FieldType"/> for this field</param>
    /// <exception cref="ArgumentException">if the field name, value or type is null.</exception>
    public StoredField(string name, string value, FieldType type) : base(name, value, type)
    {
    }

    /// <summary>
    /// Expert: allows you to customize the <see cref="Lucene.Documents.FieldType"/>.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">CharSequence value</param>
    /// <param name="type">custom <see cref="Lucene.Documents.FieldType"/> for this field</param>
    /// <exception cref="ArgumentException">if the field name, value or type is null.</exception>
    public StoredField(string name, ICharSequence value, FieldType type) : base(name, value, type)
    {
    }

    // TODO: not great but maybe not a big problem?
    /// <summary>
    /// Create a stored-only field with the given integer value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">integer value</param>
    /// <exception cref="ArgumentException">if the field name is null.</exception>
    public StoredField(string name, int value) : base(name, Type)
    {
        fieldsData = value;
    }

    /// <summary>
    /// Create a stored-only field with the given float value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">float value</param>
    /// <exception cref="ArgumentException">if the field name is null.</exception>
    public StoredField(string name, float value) : base(name, Type)
    {
        fieldsData = value;
    }

    /// <summary>
    /// Create a stored-only field with the given long value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">long value</param>
    /// <exception cref="ArgumentException">if the field name is null.</exception>
    public StoredField(string name, long value) : base(name, Type)
    {
        fieldsData = value;
    }

    /// <summary>
    /// Create a stored-only field with the given double value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">double value</param>
    /// <exception cref="ArgumentException">if the field name is null.</exception>
    public StoredField(string name, double value) : base(name, Type)
    {
        fieldsData = value;
    }
}
