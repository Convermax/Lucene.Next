namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <c>int</c>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also <c>value</c> set to <c>0</c> for proper operation.
/// </summary>
public class MutableValueInt : MutableValue
{
    public int value;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(exists || 0 == value))
            throw new InvalidOperationException("exists||0==value");
        return exists ? value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueInt s = (MutableValueInt)source;
        value = s.value;
        exists = s.exists;
    }

    public override MutableValue Duplicate()
    {
        MutableValueInt v = new MutableValueInt();
        v.value = this.value;
        v.exists = this.exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0 == value))
            throw new InvalidOperationException("exists||0==value");
        MutableValueInt b = (MutableValueInt)other;
        return value == b.value && exists == b.exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0 == value))
            throw new InvalidOperationException("exists||0==value");
        MutableValueInt b = (MutableValueInt)other;
        int ai = value;
        int bi = b.value;
        if (ai < bi)
            return -1;
        else if (ai > bi)
            return 1;
        if (exists == b.exists)
            return 0;
        return exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(exists || 0 == value))
            throw new InvalidOperationException("exists||0==value");
        // TODO: if used in HashMap, it already mixes the value... maybe use a straight value?
        return (value >> 8) + (value >> 16);
    }
}
