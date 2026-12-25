using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Fa;

/// <summary>
/// <para>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="PersianStemmer"/> to stem Persian words.
/// </para>
/// <para>
/// To prevent terms from being stemmed use an instance of <see cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/> or a
/// custom <see cref="Lucene.Analysis.TokenFilter"/> that sets the <see cref="IKeywordAttribute"/> before this <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// </summary>
/// <seealso cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/>
public sealed class PersianStemFilter : TokenFilter
{
    private readonly PersianStemmer stemmer = new PersianStemmer();
    private readonly ICharTermAttribute termAtt;
    private readonly IKeywordAttribute keywordAttr;
    public PersianStemFilter(TokenStream input) : base(input)
    {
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
