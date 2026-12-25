using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="ITypeAttribute"/>.
/// </summary>
public class TypeAttribute : AttributeImpl, ITypeAttribute
{
    private string type;
    /// <summary>
    /// Initialize this attribute with <see cref="ITypeAttribute.DEFAULT_TYPE"/>
    /// </summary>
    public TypeAttribute() : this(ITypeAttribute.DEFAULT_TYPE)
    {
    }

    /// <summary>
    /// Initialize this attribute with <c>type</c>
    /// </summary>
    public TypeAttribute(string type)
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
        type = ITypeAttribute.DEFAULT_TYPE;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is TypeAttribute o)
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
        ITypeAttribute t = (ITypeAttribute)target;
        t.SetType(type);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(ITypeAttribute), "type", type);
    }
}
