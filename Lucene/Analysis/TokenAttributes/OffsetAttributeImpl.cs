using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="IOffsetAttribute"/>.
/// </summary>
public class OffsetAttribute : AttributeImpl, IOffsetAttribute
{
    private int startOffset;
    private int endOffset;
    /// <summary>
    /// Initialize this attribute with startOffset and endOffset of 0.
    /// </summary>
    public OffsetAttribute()
    {
    }

    public virtual int StartOffset()
    {
        return startOffset;
    }

    public virtual void SetOffset(int startOffset, int endOffset)
    {
        if (startOffset < 0 || endOffset < startOffset)
        {
            throw new ArgumentException("startOffset must be non-negative, and endOffset must be >= startOffset; got " + "startOffset=" + startOffset + ",endOffset=" + endOffset);
        }

        this.startOffset = startOffset;
        this.endOffset = endOffset;
    }

    public virtual int EndOffset()
    {
        return endOffset;
    }

    public override void Clear()
    {
        // TODO: we could use -1 as default here?  Then we can
        // assert in setOffset...
        startOffset = 0;
        endOffset = 0;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is OffsetAttribute o)
        {
            return o.startOffset == startOffset && o.endOffset == endOffset;
        }

        return false;
    }

    public override int GetHashCode()
    {
        int code = startOffset;
        code = code * 31 + endOffset;
        return code;
    }

    public override void CopyTo(AttributeImpl target)
    {
        IOffsetAttribute t = (IOffsetAttribute)target;
        t.SetOffset(startOffset, endOffset);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(IOffsetAttribute), "startOffset", startOffset);
        reflector(typeof(IOffsetAttribute), "endOffset", endOffset);
    }
}
