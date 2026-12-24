using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Hu;

/// <summary>
/// <para>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="HungarianLightStemmer"/> to stem Hungarian words.
/// </para>
/// <para>
/// To prevent terms from being stemmed use an instance of <see cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/> or a
/// custom <see cref="Lucene.Analysis.TokenFilter"/> that sets the <see cref="KeywordAttribute"/> before this <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// </summary>
public sealed class HungarianLightStemFilter : TokenFilter
{
    private readonly HungarianLightStemmer stemmer = new HungarianLightStemmer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    public HungarianLightStemFilter(TokenStream input) : base(input)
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
        else
        {
            return false;
        }
    }
}
