namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="LengthFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_lngth" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.LengthFilterFactory" min="0" max="1" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class LengthFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "length";
    internal readonly int min;
    internal readonly int max;
    public static readonly string MIN_KEY = "min";
    public static readonly string MAX_KEY = "max";
    /// <summary>
    /// Creates a new LengthFilterFactory
    /// </summary>
    public LengthFilterFactory(Dictionary<string, string> args) : base(args)
    {
        min = RequireInt(args, MIN_KEY);
        max = RequireInt(args, MAX_KEY);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public LengthFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override LengthFilter Create(TokenStream input)
    {
        LengthFilter filter = new LengthFilter(input, min, max);
        return filter;
    }
}
