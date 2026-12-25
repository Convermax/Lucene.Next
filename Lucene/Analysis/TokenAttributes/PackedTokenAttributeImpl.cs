using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of the common attributes used by Lucene:
///
/// <list type="bullet">
/// <item><description><see cref="ICharTermAttribute"/></description></item>
/// <item><description><see cref="ITypeAttribute"/></description></item>
/// <item><description><see cref="IPositionIncrementAttribute"/></description></item>
/// <item><description><see cref="IPositionLengthAttribute"/></description></item>
/// <item><description><see cref="IOffsetAttribute"/></description></item>
/// <item><description><see cref="ITermFrequencyAttribute"/></description></item>
/// </list>
/// </summary>
public class PackedTokenAttributeImpl : CharTermAttribute, ITypeAttribute, IPositionIncrementAttribute, IPositionLengthAttribute, IOffsetAttribute, ITermFrequencyAttribute
{
    private int startOffset, endOffset;
    private string type = ITypeAttribute.DEFAULT_TYPE;
    private int positionIncrement = 1;
    private int positionLength = 1;
    private int termFrequency = 1;
    /// <summary>
    /// Constructs the attribute implementation.
    /// </summary>
    public PackedTokenAttributeImpl()
    {
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    /// <seealso cref="IPositionIncrementAttribute"/>
    public virtual void SetPositionIncrement(int positionIncrement)
    {
        if (positionIncrement < 0)
        {
            throw new ArgumentException("Increment must be zero or greater: " + positionIncrement);
        }

        this.positionIncrement = positionIncrement;
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    /// <seealso cref="IPositionIncrementAttribute"/>
    public virtual int GetPositionIncrement()
    {
        return positionIncrement;
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    /// <seealso cref="IPositionLengthAttribute"/>
    public virtual void SetPositionLength(int positionLength)
    {
        if (positionLength < 1)
        {
            throw new ArgumentException("Position length must be 1 or greater: got " + positionLength);
        }

        this.positionLength = positionLength;
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    /// <seealso cref="IPositionLengthAttribute"/>
    public virtual int GetPositionLength()
    {
        return positionLength;
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    /// <seealso cref="IOffsetAttribute"/>
    public virtual int StartOffset()
    {
        return startOffset;
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    /// <seealso cref="IOffsetAttribute"/>
    public virtual int EndOffset()
    {
        return endOffset;
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    /// <seealso cref="IOffsetAttribute"/>
    public virtual void SetOffset(int startOffset, int endOffset)
    {
        if (startOffset < 0 || endOffset < startOffset)
        {
            throw new ArgumentException("startOffset must be non-negative, and endOffset must be >= startOffset; got " + "startOffset=" + startOffset + ",endOffset=" + endOffset);
        }

        this.startOffset = startOffset;
        this.endOffset = endOffset;
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    /// <seealso cref="ITypeAttribute"/>
    public virtual string Type()
    {
        return type;
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    /// <seealso cref="ITypeAttribute"/>
    public virtual void SetType(string type)
    {
        this.type = type;
    }

    public virtual void SetTermFrequency(int termFrequency)
    {
        if (termFrequency < 1)
        {
            throw new ArgumentException("Term frequency must be 1 or greater; got " + termFrequency);
        }

        this.termFrequency = termFrequency;
    }

    public virtual int GetTermFrequency()
    {
        return termFrequency;
    }

    /// <summary>
    /// Resets the attributes
    /// </summary>
    public override void Clear()
    {
        base.Clear();
        positionIncrement = positionLength = 1;
        termFrequency = 1;
        startOffset = endOffset = 0;
        type = ITypeAttribute.DEFAULT_TYPE;
    }

    /// <summary>
    /// Resets the attributes at end
    /// </summary>
    public override void End()
    {
        base.End();
        // super.end already calls this.clear, so we only set values that are different from clear:
        positionIncrement = 0;
    }

    public override PackedTokenAttributeImpl Clone()
    {
        return (PackedTokenAttributeImpl)base.Clone();
    }

    public override bool Equals(object obj)
    {
        if (obj == this)
            return true;
        if (obj is PackedTokenAttributeImpl other)
        {
            return (startOffset == other.startOffset && endOffset == other.endOffset && positionIncrement == other.positionIncrement && positionLength == other.positionLength && Objects.Equals(type, other.type) && termFrequency == other.termFrequency && base.Equals(obj));
        }
        else
        {
            return false;
        }
    }

    public override int GetHashCode()
    {
        int code = base.GetHashCode();
        code = code * 31 + startOffset;
        code = code * 31 + endOffset;
        code = code * 31 + positionIncrement;
        code = code * 31 + positionLength;
        if (type != null)
            code = code * 31 + type.GetHashCode();
        code = code * 31 + termFrequency;
        return code;
    }

    public override void CopyTo(AttributeImpl target)
    {
        if (target is PackedTokenAttributeImpl to)
        {
            to.CopyBuffer(Buffer, 0, Length());
            to.positionIncrement = positionIncrement;
            to.positionLength = positionLength;
            to.startOffset = startOffset;
            to.endOffset = endOffset;
            to.type = type;
            to.termFrequency = termFrequency;
        }
        else
        {
            base.CopyTo(target);
            ((IOffsetAttribute)target).SetOffset(startOffset, endOffset);
            ((IPositionIncrementAttribute)target).SetPositionIncrement(positionIncrement);
            ((IPositionLengthAttribute)target).SetPositionLength(positionLength);
            ((ITypeAttribute)target).SetType(type);
            ((ITermFrequencyAttribute)target).SetTermFrequency(termFrequency);
        }
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        base.ReflectWith(reflector);
        reflector(typeof(IOffsetAttribute), "startOffset", startOffset);
        reflector(typeof(IOffsetAttribute), "endOffset", endOffset);
        reflector(typeof(IPositionIncrementAttribute), "positionIncrement", positionIncrement);
        reflector(typeof(IPositionLengthAttribute), "positionLength", positionLength);
        reflector(typeof(ITypeAttribute), "type", type);
        reflector(typeof(ITermFrequencyAttribute), "termFrequency", termFrequency);
    }
}
