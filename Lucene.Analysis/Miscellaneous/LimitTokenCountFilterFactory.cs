namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Factory for <see cref="LimitTokenCountFilter"/>.
/// </para>
/// <code>
/// &lt;fieldType name="text_lngthcnt" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.LimitTokenCountFilterFactory" maxTokenCount="10" consumeAllTokens="false" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// The <c>consumeAllTokens</c> property is optional and defaults to <c>false</c>. See <see cref="LimitTokenCountFilter"/> for an explanation of its use.
/// </para>
/// </summary>
/// <remarks>
/// <para>Since: 3.1.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class LimitTokenCountFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "limitTokenCount";
    public static readonly string MaxTokenCountKey = "maxTokenCount";
    public static readonly string ConsumeAllTokensKey = "consumeAllTokens";
    internal readonly int maxTokenCount;
    internal readonly bool consumeAllTokens;
    /// <summary>
    /// Creates a new LimitTokenCountFilterFactory
    /// </summary>
    public LimitTokenCountFilterFactory(Dictionary<string, string> args) : base(args)
    {
        maxTokenCount = RequireInt(args, MaxTokenCountKey);
        consumeAllTokens = GetBoolean(args, ConsumeAllTokensKey, false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public LimitTokenCountFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new LimitTokenCountFilter(input, maxTokenCount, consumeAllTokens);
    }
}
