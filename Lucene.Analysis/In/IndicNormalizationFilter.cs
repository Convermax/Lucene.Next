using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.In;

/// <summary>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="IndicNormalizer"/> to normalize text in Indian Languages.
/// </summary>
public sealed class IndicNormalizationFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    private readonly IndicNormalizer normalizer = new IndicNormalizer();
    public IndicNormalizationFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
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
