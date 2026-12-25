using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.No;

/// <summary>
/// <para>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="NorwegianLightStemmer"/> to stem Norwegian words.
/// </para>
/// <para>
/// To prevent terms from being stemmed use an instance of <see cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/> or a
/// custom <see cref="Lucene.Analysis.TokenFilter"/> that sets the <see cref="IKeywordAttribute"/> before this <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// </summary>
public sealed class NorwegianLightStemFilter : TokenFilter
{
    private readonly NorwegianLightStemmer stemmer;
    private readonly ICharTermAttribute termAtt;
    private readonly IKeywordAttribute keywordAttr;
    /// <summary>
    /// Calls <see cref="NorwegianLightStemFilter(TokenStream, int)">NorwegianLightStemFilter(input, BOKMAAL)</see>
    /// </summary>
    public NorwegianLightStemFilter(TokenStream input) : this(input, NorwegianLightStemmer.Bokmaal)
    {
    }

    /// <summary>
    /// Creates a new NorwegianLightStemFilter
    /// </summary>
    /// <param name="flags">set to <see cref="NorwegianLightStemmer.Bokmaal"/>, <see cref="NorwegianLightStemmer.Nynorsk"/>, or both.</param>
    public NorwegianLightStemFilter(TokenStream input, int flags) : base(input)
    {
        stemmer = new NorwegianLightStemmer(flags);
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAttr = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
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
