using J2N;

namespace Lucene.Document;

public class DoubleDocValuesField : NumericDocValuesField
{
    /// <summary>
    /// Creates a new DocValues field with the specified 64-bit double value
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">64-bit double value</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null</exception>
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
