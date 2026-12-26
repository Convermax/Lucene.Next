using Lucene.Util;

namespace Lucene.QueryParsers.Flexible.Spans;

public class UniqueFieldAttribute : AttributeImpl, IUniqueFieldAttribute
{
    private string uniqueField;
    public UniqueFieldAttribute()
    {
        Clear();
    }

    public override void Clear()
    {
        this.uniqueField = "";
    }

    public virtual void SetUniqueField(string uniqueField)
    {
        this.uniqueField = uniqueField;
    }

    public virtual string GetUniqueField()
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
        uniqueFieldAttr.uniqueField = uniqueField;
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
