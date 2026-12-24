using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis;

/// <summary>
/// Normalizes token text by applying Unicode simple case folding.
/// </summary>
/// <remarks>@see <a href="https://www.unicode.org/Public/latest/ucd/CaseFolding.txt">Unicode Case Folding
/// mappings</a></remarks>
/// <remarks>@since 10.6.0</remarks>
public class CaseFoldingFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;

    /// <summary>
    /// Create a new CaseFoldingFilter.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    public CaseFoldingFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public sealed override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            CharacterUtils.SimpleCaseFold(termAtt.Buffer, 0, termAtt.Length);
            return true;
        }
        else
        {
            return false;
        }
    }
}
