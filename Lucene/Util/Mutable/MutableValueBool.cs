namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <c>boolean</c>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also <c>value</c> set to <c>false</c> for proper
/// operation.
/// </summary>
public class MutableValueBool : MutableValue
{
    public bool value;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(exists || (false == value)))
            throw new InvalidOperationException("exists||(false==value)");
        return exists ? value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueBool s = (MutableValueBool)source;
        value = s.value;
        exists = s.exists;
    }

    public override MutableValue Duplicate()
    {
        MutableValueBool v = new MutableValueBool();
        v.value = this.value;
        v.exists = this.exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(exists || (false == value)))
            throw new InvalidOperationException("exists||(false==value)");
        MutableValueBool b = (MutableValueBool)other;
        return value == b.value && exists == b.exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(exists || (false == value)))
            throw new InvalidOperationException("exists||(false==value)");
        MutableValueBool b = (MutableValueBool)other;
        if (value != b.value)
            return value ? 1 : -1;
        if (exists == b.exists)
            return 0;
        return exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(exists || (false == value)))
            throw new InvalidOperationException("exists||(false==value)");
        return value ? 2 : (exists ? 1 : 0);
    }
}
