using Lucene.Util;

namespace Lucene.QueryParsers.Flexible.Spans;

public class UniqueFieldAttribute : AttributeImpl, IUniqueFieldAttribute
{
    private ICharSequence uniqueField;
    public UniqueFieldAttribute()
    {
        Clear();
    }

    public override void Clear()
    {
        this.uniqueField = CharBuffer.Wrap("");
    }

    public virtual void SetUniqueField(ICharSequence uniqueField)
    {
        this.uniqueField = uniqueField;
    }

    public virtual ICharSequence GetUniqueField()
    {
        return this.uniqueField;
    }

    public override void CopyTo(AttributeImpl target)
    {
        if (!(target is UniqueFieldAttribute))
        {
            throw new ArgumentException("cannot copy the values from attribute UniqueFieldAttribute to an instance of " + target.GetType().GetName());
        }

        UniqueFieldAttribute uniqueFieldAttr = (UniqueFieldAttribute)(target);
        uniqueFieldAttr.uniqueField = CharBuffer.Wrap(uniqueField.ToString());
    }

    public override bool Equals(object other)
    {
        if (other is UniqueFieldAttribute)
        {
            return ((UniqueFieldAttribute)(other)).uniqueField.Equals(this.uniqueField);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return this.uniqueField.GetHashCode();
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(IUniqueFieldAttribute), "uniqueField", uniqueField);
    }
}
