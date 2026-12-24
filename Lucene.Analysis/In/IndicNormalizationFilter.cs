using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.In;

public sealed class IndicNormalizationFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    private readonly IndicNormalizer normalizer = new IndicNormalizer();
    public IndicNormalizationFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            termAtt.SetLength(normalizer.Normalize(termAtt.Buffer, termAtt.Length));
            return true;
        }
        else
        {
            return false;
        }
    }
}
