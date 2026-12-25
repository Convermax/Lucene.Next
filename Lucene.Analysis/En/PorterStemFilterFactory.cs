namespace Lucene.Analysis.En;

/// <summary>
/// Factory for <see cref="PorterStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_porterstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.PorterStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class PorterStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "porterStem";
    /// <summary>
    /// Creates a new PorterStemFilterFactory
    /// </summary>
    public PorterStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PorterStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override PorterStemFilter Create(TokenStream input)
    {
        return new PorterStemFilter(input);
    }
}
