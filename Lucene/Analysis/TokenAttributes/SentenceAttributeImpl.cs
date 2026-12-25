using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// <para>
/// Default implementation of <see cref="ISentenceAttribute"/>.
/// </para>
/// <para>
/// The current implementation is coincidentally identical to <see cref="FlagsAttribute"/> It was
/// decided to keep it separate because this attribute will NOT be an implied bitmap. Also, this
/// class may hold other sentence specific data in the future.
/// </para>
/// </summary>
public class SentenceAttribute : AttributeImpl, ISentenceAttribute
{
    private int index = 0;
    /// <summary>
    /// Initialize this attribute to default
    /// </summary>
    public SentenceAttribute()
    {
    }

    public override void Clear()
    {
        index = 0;
    }

    public override bool Equals(object other)
    {
        if (this == other)
        {
            return true;
        }

        if (other is SentenceAttribute sai)
        {
            return sai.index == index;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return index;
    }

    public override void CopyTo(AttributeImpl target)
    {
        ISentenceAttribute t = (ISentenceAttribute)target;
        t.SetSentenceIndex(index);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(ISentenceAttribute), "sentences", index);
    }

    public virtual int GetSentenceIndex()
    {
        return index;
    }

    public virtual void SetSentenceIndex(int sentence)
    {
        this.index = sentence;
    }
}
