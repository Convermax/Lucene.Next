using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Te;

/// <summary>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="TeluguStemmer"/> to stem Telugu words.
/// </summary>
/// <remarks>Since: 9.0.0</remarks>
public sealed class TeluguStemFilter : TokenFilter
{
    private readonly ICharTermAttribute termAttribute;
    private readonly IKeywordAttribute keywordAttribute;
    private readonly TeluguStemmer teluguStemmer = new TeluguStemmer();
    public TeluguStemFilter(TokenStream input) : base(input)
    {
        termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAttribute = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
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
