namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <c>float</c>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also <c>value</c> set to <c>0.0F</c> for proper operation.
/// </summary>
public class MutableValueFloat : MutableValue
{
    public float value;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(exists || 0.0F == value))
            throw new InvalidOperationException("exists||0.0F==value");
        return exists ? value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueFloat s = (MutableValueFloat)source;
        value = s.value;
        exists = s.exists;
    }

    public override MutableValue Duplicate()
    {
        MutableValueFloat v = new MutableValueFloat();
        v.value = this.value;
        v.exists = this.exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0.0F == value))
            throw new InvalidOperationException("exists||0.0F==value");
        MutableValueFloat b = (MutableValueFloat)other;
        return value == b.value && exists == b.exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0.0F == value))
            throw new InvalidOperationException("exists||0.0F==value");
        MutableValueFloat b = (MutableValueFloat)other;
        int c = FloatUtils.Compare(value, b.value);
        if (c != 0)
            return c;
        if (exists == b.exists)
            return 0;
        return exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(exists || 0.0F == value))
            throw new InvalidOperationException("exists||0.0F==value");
        return FloatUtils.FloatToIntBits(value);
    }
}
