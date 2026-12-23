using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Sq;

/// <summary>
/// A <see cref="TokenFilter"/> that applies <see cref="AlbanianNormalizer"/> to normalize Albanian text: <code>
/// ë</code>/<code>ç</code> are folded to <code>e</code>/<code>c</code> and in-word apostrophes are
/// removed.
/// </summary>
public sealed class AlbanianNormalizationFilter : TokenFilter
{
    private readonly AlbanianNormalizer normalizer = new AlbanianNormalizer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAtt;

    public AlbanianNormalizationFilter(TokenStream input) : base(input)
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
