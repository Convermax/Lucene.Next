namespace Lucene.Analysis.Es;

/// <summary>
/// Factory for <see cref="SpanishPluralStemFilterFactory"/>.
///
/// <code>
/// &lt;fieldType name="text_eslgtstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.SpanishPluralStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>@lucene.spi <c>NAME</c></remarks>
public class SpanishPluralStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "spanishPluralStem";
    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SpanishPluralStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public SpanishPluralStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    public override TokenStream Create(TokenStream input)
    {
        return new SpanishPluralStemFilter(input);
    }
}
