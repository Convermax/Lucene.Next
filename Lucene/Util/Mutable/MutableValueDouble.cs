namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <c>double</c>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also <c>value</c> set to <c>0.0D</c> for proper operation.
/// </summary>
public class MutableValueDouble : MutableValue
{
    public double value = 0.0D;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(exists || 0.0D == value))
            throw new InvalidOperationException("exists||0.0D==value");
        return exists ? value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueDouble s = (MutableValueDouble)source;
        value = s.value;
        exists = s.exists;
    }

    public override MutableValue Duplicate()
    {
        MutableValueDouble v = new MutableValueDouble();
        v.value = this.value;
        v.exists = this.exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0.0D == value))
            throw new InvalidOperationException("exists||0.0D==value");
        MutableValueDouble b = (MutableValueDouble)other;
        return value == b.value && exists == b.exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0.0D == value))
            throw new InvalidOperationException("exists||0.0D==value");
        MutableValueDouble b = (MutableValueDouble)other;
        int c = DoubleUtils.Compare(value, b.value);
        if (c != 0)
            return c;
        if (exists == b.exists)
            return 0;
        return exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(exists || 0.0D == value))
            throw new InvalidOperationException("exists||0.0D==value");
        long x = DoubleUtils.DoubleToInt64Bits(value);
        return (int)x + (int)(x >>> 32);
    }
}
