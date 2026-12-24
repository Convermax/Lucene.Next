namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="DelimitedTermFrequencyTokenFilter"/>. The field must have <c>omitPositions=true</c>.
///
/// <code>
/// &lt;fieldType name="text_tfdl" class="solr.TextField" omitPositions="true"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.DelimitedTermFrequencyTokenFilterFactory" delimiter="|"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 7.0.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class DelimitedTermFrequencyTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "delimitedTermFrequency";
    public static readonly string DELIMITER_ATTR = "delimiter";
    private readonly char delimiter;
    /// <summary>
    /// Creates a new DelimitedPayloadTokenFilterFactory
    /// </summary>
    public DelimitedTermFrequencyTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        delimiter = GetChar(args, DELIMITER_ATTR, DelimitedTermFrequencyTokenFilter.DEFAULT_DELIMITER);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DelimitedTermFrequencyTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override DelimitedTermFrequencyTokenFilter Create(TokenStream input)
    {
        return new DelimitedTermFrequencyTokenFilter(input, delimiter);
    }
}
