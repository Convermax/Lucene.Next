namespace Lucene.Documents;

/// <summary>
/// <para>
/// Syntactic sugar for encoding doubles as NumericDocValues via <c>double.DoubleToRawLongBits(double)</c>.
/// </para>
/// <para>
/// Per-document double values can be retrieved via <c>Lucene.Index.LeafReader.GetNumericDocValues(string)</c>.
/// </para>
/// <para>
/// <b>NOTE</b>: In most all cases this will be rather inefficient, requiring eight bytes per
/// document. Consider encoding double values yourself with only as much precision as you require.
/// </para>
/// </summary>
public class DoubleDocValuesField : NumericDocValuesField
{
    /// <summary>
    /// Creates a new DocValues field with the specified 64-bit double value
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">64-bit double value</param>
    /// <exception cref="ArgumentException">if the field name is null</exception>
    public DoubleDocValuesField(string name, double value) : base(name, DoubleUtils.DoubleToRawInt64Bits(value))
    {
    }

    public override void SetDoubleValue(double value)
    {
        base.SetLongValue(DoubleUtils.DoubleToRawInt64Bits(value));
    }

    public override void SetLongValue(long value)
    {
        throw new ArgumentException("cannot change value type from Double to Long");
    }
}
