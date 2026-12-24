using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.No;

/// <summary>
/// <para>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="NorwegianMinimalStemmer"/> to stem Norwegian words.
/// </para>
/// <para>
/// To prevent terms from being stemmed use an instance of <see cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/> or a
/// custom <see cref="Lucene.Analysis.TokenFilter"/> that sets the <see cref="KeywordAttribute"/> before this <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// </summary>
public sealed class NorwegianMinimalStemFilter : TokenFilter
{
    private readonly NorwegianMinimalStemmer stemmer;
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    /// <summary>
    /// Calls <see cref="NorwegianMinimalStemFilter(TokenStream, int)">NorwegianMinimalStemFilter(input, BOKMAAL)</see>
    /// </summary>
    public NorwegianMinimalStemFilter(TokenStream input) : this(input, NorwegianLightStemmer.BOKMAAL)
    {
    }

    /// <summary>
    /// Creates a new NorwegianLightStemFilter
    /// </summary>
    /// <param name="flags">set to <see cref="NorwegianLightStemmer.BOKMAAL"/>, <see cref="NorwegianLightStemmer.NYNORSK"/>, or both.</param>
    public NorwegianMinimalStemFilter(TokenStream input, int flags) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
        this.stemmer = new NorwegianMinimalStemmer(flags);
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAttr.IsKeyword())
            {
                int newlen = stemmer.Stem(termAtt.Buffer, termAtt.Length);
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
