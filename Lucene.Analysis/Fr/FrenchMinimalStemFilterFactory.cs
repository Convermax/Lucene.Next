namespace Lucene.Analysis.Fr;

public class FrenchMinimalStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "frenchMinimalStem";
    /// <summary>
    /// Creates a new FrenchMinimalStemFilterFactory
    /// </summary>
    public FrenchMinimalStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public FrenchMinimalStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new FrenchMinimalStemFilter(input);
    }
}
