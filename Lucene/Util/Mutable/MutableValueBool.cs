namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <c>boolean</c>. When mutating instances of this
/// object, the caller is responsible for ensuring that any instance where <c>exists</c> is set
/// to <c>false</c> must also <c>value</c> set to <c>false</c> for proper
/// operation.
/// </summary>
public class MutableValueBool : MutableValue
{
    public bool Value;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(Exists || (false == Value)))
            throw new InvalidOperationException("exists||(false==value)");
        return Exists ? Value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueBool s = (MutableValueBool)source;
        Value = s.Value;
        Exists = s.Exists;
    }

    public override MutableValue Duplicate()
    {
        MutableValueBool v = new MutableValueBool();
        v.Value = this.Value;
        v.Exists = this.Exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || (false == Value)))
            throw new InvalidOperationException("exists||(false==value)");
        MutableValueBool b = (MutableValueBool)other;
        return Value == b.Value && Exists == b.Exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(Exists || (false == Value)))
            throw new InvalidOperationException("exists||(false==value)");
        MutableValueBool b = (MutableValueBool)other;
        if (Value != b.Value)
            return Value ? 1 : -1;
        if (Exists == b.Exists)
            return 0;
        return Exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(Exists || (false == Value)))
            throw new InvalidOperationException("exists||(false==value)");
        return Value ? 2 : (Exists ? 1 : 0);
    }
}
