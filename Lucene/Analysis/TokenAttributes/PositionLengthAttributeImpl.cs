using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="IPositionLengthAttribute"/>.
/// </summary>
public class PositionLengthAttribute : AttributeImpl, IPositionLengthAttribute
{
    private int positionLength = 1;
    /// <summary>
    /// Initializes this attribute with position length of 1.
    /// </summary>
    public PositionLengthAttribute()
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

        if (other is PositionLengthAttribute _other)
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
        IPositionLengthAttribute t = (IPositionLengthAttribute)target;
        t.SetPositionLength(positionLength);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(IPositionLengthAttribute), "positionLength", positionLength);
    }
}
