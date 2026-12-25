using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Id;

/// <summary>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="IndonesianStemmer"/> to stem Indonesian words.
/// </summary>
public sealed class IndonesianStemFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    private readonly IKeywordAttribute keywordAtt;
    private readonly IndonesianStemmer stemmer = new IndonesianStemmer();
    private readonly bool stemDerivational;
    /// <summary>
    /// Calls <see cref="IndonesianStemFilter(TokenStream, bool)">IndonesianStemFilter(input, true)</see>
    /// </summary>
    public IndonesianStemFilter(TokenStream input) : this(input, true)
    {
    }

    /// <summary>
    /// <para>
    /// Create a new IndonesianStemFilter.
    /// </para>
    /// <para>
    /// If <c>stemDerivational</c> is false, only inflectional suffixes (particles and
    /// possessive pronouns) are stemmed.
    /// </para>
    /// </summary>
    public IndonesianStemFilter(TokenStream input, bool stemDerivational) : base(input)
    {
        this.stemDerivational = stemDerivational;
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAtt = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAtt.IsKeyword())
            {
                int newlen = stemmer.Stem(termAtt.Buffer, termAtt.Length, stemDerivational);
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
