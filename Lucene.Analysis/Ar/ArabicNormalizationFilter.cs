using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Ar;

/// <summary>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="ArabicNormalizer"/> to normalize the orthography.
/// </summary>
public sealed class ArabicNormalizationFilter : TokenFilter
{
    private readonly ArabicNormalizer normalizer = new ArabicNormalizer();
    private readonly ICharTermAttribute termAtt;
    public ArabicNormalizationFilter(TokenStream input) : base(input)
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
