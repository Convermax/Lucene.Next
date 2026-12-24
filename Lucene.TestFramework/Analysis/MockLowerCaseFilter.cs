using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;

namespace Lucene.Tests.Analysis;

public sealed class MockLowerCaseFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public MockLowerCaseFilter(TokenStream @in) : base(@in)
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
            return false;
    }
}
