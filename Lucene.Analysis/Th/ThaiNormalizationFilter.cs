using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Th;

/// <summary>
/// A <see cref="TokenFilter"/> that applies <see cref="ThaiNormalizer"/> to normalize Thai characters.
/// </summary>
public sealed class ThaiNormalizationFilter : TokenFilter
{
    private readonly ThaiNormalizer normalizer = new ThaiNormalizer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAtt;

    public ThaiNormalizationFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAtt = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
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
