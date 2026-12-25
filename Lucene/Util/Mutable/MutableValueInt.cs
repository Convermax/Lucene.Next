namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <c>int</c>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also <c>value</c> set to <c>0</c> for proper operation.
/// </summary>
public class MutableValueInt : MutableValue
{
    public int Value;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(Exists || 0 == Value))
            throw new InvalidOperationException("exists||0==value");
        return Exists ? Value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueInt s = (MutableValueInt)source;
        Value = s.Value;
        Exists = s.Exists;
    }

    public override MutableValue Duplicate()
    {
        MutableValueInt v = new MutableValueInt();
        v.Value = this.Value;
        v.Exists = this.Exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || 0 == Value))
            throw new InvalidOperationException("exists||0==value");
        MutableValueInt b = (MutableValueInt)other;
        return Value == b.Value && Exists == b.Exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || 0 == Value))
            throw new InvalidOperationException("exists||0==value");
        MutableValueInt b = (MutableValueInt)other;
        int ai = Value;
        int bi = b.Value;
        if (ai < bi)
            return -1;
        else if (ai > bi)
            return 1;
        if (Exists == b.Exists)
            return 0;
        return Exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(Exists || 0 == Value))
            throw new InvalidOperationException("exists||0==value");
        // TODO: if used in HashMap, it already mixes the value... maybe use a straight value?
        return (Value >> 8) + (Value >> 16);
    }
}
