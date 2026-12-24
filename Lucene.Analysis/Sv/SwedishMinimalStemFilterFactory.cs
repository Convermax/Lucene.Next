namespace Lucene.Analysis.Sv;

public class SwedishMinimalStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "swedishMinimalStem";
    /// <summary>
    /// Creates a new SwedishMinimalStemFilterFactory
    /// </summary>
    public SwedishMinimalStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SwedishMinimalStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new SwedishMinimalStemFilter(input);
    }
}
