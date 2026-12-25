using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.De;

/// <summary>
/// <para>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that stems German words.
/// </para>
/// <para>
/// It supports a table of words that should not be stemmed at all. The stemmer used can be
/// changed at runtime after the filter object is created (as long as it is a <see cref="GermanStemmer"/>).
/// </para>
/// <para>
/// To prevent terms from being stemmed use an instance of <see cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/> or a
/// custom <see cref="Lucene.Analysis.TokenFilter"/> that sets the <see cref="IKeywordAttribute"/> before this <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// </summary>
/// <seealso cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/>
public sealed class GermanStemFilter : TokenFilter
{
    /// <summary>
    /// The actual token in the input stream.
    /// </summary>
    private GermanStemmer stemmer = new GermanStemmer();
    private readonly ICharTermAttribute termAtt;
    private readonly IKeywordAttribute keywordAttr;
    /// <summary>
    /// Creates a <see cref="Lucene.Analysis.De.GermanStemFilter"/> instance
    /// </summary>
    /// <param name="in">the source <see cref="Lucene.Analysis.TokenStream"/></param>
    public GermanStemFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAttr = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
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
    /// Set a alternative/custom <see cref="GermanStemmer"/> for this filter.
    /// </summary>
    internal void SetStemmer(GermanStemmer stemmer)
    {
        if (stemmer != null)
        {
            this.stemmer = stemmer;
        }
    }
}
