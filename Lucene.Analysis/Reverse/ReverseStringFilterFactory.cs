namespace Lucene.Analysis.Reverse;

public class ReverseStringFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "reverseString";
    /// <summary>
    /// Creates a new ReverseStringFilterFactory
    /// </summary>
    public ReverseStringFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ReverseStringFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override ReverseStringFilter Create(TokenStream @in)
    {
        return new ReverseStringFilter(@in);
    }
}
