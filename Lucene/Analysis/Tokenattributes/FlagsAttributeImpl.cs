using Lucene.Util;

namespace Lucene.Analysis.Tokenattributes;

public class FlagsAttributeImpl : AttributeImpl, Lucene.Analysis.Tokenattributes.FlagsAttribute
{
    private int flags = 0;
    /// <summary>
    /// Initialize this attribute with no bits set
    /// </summary>
    public FlagsAttributeImpl()
    {
    }

    public virtual int GetFlags()
    {
        return flags;
    }

    public virtual void SetFlags(int flags)
    {
        this.flags = flags;
    }

    public override void Clear()
    {
        flags = 0;
    }

    public override bool Equals(object other)
    {
        if (this == other)
        {
            return true;
        }

        if (other is FlagsAttributeImpl fai)
        {
            return fai.flags == flags;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return flags;
    }

    public override void CopyTo(AttributeImpl target)
    {
        Lucene.Analysis.Tokenattributes.FlagsAttribute t = (Lucene.Analysis.Tokenattributes.FlagsAttribute)(target);
        t.SetFlags(flags);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute), "flags", flags);
    }
}
