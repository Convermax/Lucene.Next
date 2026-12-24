namespace Lucene.Analysis.Boost;

/// <summary>
/// Factory for <see cref="DelimitedBoostTokenFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_dlmtd" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.DelimitedBoostTokenFilterFactory" delimiter="|"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>@lucene.spi <c>NAME</c></remarks>
public class DelimitedBoostTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "delimitedBoost";
    public static readonly string DELIMITER_ATTR = "delimiter";
    public static readonly char DEFAULT_DELIMITER = '|';
    private readonly char delimiter;
    /// <summary>
    /// Creates a new DelimitedPayloadTokenFilterFactory
    /// </summary>
    public DelimitedBoostTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        delimiter = GetChar(args, DELIMITER_ATTR, DEFAULT_DELIMITER);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DelimitedBoostTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override DelimitedBoostTokenFilter Create(TokenStream input)
    {
        return new DelimitedBoostTokenFilter(input, delimiter);
    }
}
