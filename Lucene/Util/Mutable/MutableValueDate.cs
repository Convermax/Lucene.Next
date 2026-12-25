namespace Lucene.Util.Mutable;

/// <summary>
/// <see cref="MutableValue"/> implementation of type <c>Date</c>.
/// </summary>
/// <seealso cref="MutableValueLong"/>
public class MutableValueDate : MutableValueLong
{
    public override object ToObject()
    {
        return Exists ? Value.AsMsDateTime() : null;
    }

    public override MutableValue Duplicate()
    {
        MutableValueDate v = new MutableValueDate();
        v.Value = this.Value;
        v.Exists = this.Exists;
        return v;
    }
}
