using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Th;

/// <summary>
/// A <see cref="TokenFilter"/> that applies <see cref="ThaiNormalizer"/> to normalize Thai characters.
/// </summary>
public sealed class ThaiNormalizationFilter : TokenFilter
{
    private readonly ThaiNormalizer normalizer = new ThaiNormalizer();
    private readonly ICharTermAttribute termAtt;
    private readonly IKeywordAttribute keywordAtt;

    public ThaiNormalizationFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAtt = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAtt.IsKeyword())
            {
                termAtt.SetLength(normalizer.Normalize(termAtt.Buffer, termAtt.Length));
            }
            return true;
        }
        return false;
    }
}
