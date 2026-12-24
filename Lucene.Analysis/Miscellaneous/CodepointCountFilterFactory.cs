namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="CodepointCountFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_lngth" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.CodepointCountFilterFactory" min="0" max="1" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 4.5.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class CodepointCountFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "codepointCount";
    internal readonly int min;
    internal readonly int max;
    public static readonly string MIN_KEY = "min";
    public static readonly string MAX_KEY = "max";
    /// <summary>
    /// Creates a new CodepointCountFilterFactory
    /// </summary>
    public CodepointCountFilterFactory(Dictionary<string, string> args) : base(args)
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
    public CodepointCountFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override CodepointCountFilter Create(TokenStream input)
    {
        return new CodepointCountFilter(input, min, max);
    }
}
