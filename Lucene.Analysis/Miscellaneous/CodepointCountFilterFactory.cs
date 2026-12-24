namespace Lucene.Analysis.Miscellaneous;

public class CodepointCountFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "codepointCount";
    internal readonly int min;
    internal readonly int max;
    public static readonly string MIN_KEY = "min";
    public static readonly string MAX_KEY = "max";
    /// <summary>
    /// Creates a new CodepointCountFilterFactory
    /// </summary>
    public CodepointCountFilterFactory(Dictionary<string, string> args) : base(args)
    {
        min = RequireInt(args, MIN_KEY);
        max = RequireInt(args, MAX_KEY);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CodepointCountFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override CodepointCountFilter Create(TokenStream input)
    {
        return new CodepointCountFilter(input, min, max);
    }
}
