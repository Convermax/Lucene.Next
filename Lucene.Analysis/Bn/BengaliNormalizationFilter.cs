using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Bn;

/// <summary>
/// <para>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="BengaliNormalizer"/> to normalize the orthography.
/// </para>
/// <para>
/// In some cases the normalization may cause unrelated terms to conflate, so to prevent terms
/// from being normalized use an instance of <see cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/> or a custom <see cref="Lucene.Analysis.TokenFilter"/> that sets the <see cref="IKeywordAttribute"/> before this <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// </summary>
/// <seealso cref="BengaliNormalizer"/>
public sealed class BengaliNormalizationFilter : TokenFilter
{
    private readonly BengaliNormalizer normalizer = new BengaliNormalizer();
    private readonly ICharTermAttribute termAtt;
    private readonly IKeywordAttribute keywordAtt;
    public BengaliNormalizationFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAtt = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAtt.IsKeyword())
                termAtt.SetLength(normalizer.Normalize(termAtt.Buffer, termAtt.Length));
            return true;
        }

        return false;
    }
}
