namespace Lucene.Analysis.Miscellaneous;

public class LimitTokenOffsetFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "limitTokenOffset";
    public static readonly string MAX_START_OFFSET = "maxStartOffset";
    public static readonly string CONSUME_ALL_TOKENS_KEY = "consumeAllTokens";
    private int maxStartOffset;
    private bool consumeAllTokens;
    public LimitTokenOffsetFilterFactory(Dictionary<string, string> args) : base(args)
    {
        maxStartOffset = RequireInt(args, MAX_START_OFFSET);
        consumeAllTokens = GetBoolean(args, CONSUME_ALL_TOKENS_KEY, false);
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
