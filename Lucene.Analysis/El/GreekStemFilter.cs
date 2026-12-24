using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.El;

public sealed class GreekStemFilter : TokenFilter
{
    private readonly GreekStemmer stemmer = new GreekStemmer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    public GreekStemFilter(TokenStream input) : base(input)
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
