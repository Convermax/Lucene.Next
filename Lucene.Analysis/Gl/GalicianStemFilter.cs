using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Gl;

public sealed class GalicianStemFilter : TokenFilter
{
    private readonly GalicianStemmer stemmer = new GalicianStemmer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    public GalicianStemFilter(TokenStream input) : base(input)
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
                // this stemmer increases word length by 1: worst case '*çom' -> '*ción'
                int len = termAtt.Length;
                int newlen = stemmer.Stem(termAtt.ResizeBuffer(len + 1), len);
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
