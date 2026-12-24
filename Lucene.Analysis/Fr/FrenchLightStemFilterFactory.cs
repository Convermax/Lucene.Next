namespace Lucene.Analysis.Fr;

public class FrenchLightStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "frenchLightStem";
    /// <summary>
    /// Creates a new FrenchLightStemFilterFactory
    /// </summary>
    public FrenchLightStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public FrenchLightStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new FrenchLightStemFilter(input);
    }
}
