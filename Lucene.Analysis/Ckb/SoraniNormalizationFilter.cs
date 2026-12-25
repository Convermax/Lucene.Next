using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Ckb;

/// <summary>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="SoraniNormalizer"/> to normalize the orthography.
/// </summary>
public sealed class SoraniNormalizationFilter : TokenFilter
{
    private readonly SoraniNormalizer normalizer = new SoraniNormalizer();
    private readonly ICharTermAttribute termAtt;
    public SoraniNormalizationFilter(TokenStream input) : base(input)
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
