namespace Lucene.Analysis.De;

public class GermanStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "germanStem";
    /// <summary>
    /// Creates a new GermanStemFilterFactory
    /// </summary>
    public GermanStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public GermanStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override GermanStemFilter Create(TokenStream @in)
    {
        return new GermanStemFilter(@in);
    }
}
