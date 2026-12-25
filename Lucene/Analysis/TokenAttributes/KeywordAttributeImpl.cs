using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="IKeywordAttribute"/>.
/// </summary>
public sealed class KeywordAttribute : AttributeImpl, IKeywordAttribute
{
    private bool keyword;
    /// <summary>
    /// Initialize this attribute with the keyword value as false.
    /// </summary>
    public KeywordAttribute()
    {
    }

    public override void Clear()
    {
        keyword = false;
    }

    public override void CopyTo(AttributeImpl target)
    {
        IKeywordAttribute attr = (IKeywordAttribute)target;
        attr.SetKeyword(keyword);
    }

    public override int GetHashCode()
    {
        return keyword ? 31 : 37;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (GetType() != obj.GetType())
            return false;
        KeywordAttribute other = (KeywordAttribute)obj;
        return keyword == other.keyword;
    }

    public bool IsKeyword()
    {
        return keyword;
    }

    public void SetKeyword(bool isKeyword)
    {
        keyword = isKeyword;
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(IKeywordAttribute), "keyword", keyword);
    }
}
