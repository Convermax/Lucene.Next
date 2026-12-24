namespace Lucene.Analysis.Pt;

public class PortugueseMinimalStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "portugueseMinimalStem";
    /// <summary>
    /// Creates a new PortugueseMinimalStemFilterFactory
    /// </summary>
    public PortugueseMinimalStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PortugueseMinimalStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new PortugueseMinimalStemFilter(input);
    }
}
