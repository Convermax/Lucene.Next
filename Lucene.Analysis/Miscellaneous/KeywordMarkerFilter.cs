using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Marks terms as keywords via the <see cref="IKeywordAttribute"/>.
/// </summary>
/// <seealso cref="IKeywordAttribute"/>
public abstract class KeywordMarkerFilter : TokenFilter
{
    private readonly IKeywordAttribute keywordAttr;
    /// <summary>
    /// Creates a new <see cref="Lucene.Analysis.Miscellaneous.KeywordMarkerFilter"/>
    /// </summary>
    /// <param name="in">the input stream</param>
    protected KeywordMarkerFilter(TokenStream @in) : base(@in)
    {
        keywordAttr = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (IsKeyword())
            {
                keywordAttr.IsKeyword = true;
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
