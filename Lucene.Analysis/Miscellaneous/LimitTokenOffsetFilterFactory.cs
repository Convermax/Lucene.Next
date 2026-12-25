namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Factory for <see cref="LimitTokenOffsetFilter"/>.
/// </para>
/// <code>
/// &lt;fieldType name="text_limit_pos" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.LimitTokenOffsetFilter" maxStartOffset="100000" consumeAllTokens="false" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// The <c>consumeAllTokens</c> property is optional and defaults to <c>false</c>.
/// </para>
/// </summary>
/// <remarks>
/// <para>Since: 5.2.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class LimitTokenOffsetFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "limitTokenOffset";
    public static readonly string MaxStartOffset = "maxStartOffset";
    public static readonly string ConsumeAllTokensKey = "consumeAllTokens";
    private int maxStartOffset;
    private bool consumeAllTokens;
    public LimitTokenOffsetFilterFactory(Dictionary<string, string> args) : base(args)
    {
        maxStartOffset = RequireInt(args, MaxStartOffset);
        consumeAllTokens = GetBoolean(args, ConsumeAllTokensKey, false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public LimitTokenOffsetFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new LimitTokenOffsetFilter(input, maxStartOffset, consumeAllTokens);
    }
}
