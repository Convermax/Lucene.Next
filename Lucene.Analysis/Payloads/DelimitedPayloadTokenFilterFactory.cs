using Lucene.Util;

namespace Lucene.Analysis.Payloads;

/// <summary>
/// Factory for <see cref="DelimitedPayloadTokenFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_dlmtd" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.DelimitedPayloadTokenFilterFactory" encoder="float" delimiter="|"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class DelimitedPayloadTokenFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "delimitedPayload";
    public static readonly string ENCODER_ATTR = "encoder";
    public static readonly string DELIMITER_ATTR = "delimiter";
    private readonly string encoderClass;
    private readonly char delimiter;
    private IPayloadEncoder encoder;
    /// <summary>
    /// Creates a new DelimitedPayloadTokenFilterFactory
    /// </summary>
    public DelimitedPayloadTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        encoderClass = Require(args, ENCODER_ATTR);
        delimiter = GetChar(args, DELIMITER_ATTR, '|');
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DelimitedPayloadTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override DelimitedPayloadTokenFilter Create(TokenStream input)
    {
        return new DelimitedPayloadTokenFilter(input, delimiter, encoder);
    }

    public virtual void Inform(IResourceLoader loader)
    {
        if (encoderClass.Equals("float"))
        {
            encoder = new FloatEncoder();
        }
        else if (encoderClass.Equals("integer"))
        {
            encoder = new IntegerEncoder();
        }
        else if (encoderClass.Equals("identity"))
        {
            encoder = new IdentityEncoder();
        }
        else
        {
            encoder = loader.NewInstance<IPayloadEncoder>(encoderClass, typeof(IPayloadEncoder));
        }
    }
}
