using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="IFlagsAttribute"/>.
/// </summary>
public class FlagsAttribute : AttributeImpl, IFlagsAttribute
{
    private int flags = 0;
    /// <summary>
    /// Initialize this attribute with no bits set
    /// </summary>
    public FlagsAttribute()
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

        if (other is FlagsAttribute fai)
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
        IFlagsAttribute t = (IFlagsAttribute)target;
        t.SetFlags(flags);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(IFlagsAttribute), "flags", flags);
    }
}
