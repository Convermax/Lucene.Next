using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Te;

public sealed class TeluguStemFilter : TokenFilter
{
    private readonly CharTermAttribute termAttribute;
    private readonly KeywordAttribute keywordAttribute;
    private readonly TeluguStemmer teluguStemmer = new TeluguStemmer();
    public TeluguStemFilter(TokenStream input) : base(input)
    {
        termAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttribute = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAttribute.IsKeyword())
            {
                termAttribute.SetLength(teluguStemmer.Stem(termAttribute.Buffer, termAttribute.Length));
            }

            return true;
        }
        else
        {
            return false;
        }
    }
}
