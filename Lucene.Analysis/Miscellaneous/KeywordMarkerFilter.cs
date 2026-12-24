using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Marks terms as keywords via the <see cref="KeywordAttribute"/>.
/// </summary>
/// <seealso cref="KeywordAttribute"/>
public abstract class KeywordMarkerFilter : TokenFilter
{
    private readonly KeywordAttribute keywordAttr;
    /// <summary>
    /// Creates a new <see cref="Lucene.Analysis.Miscellaneous.KeywordMarkerFilter"/>
    /// </summary>
    /// <param name="in">the input stream</param>
    protected KeywordMarkerFilter(TokenStream @in) : base(@in)
    {
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (IsKeyword())
            {
                keywordAttr.SetKeyword(true);
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    protected abstract bool IsKeyword();
}
