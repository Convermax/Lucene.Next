using Lucene.Util;

namespace Lucene.Analysis.Tokenattributes;

public class SentenceAttributeImpl : AttributeImpl, SentenceAttribute
{
    private int index = 0;
    /// <summary>
    /// Initialize this attribute to default
    /// </summary>
    public SentenceAttributeImpl()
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

        if (other is SentenceAttributeImpl sai)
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
        SentenceAttribute t = (SentenceAttribute)(target);
        t.SetSentenceIndex(index);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(SentenceAttribute), "sentences", index);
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
