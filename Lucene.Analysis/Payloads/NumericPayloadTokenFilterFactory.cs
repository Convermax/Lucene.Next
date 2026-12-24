namespace Lucene.Analysis.Payloads;

/// <summary>
/// Factory for <see cref="NumericPayloadTokenFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_numpayload" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.NumericPayloadTokenFilterFactory" payload="24" typeMatch="word"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class NumericPayloadTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "numericPayload";
    private readonly float payload;
    private readonly string typeMatch;
    /// <summary>
    /// Creates a new NumericPayloadTokenFilterFactory
    /// </summary>
    public NumericPayloadTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        payload = RequireFloat(args, "payload");
        typeMatch = Require(args, "typeMatch");
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public NumericPayloadTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override NumericPayloadTokenFilter Create(TokenStream input)
    {
        return new NumericPayloadTokenFilter(input, payload, typeMatch);
    }
}
