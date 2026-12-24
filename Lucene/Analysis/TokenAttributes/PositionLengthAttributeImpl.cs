using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="PositionLengthAttribute"/>.
/// </summary>
public class PositionLengthAttributeImpl : AttributeImpl, PositionLengthAttribute
{
    private int positionLength = 1;
    /// <summary>
    /// Initializes this attribute with position length of 1.
    /// </summary>
    public PositionLengthAttributeImpl()
    {
    }

    public virtual void SetPositionLength(int positionLength)
    {
        if (positionLength < 1)
        {
            throw new ArgumentException("Position length must be 1 or greater; got " + positionLength);
        }

        this.positionLength = positionLength;
    }

    public virtual int GetPositionLength()
    {
        return positionLength;
    }

    public override void Clear()
    {
        this.positionLength = 1;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is PositionLengthAttributeImpl _other)
        {
            return positionLength == _other.positionLength;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return positionLength;
    }

    public override void CopyTo(AttributeImpl target)
    {
        PositionLengthAttribute t = (PositionLengthAttribute)target;
        t.SetPositionLength(positionLength);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(PositionLengthAttribute), "positionLength", positionLength);
    }
}
