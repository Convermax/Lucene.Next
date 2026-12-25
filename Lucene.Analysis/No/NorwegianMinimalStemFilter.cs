using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.No;

/// <summary>
/// <para>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="NorwegianMinimalStemmer"/> to stem Norwegian words.
/// </para>
/// <para>
/// To prevent terms from being stemmed use an instance of <see cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/> or a
/// custom <see cref="Lucene.Analysis.TokenFilter"/> that sets the <see cref="IKeywordAttribute"/> before this <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// </summary>
public sealed class NorwegianMinimalStemFilter : TokenFilter
{
    private readonly NorwegianMinimalStemmer stemmer;
    private readonly ICharTermAttribute termAtt;
    private readonly IKeywordAttribute keywordAttr;
    /// <summary>
    /// Calls <see cref="NorwegianMinimalStemFilter(TokenStream, int)">NorwegianMinimalStemFilter(input, BOKMAAL)</see>
    /// </summary>
    public NorwegianMinimalStemFilter(TokenStream input) : this(input, NorwegianLightStemmer.Bokmaal)
    {
    }

    /// <summary>
    /// Creates a new NorwegianLightStemFilter
    /// </summary>
    /// <param name="flags">set to <see cref="NorwegianLightStemmer.Bokmaal"/>, <see cref="NorwegianLightStemmer.Nynorsk"/>, or both.</param>
    public NorwegianMinimalStemFilter(TokenStream input, int flags) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAttr = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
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
