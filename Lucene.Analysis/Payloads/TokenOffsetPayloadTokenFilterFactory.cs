namespace Lucene.Analysis.Payloads;

/// <summary>
/// Factory for <see cref="TokenOffsetPayloadTokenFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_tokenoffset" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.TokenOffsetPayloadTokenFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class TokenOffsetPayloadTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "tokenOffsetPayload";
    /// <summary>
    /// Creates a new TokenOffsetPayloadTokenFilterFactory
    /// </summary>
    public TokenOffsetPayloadTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public TokenOffsetPayloadTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenOffsetPayloadTokenFilter Create(TokenStream input)
    {
        return new TokenOffsetPayloadTokenFilter(input);
    }
}
