namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <see cref="string"/>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also have a <c>value</c> with a length set to 0.
/// </summary>
public class MutableValueStr : MutableValue
{
    public BytesRefBuilder value = new BytesRefBuilder();
    public override object ToObject()
    {
        if (Asserts.Enabled && !(exists || 0 == value.Length()))
            throw new InvalidOperationException("exists||0==value.Length()");
        return exists ? value.Get().Utf8ToString() : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueStr s = (MutableValueStr)source;
        exists = s.exists;
        value.CopyBytes(s.value);
    }

    public override MutableValue Duplicate()
    {
        MutableValueStr v = new MutableValueStr();
        v.value.CopyBytes(value);
        v.exists = this.exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0 == value.Length()))
            throw new InvalidOperationException("exists||0==value.Length()");
        MutableValueStr b = (MutableValueStr)other;
        return value.Get().Equals(b.value.Get()) && exists == b.exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0 == value.Length()))
            throw new InvalidOperationException("exists||0==value.Length()");
        MutableValueStr b = (MutableValueStr)other;
        int c = value.Get().CompareTo(b.value.Get());
        if (c != 0)
            return c;
        if (exists == b.exists)
            return 0;
        return exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(exists || 0 == value.Length()))
            throw new InvalidOperationException("exists||0==value.Length()");
        return value.Get().GetHashCode();
    }
}
