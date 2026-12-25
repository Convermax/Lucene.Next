using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.TokenAttributes;
using static Lucene.Analysis.Miscellaneous.ScandinavianNormalizer;

namespace Lucene.Analysis.No;

/// <summary>
/// <para>
/// This filter normalize use of the interchangeable Scandinavian characters æÆäÄöÖøØ and folded
/// variants (ae, oe, aa) by transforming them to åÅæÆøØ. This is similar to
/// ScandinavianNormalizationFilter, except for the folding rules customized for Norwegian.
/// </para>
/// <para>
/// blåbærsyltetøj == blåbärsyltetöj == blaabaersyltetoej
/// </para>
/// </summary>
/// <seealso cref="ScandinavianNormalizationFilter"/>
public sealed class NorwegianNormalizationFilter : TokenFilter
{
    private readonly ScandinavianNormalizer normalizer;
    public NorwegianNormalizationFilter(TokenStream input) : base(input)
    {
        charTermAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        this.normalizer = new ScandinavianNormalizer(EnumSet<Foldings>.Of(Foldings.Ae, Foldings.Oe, Foldings.Aa));
    }

    private readonly ICharTermAttribute charTermAttribute;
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
