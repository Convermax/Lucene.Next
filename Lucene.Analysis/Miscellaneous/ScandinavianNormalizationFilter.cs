using Lucene.Analysis.TokenAttributes;
using static Lucene.Analysis.Miscellaneous.ScandinavianNormalizer;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// This filter normalize use of the interchangeable Scandinavian characters æÆäÄöÖøØ and folded
/// variants (aa, ao, ae, oe and oo) by transforming them to åÅæÆøØ.
/// </para>
/// <para>
/// It's a semantically less destructive solution than <see cref="ScandinavianFoldingFilter"/>, most
/// useful when a person with a Norwegian or Danish keyboard queries a Swedish index and vice versa.
/// This filter does <b>not</b> the common Swedish folds of å and ä to a nor ö to o.
/// </para>
/// <para>
/// blåbærsyltetøj == blåbärsyltetöj == blaabaarsyltetoej but not blabarsyltetoj räksmörgås ==
/// ræksmørgås == ræksmörgaos == raeksmoergaas but not raksmorgas
/// </para>
/// <para>
/// There are also separate filters for Norwegian, Danish and Swedish with slightly differing
/// settings
/// </para>
/// </summary>
/// <seealso cref="ScandinavianFoldingFilter"/>
public sealed class ScandinavianNormalizationFilter : TokenFilter
{
    private readonly ScandinavianNormalizer normalizer;
    public ScandinavianNormalizationFilter(TokenStream input) : base(input)
    {
        charTermAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        this.normalizer = new ScandinavianNormalizer(ALL_FOLDINGS);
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
