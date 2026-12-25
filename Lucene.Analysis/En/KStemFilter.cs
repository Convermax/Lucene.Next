using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.En;

/// <summary>
/// <para>
/// A high-performance kstem filter for english.
/// </para>
/// <para>
/// See <see href="http://ciir.cs.umass.edu/pubfiles/ir-35.pdf">"Viewing Morphology as an Inference
/// Process"</see> (Krovetz, R., Proceedings of the Sixteenth Annual International ACM SIGIR Conference
/// on Research and Development in Information Retrieval, 191-203, 1993).
/// </para>
/// <para>
/// All terms must already be lowercased for this filter to work correctly.
/// </para>
/// <para>
/// Note: This filter is aware of the <see cref="IKeywordAttribute"/>. To prevent certain terms from
/// being passed to the stemmer <c>KeywordAttribute.IsKeyword()</c> should be set to <c>true</c> in a previous <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// <para>
/// Note: For including the original term as well as the stemmed version, see <c>Lucene.Analysis.Miscellaneous.KeywordRepeatFilterFactory</c>
/// </para>
/// </summary>
public sealed class KStemFilter : TokenFilter
{
    private readonly KStemmer stemmer = new KStemmer();
    private readonly ICharTermAttribute termAttribute;
    private readonly IKeywordAttribute keywordAtt;
    public KStemFilter(TokenStream @in) : base(@in)
    {
        termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAtt = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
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
