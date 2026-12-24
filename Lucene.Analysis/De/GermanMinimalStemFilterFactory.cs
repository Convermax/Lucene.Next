namespace Lucene.Analysis.De;

public class GermanMinimalStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "germanMinimalStem";
    /// <summary>
    /// Creates a new GermanMinimalStemFilterFactory
    /// </summary>
    public GermanMinimalStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public GermanMinimalStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new GermanMinimalStemFilter(input);
    }
}
