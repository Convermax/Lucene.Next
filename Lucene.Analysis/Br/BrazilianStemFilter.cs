using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Br;

/// <summary>
/// <para>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="BrazilianStemmer"/>.
/// </para>
/// <para>
/// To prevent terms from being stemmed use an instance of <see cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/> or a
/// custom <see cref="Lucene.Analysis.TokenFilter"/> that sets the <see cref="KeywordAttribute"/> before this <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// </summary>
/// <seealso cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/>
public sealed class BrazilianStemFilter : TokenFilter
{
    /// <summary>
    /// <see cref="BrazilianStemmer"/> in use by this filter.
    /// </summary>
    private BrazilianStemmer stemmer = new BrazilianStemmer();
    private HashSet<object> exclusions = null;
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    /// <summary>
    /// Creates a new BrazilianStemFilter
    /// </summary>
    /// <param name="in">the source <see cref="Lucene.Analysis.TokenStream"/></param>
    public BrazilianStemFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            string term = termAtt.ToString();
            // Check the exclusion table.
            if (!keywordAttr.IsKeyword() && (exclusions == null || !exclusions.Contains(term)))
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
}
