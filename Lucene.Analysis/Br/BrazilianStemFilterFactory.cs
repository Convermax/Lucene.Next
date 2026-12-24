namespace Lucene.Analysis.Br;

public class BrazilianStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "brazilianStem";
    /// <summary>
    /// Creates a new BrazilianStemFilterFactory
    /// </summary>
    public BrazilianStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public BrazilianStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override BrazilianStemFilter Create(TokenStream @in)
    {
        return new BrazilianStemFilter(@in);
    }
}
