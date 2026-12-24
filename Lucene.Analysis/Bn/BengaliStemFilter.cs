using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Bn;

/// <summary>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="BengaliStemmer"/> to stem Bengali words.
/// </summary>
public sealed class BengaliStemFilter : TokenFilter
{
    private readonly CharTermAttribute termAttribute;
    private readonly KeywordAttribute keywordAttribute;
    private readonly BengaliStemmer bengaliStemmer = new BengaliStemmer();
    public BengaliStemFilter(TokenStream input) : base(input)
    {
        termAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttribute = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAttribute.IsKeyword())
                termAttribute.SetLength(bengaliStemmer.Stem(termAttribute.Buffer, termAttribute.Length));
            return true;
        }
        else
        {
            return false;
        }
    }
}
