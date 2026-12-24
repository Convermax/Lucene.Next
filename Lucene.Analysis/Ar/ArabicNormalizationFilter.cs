using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Ar;

public sealed class ArabicNormalizationFilter : TokenFilter
{
    private readonly ArabicNormalizer normalizer = new ArabicNormalizer();
    private readonly CharTermAttribute termAtt;
    public ArabicNormalizationFilter(TokenStream input) : base(input)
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
