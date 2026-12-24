namespace Lucene.Analysis.Payloads;

public class TokenOffsetPayloadTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "tokenOffsetPayload";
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
