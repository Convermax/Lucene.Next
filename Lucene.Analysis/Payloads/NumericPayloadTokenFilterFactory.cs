namespace Lucene.Analysis.Payloads;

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
