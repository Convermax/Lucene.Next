namespace Lucene.Analysis.Payloads;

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
