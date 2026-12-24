using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Core;

public sealed class UpperCaseFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Create a new UpperCaseFilter, that normalizes token text to upper case.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    public UpperCaseFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            CharacterUtils.ToUpperCase(termAtt.Buffer, 0, termAtt.Length);
            return true;
        }
        else
        {
            return false;
        }
    }
}
