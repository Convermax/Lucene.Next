using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Fa;

public sealed class PersianNormalizationFilter : TokenFilter
{
    private readonly PersianNormalizer normalizer = new PersianNormalizer();
    private readonly CharTermAttribute termAtt;
    public PersianNormalizationFilter(TokenStream input) : base(input)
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
