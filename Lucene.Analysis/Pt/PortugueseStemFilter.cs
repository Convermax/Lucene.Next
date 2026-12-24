using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Pt;

public sealed class PortugueseStemFilter : TokenFilter
{
    private readonly PortugueseStemmer stemmer = new PortugueseStemmer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    public PortugueseStemFilter(TokenStream input) : base(input)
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
                // this stemmer increases word length by 1: worst case '*ã' -> '*ão'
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
