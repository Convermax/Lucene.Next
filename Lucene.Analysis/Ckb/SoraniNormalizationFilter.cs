using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Ckb;

public sealed class SoraniNormalizationFilter : TokenFilter
{
    private readonly SoraniNormalizer normalizer = new SoraniNormalizer();
    private readonly CharTermAttribute termAtt;
    public SoraniNormalizationFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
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
