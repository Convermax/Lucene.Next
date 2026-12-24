namespace Lucene.Analysis.Miscellaneous;

public class LimitTokenCountFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "limitTokenCount";
    public static readonly string MAX_TOKEN_COUNT_KEY = "maxTokenCount";
    public static readonly string CONSUME_ALL_TOKENS_KEY = "consumeAllTokens";
    internal readonly int maxTokenCount;
    internal readonly bool consumeAllTokens;
    /// <summary>
    /// Creates a new LimitTokenCountFilterFactory
    /// </summary>
    public LimitTokenCountFilterFactory(Dictionary<string, string> args) : base(args)
    {
        maxTokenCount = RequireInt(args, MAX_TOKEN_COUNT_KEY);
        consumeAllTokens = GetBoolean(args, CONSUME_ALL_TOKENS_KEY, false);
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
