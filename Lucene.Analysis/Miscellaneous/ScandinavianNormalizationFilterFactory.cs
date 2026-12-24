namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <c>Lucene.Analysis.Miscellaneous.ScandinavianNormalizationFilter</c>.
///
/// <code>
/// &lt;fieldType name="text_scandnorm" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.ScandinavianNormalizationFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 4.4.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class ScandinavianNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "scandinavianNormalization";
    public ScandinavianNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ScandinavianNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override ScandinavianNormalizationFilter Create(TokenStream input)
    {
        return new ScandinavianNormalizationFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
