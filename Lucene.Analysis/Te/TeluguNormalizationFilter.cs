using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Te;

/// <summary>
/// <para>
/// A <see cref="Lucene.Analysis.TokenFilter"/> that applies <see cref="TeluguNormalizer"/> to normalize the orthography.
/// </para>
/// <para>
/// In some cases the normalization may cause unrelated terms to conflate, so to prevent terms
/// from being normalized use an instance of <see cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/> or a custom <see cref="Lucene.Analysis.TokenFilter"/> that sets the <see cref="IKeywordAttribute"/> before this <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// </summary>
/// <remarks>Since: 9.0.0</remarks>
/// <seealso cref="TeluguNormalizer"/>
public sealed class TeluguNormalizationFilter : TokenFilter
{
    private readonly TeluguNormalizer normalizer = new TeluguNormalizer();
    private readonly ICharTermAttribute termAtt;
    private readonly IKeywordAttribute keywordAtt;
    public TeluguNormalizationFilter(TokenStream input) : base(input)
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
