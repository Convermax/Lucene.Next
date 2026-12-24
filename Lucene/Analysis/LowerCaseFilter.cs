using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis;

public class LowerCaseFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Create a new LowerCaseFilter, that normalizes token text to lower case.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    public LowerCaseFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            CharacterUtils.ToLowerCase(termAtt.Buffer, 0, termAtt.Length);
            return true;
        }
        else
        {
            return false;
        }
    }
}
