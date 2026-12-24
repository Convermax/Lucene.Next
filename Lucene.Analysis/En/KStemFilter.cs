using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.En;

public sealed class KStemFilter : TokenFilter
{
    private readonly KStemmer stemmer = new KStemmer();
    private readonly CharTermAttribute termAttribute;
    private readonly KeywordAttribute keywordAtt;
    public KStemFilter(TokenStream @in) : base(@in)
    {
        termAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAtt = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    /// <summary>
    /// Returns the next, stemmed, input Token.
    /// </summary>
    /// <returns>The stemmed form of a token.</returns>
    /// <exception cref = "IOException">If there is a low-level I/O error.</exception>
    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
            return false;
        char[] term = termAttribute.Buffer;
        int len = termAttribute.Length;
        if ((!keywordAtt.IsKeyword()) && stemmer.Stem(term, len))
        {
            termAttribute.SetEmpty().Append(stemmer.AsCharSequence());
        }

        return true;
    }
}
