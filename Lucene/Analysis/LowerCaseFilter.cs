using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis;

/// <summary>
/// Normalizes token text to lower case.
/// </summary>
public class LowerCaseFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    /// <summary>
    /// Create a new LowerCaseFilter, that normalizes token text to lower case.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    public LowerCaseFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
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
