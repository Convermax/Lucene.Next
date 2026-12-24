using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Hi;

/// <summary>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="HindiStemmer"/> to stem Hindi words.
/// </summary>
public sealed class HindiStemFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAtt;
    private readonly HindiStemmer stemmer = new HindiStemmer();
    public HindiStemFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAtt = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAtt.IsKeyword())
                termAtt.SetLength(stemmer.Stem(termAtt.Buffer, termAtt.Length));
            return true;
        }
        else
        {
            return false;
        }
    }
}
