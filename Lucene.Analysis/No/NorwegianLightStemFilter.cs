using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.No;

public sealed class NorwegianLightStemFilter : TokenFilter
{
    private readonly NorwegianLightStemmer stemmer;
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    /// <summary>
    /// Calls {@link #NorwegianLightStemFilter(TokenStream, int) NorwegianLightStemFilter(input,
    /// BOKMAAL)}
    /// </summary>
    public NorwegianLightStemFilter(TokenStream input) : this(input, NorwegianLightStemmer.BOKMAAL)
    {
    }

    /// <summary>
    /// Creates a new NorwegianLightStemFilter
    /// </summary>
    /// <param name = "flags">set to {@link NorwegianLightStemmer#BOKMAAL}, {@link
    ///     NorwegianLightStemmer#NYNORSK}, or both.</param>
    public NorwegianLightStemFilter(TokenStream input, int flags) : base(input)
    {
        stemmer = new NorwegianLightStemmer(flags);
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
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
