namespace Lucene.Analysis.Te;

/// <summary>
/// Factory for <see cref="TeluguNormalizationFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_tenormal" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.TeluguNormalizationFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 9.0.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class TeluguNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "teluguNormalization";
    /// <summary>
    /// Creates a new TeluguNormalizationFilterFactory
    /// </summary>
    public TeluguNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public TeluguNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new TeluguNormalizationFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
