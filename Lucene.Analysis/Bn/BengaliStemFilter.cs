using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Bn;

/// <summary>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="BengaliStemmer"/> to stem Bengali words.
/// </summary>
public sealed class BengaliStemFilter : TokenFilter
{
    private readonly ICharTermAttribute termAttribute;
    private readonly IKeywordAttribute keywordAttribute;
    private readonly BengaliStemmer bengaliStemmer = new BengaliStemmer();
    public BengaliStemFilter(TokenStream input) : base(input)
    {
        termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAttribute = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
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
