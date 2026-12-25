using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Tests.Analysis;

public sealed class MockLowerCaseFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public MockLowerCaseFilter(TokenStream @in) : base(@in)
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
            return false;
    }
}
