namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <c>long</c>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also <c>value</c> set to <c>0L</c> for proper operation.
/// </summary>
public class MutableValueLong : MutableValue
{
    public long value;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(exists || 0L == value))
            throw new InvalidOperationException("exists||0L==value");
        return exists ? value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueLong s = (MutableValueLong)source;
        exists = s.exists;
        value = s.value;
    }

    public override MutableValue Duplicate()
    {
        MutableValueLong v = new MutableValueLong();
        v.value = this.value;
        v.exists = this.exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0L == value))
            throw new InvalidOperationException("exists||0L==value");
        MutableValueLong b = (MutableValueLong)other;
        return value == b.value && exists == b.exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0L == value))
            throw new InvalidOperationException("exists||0L==value");
        MutableValueLong b = (MutableValueLong)other;
        long bv = b.value;
        if (value < bv)
            return -1;
        if (value > bv)
            return 1;
        if (exists == b.exists)
            return 0;
        return exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(exists || 0L == value))
            throw new InvalidOperationException("exists||0L==value");
        return (int)value + (int)(value >> 32);
    }
}
