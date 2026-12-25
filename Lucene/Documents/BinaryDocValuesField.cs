using Lucene.Index;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Field that stores a per-document <see cref="BytesRef"/> value.
/// </para>
/// <para>
/// The values are stored directly with no sharing, which is a good fit when the fields don't
/// share (many) values, such as a title field. If values may be shared and sorted it's better to use
/// <see cref="SortedDocValuesField"/>. Here's an example usage:
/// </para>
/// <code>
///   document.add(new BinaryDocValuesField(name, new BytesRef("hello")));
/// </code>
/// <para>
/// If you also need to store the value, you should add a separate <see cref="StoredField"/> instance.
/// </para>
/// </summary>
/// <seealso cref="BinaryDocValues"/>
public class BinaryDocValuesField : Field
{
    /// <summary>
    /// Type for straight bytes DocValues.
    /// </summary>
    public static readonly FieldType Type = new FieldType();
    static BinaryDocValuesField()
    {
        Type.SetDocValuesType(DocValuesType.Binary);
        Type.Freeze();
    }

    /// <summary>
    /// Create a new binary DocValues field.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">binary content</param>
    /// <exception cref="ArgumentException">if the field name is null</exception>
    public BinaryDocValuesField(string name, BytesRef value) : base(name, Type)
    {
        fieldsData = value;
    }
}
