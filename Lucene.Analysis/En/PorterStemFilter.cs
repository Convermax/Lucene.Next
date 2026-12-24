using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.En;

public sealed class PorterStemFilter : TokenFilter
{
    private readonly PorterStemmer stemmer = new PorterStemmer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    public PorterStemFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
            return false;
        if ((!keywordAttr.IsKeyword()) && stemmer.Stem(termAtt.Buffer, 0, termAtt.Length))
            termAtt.CopyBuffer(stemmer.GetResultBuffer(), 0, stemmer.GetResultLength());
        return true;
    }
}
