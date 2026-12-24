using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="TypeAttribute"/>.
/// </summary>
public class TypeAttributeImpl : AttributeImpl, TypeAttribute
{
    private string type;
    /// <summary>
    /// Initialize this attribute with <see cref="TypeAttribute.DEFAULT_TYPE"/>
    /// </summary>
    public TypeAttributeImpl() : this(TypeAttribute.DEFAULT_TYPE)
    {
    }

    /// <summary>
    /// Initialize this attribute with <c>type</c>
    /// </summary>
    public TypeAttributeImpl(string type)
    {
        this.type = type;
    }

    public virtual string Type()
    {
        return type;
    }

    public virtual void SetType(string type)
    {
        this.type = type;
    }

    public override void Clear()
    {
        type = TypeAttribute.DEFAULT_TYPE;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is TypeAttributeImpl o)
        {
            return Objects.Equals(this.type, o.type);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return (type == null) ? 0 : type.GetHashCode();
    }

    public override void CopyTo(AttributeImpl target)
    {
        TypeAttribute t = (TypeAttribute)target;
        t.SetType(type);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(TypeAttribute), "type", type);
    }
}
