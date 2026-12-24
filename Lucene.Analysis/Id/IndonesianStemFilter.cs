using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Id;
public sealed class IndonesianStemFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAtt;
    private readonly IndonesianStemmer stemmer = new IndonesianStemmer();
    private readonly bool stemDerivational;
    /// <summary>
    /// Calls {@link #IndonesianStemFilter(TokenStream, boolean) IndonesianStemFilter(input, true)}
    /// </summary>
    public IndonesianStemFilter(TokenStream input) : this(input, true)
    {

    }

    /// <summary>
    /// Create a new IndonesianStemFilter.
    /// 
    /// <p>If <code>stemDerivational</code> is false, only inflectional suffixes (particles and
    /// possessive pronouns) are stemmed.
    /// </summary>
    public IndonesianStemFilter(TokenStream input, bool stemDerivational) : base(input)
    {
        this.stemDerivational = stemDerivational;
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAtt = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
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