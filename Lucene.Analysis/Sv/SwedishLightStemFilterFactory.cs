namespace Lucene.Analysis.Sv;

/// <summary>
/// Factory for <see cref="SwedishLightStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_svlgtstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.SwedishLightStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class SwedishLightStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "swedishLightStem";
    /// <summary>
    /// Creates a new SwedishLightStemFilterFactory
    /// </summary>
    public SwedishLightStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SwedishLightStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new SwedishLightStemFilter(input);
    }
}
