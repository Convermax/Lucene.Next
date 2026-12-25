using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="ITermFrequencyAttribute"/>.
/// </summary>
public class TermFrequencyAttribute : AttributeImpl, ITermFrequencyAttribute
{
    private int termFrequency = 1;
    /// <summary>
    /// Initialize this attribute with term frequency of 1
    /// </summary>
    public TermFrequencyAttribute()
    {
    }

    public virtual int TermFrequency
    {
        get => termFrequency;
        set
        {
            if (value < 1)
            {
                throw new ArgumentException("Term frequency must be 1 or greater; got " + value);
            }

            this.termFrequency = value;
        }
    }

    public override void Clear()
    {
        this.termFrequency = 1;
    }

    public override void End()
    {
        this.termFrequency = 1;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is TermFrequencyAttribute _other)
        {
            return termFrequency == _other.termFrequency;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return termFrequency.GetHashCode();
    }

    public override void CopyTo(AttributeImpl target)
    {
        ITermFrequencyAttribute t = (ITermFrequencyAttribute)target;
        t.TermFrequency = termFrequency;
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(ITermFrequencyAttribute), "termFrequency", termFrequency);
    }
}
