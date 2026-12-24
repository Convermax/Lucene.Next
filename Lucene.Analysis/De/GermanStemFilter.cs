using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.De;

public sealed class GermanStemFilter : TokenFilter
{
    /// <summary>
    /// The actual token in the input stream.
    /// </summary>
    private GermanStemmer stemmer = new GermanStemmer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    /// <summary>
    /// Creates a {@link GermanStemFilter} instance
    /// </summary>
    /// <param name = "in">the source {@link TokenStream}</param>
    public GermanStemFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    /// <summary>
    /// </summary>
    /// <returns>Returns true for next token in the stream, or false at EOS</returns>
    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            string term = termAtt.ToString();
            if (!keywordAttr.IsKeyword())
            {
                string s = stemmer.Stem(term);
                // If not stemmed, don't waste the time adjusting the token.
                if ((s != null) && !s.Equals(term))
                    termAtt.SetEmpty().Append(s);
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// Set a alternative/custom {@link GermanStemmer} for this filter.
    /// </summary>
    public void SetStemmer(GermanStemmer stemmer)
    {
        if (stemmer != null)
        {
            this.stemmer = stemmer;
        }
    }
}
