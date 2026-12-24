using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Te;

public sealed class TeluguNormalizationFilter : TokenFilter
{
    private readonly TeluguNormalizer normalizer = new TeluguNormalizer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAtt;
    public TeluguNormalizationFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAtt = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAtt.IsKeyword())
                termAtt.SetLength(normalizer.Normalize(termAtt.Buffer, termAtt.Length));
            return true;
        }

        return false;
    }
}
