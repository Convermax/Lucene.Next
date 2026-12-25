namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <c>float</c>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also <c>value</c> set to <c>0.0F</c> for proper operation.
/// </summary>
public class MutableValueFloat : MutableValue
{
    public float Value;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(Exists || 0.0F == Value))
            throw new InvalidOperationException("exists||0.0F==value");
        return Exists ? Value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueFloat s = (MutableValueFloat)source;
        Value = s.Value;
        Exists = s.Exists;
    }

    public override MutableValue Duplicate()
    {
        MutableValueFloat v = new MutableValueFloat();
        v.Value = this.Value;
        v.Exists = this.Exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || 0.0F == Value))
            throw new InvalidOperationException("exists||0.0F==value");
        MutableValueFloat b = (MutableValueFloat)other;
        return Value == b.Value && Exists == b.Exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || 0.0F == Value))
            throw new InvalidOperationException("exists||0.0F==value");
        MutableValueFloat b = (MutableValueFloat)other;
        int c = FloatUtils.Compare(Value, b.Value);
        if (c != 0)
            return c;
        if (Exists == b.Exists)
            return 0;
        return Exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(Exists || 0.0F == Value))
            throw new InvalidOperationException("exists||0.0F==value");
        return FloatUtils.FloatToIntBits(Value);
    }
}
