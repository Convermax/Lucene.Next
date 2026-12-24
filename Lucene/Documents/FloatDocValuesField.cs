namespace Lucene.Documents;

/// <summary>
/// <para>
/// Syntactic sugar for encoding floats as NumericDocValues via <c>float.FloatToRawIntBits(float)</c>.
/// </para>
/// <para>
/// Per-document floating point values can be retrieved via <c>Lucene.Index.LeafReader.GetNumericDocValues(string)</c>.
/// </para>
/// <para>
/// <b>NOTE</b>: In most all cases this will be rather inefficient, requiring four bytes per
/// document. Consider encoding floating point values yourself with only as much precision as you
/// require.
/// </para>
/// </summary>
public class FloatDocValuesField : NumericDocValuesField
{
    /// <summary>
    /// Creates a new DocValues field with the specified 32-bit float value
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">32-bit float value</param>
    /// <exception cref="ArgumentException">if the field name is null</exception>
    public FloatDocValuesField(string name, float value) : base(name, FloatUtils.FloatToRawIntBits(value))
    {
    }

    public FloatDocValuesField(string name, float value, FieldType type) : base(name, FloatUtils.FloatToRawIntBits(value), type)
    {
    }

    public override void SetFloatValue(float value)
    {
        base.SetLongValue(FloatUtils.FloatToRawIntBits(value));
    }

    public override void SetLongValue(long value)
    {
        throw new ArgumentException("cannot change value type from Float to Long");
    }
}
