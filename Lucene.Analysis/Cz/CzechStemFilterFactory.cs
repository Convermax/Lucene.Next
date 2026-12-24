namespace Lucene.Analysis.Cz;

/// <summary>
/// Factory for <see cref="CzechStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_czstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.CzechStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class CzechStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "czechStem";
    /// <summary>
    /// Creates a new CzechStemFilterFactory
    /// </summary>
    public CzechStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CzechStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new CzechStemFilter(input);
    }
}
