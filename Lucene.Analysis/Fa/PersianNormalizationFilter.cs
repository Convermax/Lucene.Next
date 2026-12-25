using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Fa;

/// <summary>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="PersianNormalizer"/> to normalize the orthography.
/// </summary>
public sealed class PersianNormalizationFilter : TokenFilter
{
    private readonly PersianNormalizer normalizer = new PersianNormalizer();
    private readonly ICharTermAttribute termAtt;
    public PersianNormalizationFilter(TokenStream input) : base(input)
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
