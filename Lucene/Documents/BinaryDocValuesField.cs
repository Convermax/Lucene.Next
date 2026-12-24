using Lucene.Index;
using Lucene.Util;

namespace Lucene.Documents;

public class BinaryDocValuesField : Lucene.Documents.Field
{
    /// <summary>
    /// Type for straight bytes DocValues.
    /// </summary>
    public static readonly FieldType TYPE = new FieldType();
    static BinaryDocValuesField()
    {
        TYPE.SetDocValuesType(DocValuesType.BINARY);
        TYPE.Freeze();
    }

    /// <summary>
    /// Create a new binary DocValues field.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">binary content</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null</exception>
    public BinaryDocValuesField(string name, BytesRef value) : base(name, TYPE)
    {
        fieldsData = value;
    }
}
