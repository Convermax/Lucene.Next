using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Ro;

/// <summary>
/// TokenFilter that normalizes cedilla forms to comma forms.
/// </summary>
public sealed class RomanianNormalizationFilter : TokenFilter
{
    private readonly RomanianNormalizer normalizer = new RomanianNormalizer();
    private readonly ICharTermAttribute termAtt;
    public RomanianNormalizationFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            int newlen = normalizer.Normalize(termAtt.Buffer, termAtt.Length);
            termAtt.SetLength(newlen);
            return true;
        }

        return false;
    }
}
