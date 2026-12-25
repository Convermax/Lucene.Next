namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <c>long</c>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also <c>value</c> set to <c>0L</c> for proper operation.
/// </summary>
public class MutableValueLong : MutableValue
{
    public long Value;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(Exists || 0L == Value))
            throw new InvalidOperationException("exists||0L==value");
        return Exists ? Value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueLong s = (MutableValueLong)source;
        Exists = s.Exists;
        Value = s.Value;
    }

    public override MutableValue Duplicate()
    {
        MutableValueLong v = new MutableValueLong();
        v.Value = this.Value;
        v.Exists = this.Exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || 0L == Value))
            throw new InvalidOperationException("exists||0L==value");
        MutableValueLong b = (MutableValueLong)other;
        return Value == b.Value && Exists == b.Exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || 0L == Value))
            throw new InvalidOperationException("exists||0L==value");
        MutableValueLong b = (MutableValueLong)other;
        long bv = b.Value;
        if (Value < bv)
            return -1;
        if (Value > bv)
            return 1;
        if (Exists == b.Exists)
            return 0;
        return Exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(Exists || 0L == Value))
            throw new InvalidOperationException("exists||0L==value");
        return (int)Value + (int)(Value >> 32);
    }
}
