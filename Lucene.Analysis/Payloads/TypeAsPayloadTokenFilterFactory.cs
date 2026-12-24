namespace Lucene.Analysis.Payloads;

/// <summary>
/// Factory for <see cref="TypeAsPayloadTokenFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_typeaspayload" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.TypeAsPayloadTokenFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class TypeAsPayloadTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "typeAsPayload";
    /// <summary>
    /// Creates a new TypeAsPayloadTokenFilterFactory
    /// </summary>
    public TypeAsPayloadTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public TypeAsPayloadTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TypeAsPayloadTokenFilter Create(TokenStream input)
    {
        return new TypeAsPayloadTokenFilter(input);
    }
}
