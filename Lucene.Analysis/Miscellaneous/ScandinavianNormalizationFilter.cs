using Lucene.Analysis.TokenAttributes;
using static Lucene.Analysis.Miscellaneous.ScandinavianNormalizer;

namespace Lucene.Analysis.Miscellaneous;

public sealed class ScandinavianNormalizationFilter : TokenFilter
{
    private readonly ScandinavianNormalizer normalizer;
    public ScandinavianNormalizationFilter(TokenStream input) : base(input)
    {
        charTermAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        this.normalizer = new ScandinavianNormalizer(ALL_FOLDINGS);
    }

    private readonly CharTermAttribute charTermAttribute;
    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        charTermAttribute.SetLength(normalizer.ProcessToken(charTermAttribute.Buffer, charTermAttribute.Length));
        return true;
    }
}
