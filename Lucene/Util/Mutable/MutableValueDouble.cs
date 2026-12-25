namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <c>double</c>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also <c>value</c> set to <c>0.0D</c> for proper operation.
/// </summary>
public class MutableValueDouble : MutableValue
{
    public double Value = 0.0D;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(Exists || 0.0D == Value))
            throw new InvalidOperationException("exists||0.0D==value");
        return Exists ? Value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueDouble s = (MutableValueDouble)source;
        Value = s.Value;
        Exists = s.Exists;
    }

    public override MutableValue Duplicate()
    {
        MutableValueDouble v = new MutableValueDouble();
        v.Value = this.Value;
        v.Exists = this.Exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || 0.0D == Value))
            throw new InvalidOperationException("exists||0.0D==value");
        MutableValueDouble b = (MutableValueDouble)other;
        return Value == b.Value && Exists == b.Exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || 0.0D == Value))
            throw new InvalidOperationException("exists||0.0D==value");
        MutableValueDouble b = (MutableValueDouble)other;
        int c = DoubleUtils.Compare(Value, b.Value);
        if (c != 0)
            return c;
        if (Exists == b.Exists)
            return 0;
        return Exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(Exists || 0.0D == Value))
            throw new InvalidOperationException("exists||0.0D==value");
        long x = DoubleUtils.DoubleToInt64Bits(Value);
        return (int)x + (int)(x >>> 32);
    }
}
