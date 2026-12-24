using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="PositionIncrementAttribute"/>.
/// </summary>
public class PositionIncrementAttributeImpl : AttributeImpl, PositionIncrementAttribute
{
    private int positionIncrement = 1;
    /// <summary>
    /// Initialize this attribute with position increment of 1
    /// </summary>
    public PositionIncrementAttributeImpl()
    {
    }

    public virtual void SetPositionIncrement(int positionIncrement)
    {
        if (positionIncrement < 0)
        {
            throw new ArgumentException("Position increment must be zero or greater; got " + positionIncrement);
        }

        this.positionIncrement = positionIncrement;
    }

    public virtual int GetPositionIncrement()
    {
        return positionIncrement;
    }

    public override void Clear()
    {
        this.positionIncrement = 1;
    }

    public override void End()
    {
        this.positionIncrement = 0;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is PositionIncrementAttributeImpl _other)
        {
            return positionIncrement == _other.positionIncrement;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return positionIncrement;
    }

    public override void CopyTo(AttributeImpl target)
    {
        PositionIncrementAttribute t = (PositionIncrementAttribute)target;
        t.SetPositionIncrement(positionIncrement);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(PositionIncrementAttribute), "positionIncrement", positionIncrement);
    }
}
