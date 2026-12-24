using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Bn;

public sealed class BengaliNormalizationFilter : TokenFilter
{
    private readonly BengaliNormalizer normalizer = new BengaliNormalizer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAtt;
    public BengaliNormalizationFilter(TokenStream input) : base(input)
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
