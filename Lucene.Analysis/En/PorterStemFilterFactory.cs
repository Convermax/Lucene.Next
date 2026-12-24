namespace Lucene.Analysis.En;

public class PorterStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "porterStem";
    /// <summary>
    /// Creates a new PorterStemFilterFactory
    /// </summary>
    public PorterStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PorterStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override PorterStemFilter Create(TokenStream input)
    {
        return new PorterStemFilter(input);
    }
}
