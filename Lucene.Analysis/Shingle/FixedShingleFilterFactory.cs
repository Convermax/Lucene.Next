namespace Lucene.Analysis.Shingle;

public class FixedShingleFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "fixedShingle";
    private readonly int shingleSize;
    private readonly string tokenSeparator;
    private readonly string fillerToken;
    public FixedShingleFilterFactory(Dictionary<string, string> args) : base(args)
    {
        this.shingleSize = GetInt(args, "shingleSize", 2);
        this.tokenSeparator = Get(args, "tokenSeparator", " ");
        this.fillerToken = Get(args, "fillerToken", "_");
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public FixedShingleFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new FixedShingleFilter(input, shingleSize, tokenSeparator, fillerToken);
    }
}
