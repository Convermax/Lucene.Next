namespace Lucene.Analysis.Miscellaneous;

public sealed class DropIfFlaggedFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "dropIfFlagged";
    private readonly int dropFlags;
    /// <summary>
    /// Initialize this factory via a set of key-value pairs.
    /// </summary>
    public DropIfFlaggedFilterFactory(Dictionary<string, string> args) : base(args)
    {
        dropFlags = GetInt(args, "dropFlags", 2);
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DropIfFlaggedFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new DropIfFlaggedFilter(input, dropFlags);
    }
}
