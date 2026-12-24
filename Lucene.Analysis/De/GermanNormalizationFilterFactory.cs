namespace Lucene.Analysis.De;

public class GermanNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "germanNormalization";
    /// <summary>
    /// Creates a new GermanNormalizationFilterFactory
    /// </summary>
    public GermanNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public GermanNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new GermanNormalizationFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
