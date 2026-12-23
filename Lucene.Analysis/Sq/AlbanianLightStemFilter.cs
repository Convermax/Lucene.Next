using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Sq;

/// <summary>
/// A <see cref="TokenFilter"/> that applies <see cref="AlbanianLightStemmer"/> to stem Albanian words. Input
/// should be lower-cased and normalized with <see cref="AlbanianNormalizationFilter"/> first.
/// </summary>
public sealed class AlbanianLightStemFilter : TokenFilter
{
    private readonly AlbanianLightStemmer stemmer = new AlbanianLightStemmer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;

    public AlbanianLightStemFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAttr.IsKeyword())
            {
                int newlen = stemmer.Stem(termAtt.Buffer, termAtt.Length);
                termAtt.SetLength(newlen);
            }
            return true;
        }
        return false;
    }
}
