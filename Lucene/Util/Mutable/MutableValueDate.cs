using J2N;

namespace Lucene.Util.Mutable;

public class MutableValueDate : MutableValueLong
{
    public override object ToObject()
    {
        return exists ? value.AsMsDateTime() : null;
    }

    public override MutableValue Duplicate()
    {
        MutableValueDate v = new MutableValueDate();
        v.value = this.value;
        v.exists = this.exists;
        return v;
    }
}
