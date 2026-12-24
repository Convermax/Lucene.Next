namespace Lucene.Analysis.Pt;

public class PortugueseStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "portugueseStem";
    /// <summary>
    /// Creates a new PortugueseStemFilterFactory
    /// </summary>
    public PortugueseStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PortugueseStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new PortugueseStemFilter(input);
    }
}
