using J2N;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Tokenattributes;
using static Lucene.Analysis.Miscellaneous.ScandinavianNormalizer;

namespace Lucene.Analysis.No;

public sealed class NorwegianNormalizationFilter : TokenFilter
{
    private readonly ScandinavianNormalizer normalizer;
    public NorwegianNormalizationFilter(TokenStream input) : base(input)
    {
        charTermAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        this.normalizer = new ScandinavianNormalizer(EnumSet<Foldings>.Of(Foldings.AE, Foldings.OE, Foldings.AA));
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
