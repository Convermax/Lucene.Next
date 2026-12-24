using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

public abstract class KeywordMarkerFilter : TokenFilter
{
    private readonly KeywordAttribute keywordAttr;
    /// <summary>
    /// Creates a new {@link KeywordMarkerFilter}
    /// </summary>
    /// <param name = "in">the input stream</param>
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
