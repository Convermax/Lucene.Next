using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.El;

/// <summary>
/// <para>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="GreekStemmer"/> to stem Greek words.
/// </para>
/// <para>
/// To prevent terms from being stemmed use an instance of <see cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/> or a
/// custom <see cref="Lucene.Analysis.TokenFilter"/> that sets the <see cref="KeywordAttribute"/> before this <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// <para>
/// NOTE: Input is expected to be casefolded for Greek (including folding of final sigma to
/// sigma), and with diacritics removed. This can be achieved by using either <see cref="GreekLowerCaseFilter"/> or ICUFoldingFilter before GreekStemFilter.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class GreekStemFilter : TokenFilter
{
    private readonly GreekStemmer stemmer = new GreekStemmer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    public GreekStemFilter(TokenStream input) : base(input)
    {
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
