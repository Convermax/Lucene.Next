namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <see cref="string"/>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also have a <c>value</c> with a length set to 0.
/// </summary>
public class MutableValueStr : MutableValue
{
    public BytesRefBuilder Value = new BytesRefBuilder();
    public override object ToObject()
    {
        if (Asserts.Enabled && !(Exists || 0 == Value.Length))
            throw new InvalidOperationException("exists||0==value.Length()");
        return Exists ? Value.Get().Utf8ToString() : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueStr s = (MutableValueStr)source;
        Exists = s.Exists;
        Value.CopyBytes(s.Value);
    }

    public override MutableValue Duplicate()
    {
        MutableValueStr v = new MutableValueStr();
        v.Value.CopyBytes(Value);
        v.Exists = this.Exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || 0 == Value.Length))
            throw new InvalidOperationException("exists||0==value.Length()");
        MutableValueStr b = (MutableValueStr)other;
        return Value.Get().Equals(b.Value.Get()) && Exists == b.Exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || 0 == Value.Length))
            throw new InvalidOperationException("exists||0==value.Length()");
        MutableValueStr b = (MutableValueStr)other;
        int c = Value.Get().CompareTo(b.Value.Get());
        if (c != 0)
            return c;
        if (Exists == b.Exists)
            return 0;
        return Exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(Exists || 0 == Value.Length))
            throw new InvalidOperationException("exists||0==value.Length()");
        return Value.Get().GetHashCode();
    }
}
