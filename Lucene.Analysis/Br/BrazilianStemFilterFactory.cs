namespace Lucene.Analysis.Br;

/// <summary>
/// Factory for <see cref="BrazilianStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_brstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.BrazilianStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class BrazilianStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "brazilianStem";
    /// <summary>
    /// Creates a new BrazilianStemFilterFactory
    /// </summary>
    public BrazilianStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public BrazilianStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override BrazilianStemFilter Create(TokenStream @in)
    {
        return new BrazilianStemFilter(@in);
    }
}
